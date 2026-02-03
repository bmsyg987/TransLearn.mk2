using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace TransLearn.Services.Capture
{
    /// <summary>
    /// OCR 기반 화면 텍스트 캡처 서비스 (UPDATED v1.1)
    /// NEW: CapturedBitmap을 TextCapturedEventArgs에 포함하여 Coordinator가 저장할 수 있도록 함
    /// </summary>
    public class OCRCaptureService : IDisposable
    {
        #region Win32 API Imports

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindowDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int nWidth, int nHeight);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

        [DllImport("gdi32.dll")]
        private static extern bool BitBlt(IntPtr hdcDest, int nXDest, int nYDest,
            int nWidth, int nHeight, IntPtr hdcSrc, int nXSrc, int nYSrc, int dwRop);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;

            public int Width => Right - Left;
            public int Height => Bottom - Top;
        }

        private const int SRCCOPY = 0x00CC0020;

        #endregion

        private readonly ApplicationMonitorService _appMonitor;
        private readonly Data.DAO.UserSettingsDAO _settingsDAO;
        
        private OcrEngine _ocrEngine;
        private Timer _captureTimer;
        private IntPtr _currentTargetWindow;
        private RECT _captureRegion;
        
        private bool _isCapturing;
        private DateTime _lastCaptureTime;
        private string _lastRecognizedText;
        
        public int CaptureIntervalMs { get; set; } = 1000;
        public double MinConfidenceThreshold { get; set; } = 0.7;
        public string TargetLanguage { get; set; } = "en";
        
        public event EventHandler<TextCapturedEventArgs> TextCaptured;
        public event EventHandler<CaptureErrorEventArgs> CaptureError;

        public OCRCaptureService()
        {
            _appMonitor = new ApplicationMonitorService();
            _settingsDAO = new Data.DAO.UserSettingsDAO();
            _isCapturing = false;
            
            InitializeOcrEngine();
            LoadSettings();
        }

        private void InitializeOcrEngine()
        {
            try
            {
                var language = new Language(TargetLanguage);
                _ocrEngine = OcrEngine.TryCreateFromLanguage(language);
                
                if (_ocrEngine == null)
                {
                    _ocrEngine = OcrEngine.TryCreateFromUserProfileLanguages();
                    Console.WriteLine($"[OCR] 기본 언어로 OCR 엔진 초기화: {_ocrEngine?.RecognizerLanguage?.DisplayName}");
                }
                else
                {
                    Console.WriteLine($"[OCR] OCR 엔진 초기화 완료: {language.DisplayName}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[OCR] 엔진 초기화 실패: {ex.Message}");
                throw;
            }
        }

        private async void LoadSettings()
        {
            try
            {
                var threshold = await _settingsDAO.GetValueAsync("OCRConfidenceThreshold");
                if (double.TryParse(threshold, out double value))
                {
                    MinConfidenceThreshold = value;
                }

                var interval = await _settingsDAO.GetValueAsync("OCRCaptureInterval");
                if (int.TryParse(interval, out int intervalMs))
                {
                    CaptureIntervalMs = intervalMs;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[OCR] 설정 로드 실패: {ex.Message}");
            }
        }

        public async Task StartAutoCapture()
        {
            if (_isCapturing)
            {
                Console.WriteLine("[OCR] 이미 캡처 중입니다.");
                return;
            }

            _isCapturing = true;
            Console.WriteLine("[OCR] 자동 캡처 시작");

            _captureTimer = new Timer(async _ => await CaptureCurrentWindowAsync(), 
                null, 0, CaptureIntervalMs);
        }

        public async Task StartCapture(IntPtr windowHandle, RECT? region = null)
        {
            if (_isCapturing)
            {
                StopCapture();
            }

            _currentTargetWindow = windowHandle;
            _captureRegion = region ?? GetWindowRect(windowHandle);
            _isCapturing = true;

            Console.WriteLine($"[OCR] 캡처 시작: Window Handle = {windowHandle}");

            _captureTimer = new Timer(async _ => await CaptureTargetWindowAsync(), 
                null, 0, CaptureIntervalMs);
        }

        private async Task CaptureCurrentWindowAsync()
        {
            try
            {
                var appInfo = _appMonitor.GetForegroundApplication();
                if (appInfo == null)
                    return;

                bool isTarget = await _appMonitor.IsCaptureTargetAsync(
                    appInfo.ProcessName, 
                    Data.Models.CaptureMode.OCR);

                if (!isTarget)
                    return;

                var sourceRect = appInfo.WindowRect;
                RECT convertedRect = new RECT
                {
                    Left = sourceRect.Left,
                    Top = sourceRect.Top,
                    Right = sourceRect.Right,
                    Bottom = sourceRect.Bottom
                };
                await ProcessCaptureAsync(appInfo.WindowHandle, convertedRect,
                    appInfo.ProcessName, appInfo.WindowTitle);
            }
            catch (Exception ex)
            {
                OnCaptureError(new CaptureErrorEventArgs
                {
                    ErrorMessage = ex.Message,
                    Exception = ex
                });
            }
        }

        private async Task CaptureTargetWindowAsync()
        {
            try
            {
                if (_currentTargetWindow == IntPtr.Zero)
                    return;

                await ProcessCaptureAsync(_currentTargetWindow, _captureRegion, null, null);
            }
            catch (Exception ex)
            {
                OnCaptureError(new CaptureErrorEventArgs
                {
                    ErrorMessage = ex.Message,
                    Exception = ex
                });
            }
        }

        /// <summary>
        /// 캡처 및 OCR 처리 메인 로직 (UPDATED)
        /// </summary>
        private async Task ProcessCaptureAsync(
            IntPtr windowHandle, 
            RECT rect, 
            string processName, 
            string windowTitle)
        {
            Bitmap screenshot = null;
            try
            {
                screenshot = CaptureWindow(windowHandle, rect);
                if (screenshot == null)
                {
                    Console.WriteLine("[OCR] 스크린샷 캡처 실패");
                    return;
                }

                var ocrResult = await RecognizeTextAsync(screenshot);
                
                if (string.IsNullOrWhiteSpace(ocrResult.Text))
                    return;

                if (IsDuplicateText(ocrResult.Text))
                    return;

                _lastRecognizedText = ocrResult.Text;
                _lastCaptureTime = DateTime.Now;

                // NEW: Bitmap을 이벤트에 포함 (CaptureCoordinator가 저장할 수 있도록)
                OnTextCaptured(new TextCapturedEventArgs
                {
                    Text = ocrResult.Text,
                    Confidence = ocrResult.Confidence,
                    ApplicationName = processName,
                    WindowTitle = windowTitle,
                    CaptureTime = DateTime.Now,
                    BoundingBoxes = ocrResult.BoundingBoxes,
                    CapturedBitmap = (Bitmap)screenshot.Clone() // Clone하여 전달
                });

                Console.WriteLine($"[OCR] 텍스트 인식: {ocrResult.Text.Substring(0, Math.Min(50, ocrResult.Text.Length))}...");
            }
            finally
            {
                screenshot?.Dispose();
            }
        }

        private Bitmap CaptureWindow(IntPtr hWnd, RECT region)
        {
            IntPtr hdcSrc = IntPtr.Zero;
            IntPtr hdcDest = IntPtr.Zero;
            IntPtr hBitmap = IntPtr.Zero;
            IntPtr hOld = IntPtr.Zero;
            Bitmap bitmap = null;

            try
            {
                int width = region.Width;
                int height = region.Height;

                if (width <= 0 || height <= 0)
                {
                    Console.WriteLine($"[OCR] 잘못된 캡처 영역: {width}x{height}");
                    return null;
                }

                hdcSrc = GetWindowDC(hWnd);
                if (hdcSrc == IntPtr.Zero)
                {
                    Console.WriteLine("[OCR] GetWindowDC 실패");
                    return null;
                }

                hdcDest = CreateCompatibleDC(hdcSrc);
                hBitmap = CreateCompatibleBitmap(hdcSrc, width, height);
                hOld = SelectObject(hdcDest, hBitmap);

                bool success = BitBlt(hdcDest, 0, 0, width, height, hdcSrc, 0, 0, SRCCOPY);
                if (!success)
                {
                    Console.WriteLine("[OCR] BitBlt 실패");
                    return null;
                }

                bitmap = Image.FromHbitmap(hBitmap);
                
                return bitmap;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[OCR] 캡처 중 오류: {ex.Message}");
                bitmap?.Dispose();
                return null;
            }
            finally
            {
                if (hOld != IntPtr.Zero)
                    SelectObject(hdcDest, hOld);
                if (hBitmap != IntPtr.Zero)
                    DeleteObject(hBitmap);
                if (hdcDest != IntPtr.Zero)
                    DeleteDC(hdcDest);
                if (hdcSrc != IntPtr.Zero)
                    ReleaseDC(hWnd, hdcSrc);
            }
        }

        private async Task<OcrResult> RecognizeTextAsync(Bitmap bitmap)
        {
            try
            {
                using (var stream = new MemoryStream())
                {
                    bitmap.Save(stream, ImageFormat.Png);
                    stream.Position = 0;

                    var randomAccessStream = stream.AsRandomAccessStream();
                    var decoder = await BitmapDecoder.CreateAsync(randomAccessStream);
                    var softwareBitmap = await decoder.GetSoftwareBitmapAsync(
                        BitmapPixelFormat.Bgra8, 
                        BitmapAlphaMode.Premultiplied);

                    var ocrResult = await _ocrEngine.RecognizeAsync(softwareBitmap);

                    var result = new OcrResult
                    {
                        Text = ocrResult.Text,
                        BoundingBoxes = new System.Collections.Generic.List<Rectangle>()
                    };

                    double totalConfidence = 0;
                    int wordCount = 0;

                    foreach (var line in ocrResult.Lines)
                    {
                        foreach (var word in line.Words)
                        {
                            double wordConfidence = EstimateConfidence(word.Text);
                            totalConfidence += wordConfidence;
                            wordCount++;

                            var bbox = word.BoundingRect;
                            result.BoundingBoxes.Add(new Rectangle(
                                (int)bbox.X, (int)bbox.Y, 
                                (int)bbox.Width, (int)bbox.Height));
                        }
                    }

                    result.Confidence = wordCount > 0 ? totalConfidence / wordCount : 0;

                    return result;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[OCR] 텍스트 인식 실패: {ex.Message}");
                return new OcrResult { Text = "", Confidence = 0 };
            }
        }

        private double EstimateConfidence(string word)
        {
            if (string.IsNullOrWhiteSpace(word))
                return 0.0;

            double confidence = 0.8;

            if (word.Length >= 5)
                confidence += 0.1;

            int specialCharCount = 0;
            foreach (char c in word)
            {
                if (!char.IsLetterOrDigit(c))
                    specialCharCount++;
            }

            if (specialCharCount > word.Length / 2)
                confidence -= 0.3;

            return Math.Max(0.0, Math.Min(1.0, confidence));
        }

        private bool IsDuplicateText(string text)
        {
            if (string.IsNullOrEmpty(_lastRecognizedText))
                return false;

            if (_lastRecognizedText.Equals(text, StringComparison.OrdinalIgnoreCase))
                return true;

            double similarity = CalculateSimilarity(_lastRecognizedText, text);
            return similarity > 0.9;
        }

        private double CalculateSimilarity(string s1, string s2)
        {
            if (s1 == s2)
                return 1.0;

            int maxLen = Math.Max(s1.Length, s2.Length);
            if (maxLen == 0)
                return 1.0;

            int distance = LevenshteinDistance(s1, s2);
            return 1.0 - (double)distance / maxLen;
        }

        private int LevenshteinDistance(string s, string t)
        {
            int n = s.Length;
            int m = t.Length;
            int[,] d = new int[n + 1, m + 1];

            if (n == 0) return m;
            if (m == 0) return n;

            for (int i = 0; i <= n; i++)
                d[i, 0] = i;
            for (int j = 0; j <= m; j++)
                d[0, j] = j;

            for (int i = 1; i <= n; i++)
            {
                for (int j = 1; j <= m; j++)
                {
                    int cost = (t[j - 1] == s[i - 1]) ? 0 : 1;
                    d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                }
            }

            return d[n, m];
        }

        private RECT GetWindowRect(IntPtr hWnd)
        {
            RECT rect;
            GetWindowRect(hWnd, out rect);
            return rect;
        }

        public void StopCapture()
        {
            _isCapturing = false;
            _captureTimer?.Dispose();
            _captureTimer = null;
            Console.WriteLine("[OCR] 캡처 중지");
        }

        public void ChangeLanguage(string languageCode)
        {
            TargetLanguage = languageCode;
            InitializeOcrEngine();
        }

        protected virtual void OnTextCaptured(TextCapturedEventArgs e)
        {
            TextCaptured?.Invoke(this, e);
        }

        protected virtual void OnCaptureError(CaptureErrorEventArgs e)
        {
            CaptureError?.Invoke(this, e);
        }

        public void Dispose()
        {
            StopCapture();
            _ocrEngine = null;
        }
    }

    #region Event Args

    /// <summary>
    /// TextCapturedEventArgs (UPDATED v1.1)
    /// NEW: CapturedBitmap 추가
    /// </summary>
    public class TextCapturedEventArgs : EventArgs
    {
        public string Text { get; set; }
        public double Confidence { get; set; }
        public string ApplicationName { get; set; }
        public string WindowTitle { get; set; }
        public DateTime CaptureTime { get; set; }
        public System.Collections.Generic.List<Rectangle> BoundingBoxes { get; set; }
        
        // NEW: 캡처된 Bitmap (Coordinator가 저장할 수 있도록)
        public Bitmap CapturedBitmap { get; set; }
    }

    public class CaptureErrorEventArgs : EventArgs
    {
        public string ErrorMessage { get; set; }
        public Exception Exception { get; set; }
    }

    #endregion

    #region OCR Result Model

    public class OcrResult
    {
        public string Text { get; set; }
        public double Confidence { get; set; }
        public System.Collections.Generic.List<Rectangle> BoundingBoxes { get; set; }
    }

    #endregion
}
