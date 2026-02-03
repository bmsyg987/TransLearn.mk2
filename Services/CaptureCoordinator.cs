using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading.Tasks;
using System.Threading.Channels;
using System.Collections.Concurrent;
using TransLearn.Services.Capture;
using TransLearn.Services.Translation;
using TransLearn.Services.Learning;
using TransLearn.Data.Models;
using TransLearn.Data.DAO;

namespace TransLearn.Services
{
    /// <summary>
    /// 캡처, 번역, 저장, 학습을 통합 관리하는 코디네이터 (UPDATED v1.1)
    /// NEW: 미디어 파일 저장 및 LearningService 통합
    /// </summary>
    public class CaptureCoordinator : IDisposable
    {
        // Services
        private readonly OCRCaptureService _ocrService;
        private readonly AudioCaptureService _audioService;
        private readonly TranslationManager _translationManager;
        private readonly ApplicationMonitorService _appMonitor;
        private readonly LearningService _learningService; // NEW

        // DAOs
        private readonly RawTranslationDataDAO _rawDataDAO;
        private readonly UserSettingsDAO _settingsDAO;

        // Async Processing Queue
        private readonly Channel<ProcessingTask> _slowTrackQueue;
        private Task _slowTrackProcessor;
        private bool _isRunning;

        // Statistics
        private ConcurrentDictionary<string, int> _translationStats;

        // Media Storage Path
        private string _mediaStoragePath;

        // Events
        public event EventHandler<TranslationCompletedEventArgs> TranslationCompleted;
        public event EventHandler<ProcessingErrorEventArgs> ProcessingError;

        public CaptureCoordinator()
        {
            // Initialize services
            _ocrService = new OCRCaptureService();
            _audioService = new AudioCaptureService();
            _translationManager = new TranslationManager();
            _appMonitor = new ApplicationMonitorService();
            _learningService = new LearningService(); // NEW

            // Initialize DAOs
            _rawDataDAO = new RawTranslationDataDAO();
            _settingsDAO = new UserSettingsDAO();

            // Initialize async queue
            _slowTrackQueue = Channel.CreateUnbounded<ProcessingTask>();
            _translationStats = new ConcurrentDictionary<string, int>();

            // Subscribe to capture events
            _ocrService.TextCaptured += OnOCRTextCaptured;
            _ocrService.CaptureError += OnCaptureError;
            _audioService.AudioTranscribed += OnAudioTranscribed;
            _audioService.AudioError += OnAudioError;

            _isRunning = false;

            // Initialize media storage directory
            InitializeMediaStorage();
        }

        /// <summary>
        /// 미디어 저장 디렉토리 초기화 (DIRECTORY SAFETY)
        /// </summary>
        private void InitializeMediaStorage()
        {
            try
            {
                // 설정에서 경로 로드
                var settingsPath = _settingsDAO.GetValue("MediaStoragePath");
                
                if (string.IsNullOrEmpty(settingsPath))
                {
                    // 기본 경로: %LocalAppData%/TransLearn/Media
                    string appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    _mediaStoragePath = Path.Combine(appDataPath, "TransLearn", "Media");
                }
                else
                {
                    _mediaStoragePath = settingsPath;
                }

                // 디렉토리 생성 (존재하지 않으면)
                if (!Directory.Exists(_mediaStoragePath))
                {
                    Directory.CreateDirectory(_mediaStoragePath);
                    Console.WriteLine($"[Coordinator] 미디어 저장 디렉토리 생성: {_mediaStoragePath}");
                }

                // 하위 폴더 생성
                string screenshotsPath = Path.Combine(_mediaStoragePath, "Screenshots");
                string audioPath = Path.Combine(_mediaStoragePath, "Audio");

                if (!Directory.Exists(screenshotsPath))
                    Directory.CreateDirectory(screenshotsPath);
                if (!Directory.Exists(audioPath))
                    Directory.CreateDirectory(audioPath);

                Console.WriteLine($"[Coordinator] 미디어 저장 경로: {_mediaStoragePath}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Coordinator] 미디어 디렉토리 초기화 실패: {ex.Message}");
                // Fallback to temp directory
                _mediaStoragePath = Path.Combine(Path.GetTempPath(), "TransLearn", "Media");
                Directory.CreateDirectory(_mediaStoragePath);
            }
        }

        /// <summary>
        /// 전체 시스템 시작
        /// </summary>
        public async Task StartAsync()
        {
            if (_isRunning)
            {
                Console.WriteLine("[Coordinator] 이미 실행 중입니다.");
                return;
            }

            _isRunning = true;
            Console.WriteLine("[Coordinator] 시스템 시작");

            // Slow Track 처리 태스크 시작
            _slowTrackProcessor = Task.Run(ProcessSlowTrackQueueAsync);

            // OCR 캡처 시작
            await _ocrService.StartAutoCapture();

            // Audio 캡처 시작
            await _audioService.StartSystemAudioCapture();

            Console.WriteLine("[Coordinator] 모든 캡처 서비스 시작 완료");
        }

        /// <summary>
        /// 전체 시스템 중지
        /// </summary>
        public async Task StopAsync()
        {
            if (!_isRunning)
                return;

            _isRunning = false;
            Console.WriteLine("[Coordinator] 시스템 중지 중...");

            // 캡처 서비스 중지
            _ocrService.StopCapture();
            await _audioService.StopCapture();

            // Slow Track Queue 완료 대기
            _slowTrackQueue.Writer.Complete();
            await _slowTrackProcessor;

            Console.WriteLine("[Coordinator] 시스템 중지 완료");
        }

        #region Fast Track - OCR/Audio 캡처 → 번역 → UI 출력

        /// <summary>
        /// OCR 텍스트 캡처 이벤트 핸들러 (Fast Track) - UPDATED
        /// </summary>
        private async void OnOCRTextCaptured(object sender, TextCapturedEventArgs e)
        {
            try
            {
                Console.WriteLine($"[FastTrack-OCR] 텍스트 수신: {e.Text.Substring(0, Math.Min(50, e.Text.Length))}...");

                // 1. 번역 (Fast Track - 최우선)
                var targetLang = await _settingsDAO.GetValueAsync("DefaultTargetLanguage") ?? "KO";
                var translationResult = await _translationManager.TranslateAsync(e.Text, "AUTO", targetLang);

                if (!translationResult.Success)
                {
                    Console.WriteLine($"[FastTrack-OCR] 번역 실패: {translationResult.ErrorMessage}");
                    return;
                }

                // 2. 스크린샷 저장 (NEW)
                string screenshotPath = null;
                if (e.CapturedBitmap != null)
                {
                    screenshotPath = await SaveScreenshotAsync(e.CapturedBitmap, e.ApplicationName);
                }

                // 3. UI 이벤트 발생 (즉시)
                OnTranslationCompleted(new TranslationCompletedEventArgs
                {
                    OriginalText = e.Text,
                    TranslatedText = translationResult.TranslatedText,
                    SourceLanguage = translationResult.DetectedSourceLanguage ?? "AUTO",
                    TargetLanguage = targetLang,
                    MediaType = MediaType.OCR,
                    ApplicationName = e.ApplicationName,
                    WindowTitle = e.WindowTitle,
                    Confidence = e.Confidence,
                    ProcessingTimeMs = (DateTime.Now - e.CaptureTime).TotalMilliseconds,
                    ScreenshotPath = screenshotPath // NEW
                });

                Console.WriteLine($"[FastTrack-OCR] 번역 완료: {translationResult.TranslatedText.Substring(0, Math.Min(50, translationResult.TranslatedText.Length))}...");

                // 4. Slow Track로 전달 (비동기)
                var task = new ProcessingTask
                {
                    SourceText = e.Text,
                    TranslatedText = translationResult.TranslatedText,
                    SourceLanguage = translationResult.DetectedSourceLanguage ?? "AUTO",
                    TargetLanguage = targetLang,
                    MediaType = MediaType.OCR,
                    ApplicationName = e.ApplicationName,
                    WindowTitle = e.WindowTitle,
                    Confidence = e.Confidence,
                    ScreenshotPath = screenshotPath, // NEW
                    AudioFilePath = null
                };

                await _slowTrackQueue.Writer.WriteAsync(task);
            }
            catch (Exception ex)
            {
                OnProcessingError(new ProcessingErrorEventArgs
                {
                    Stage = "FastTrack-OCR",
                    ErrorMessage = ex.Message,
                    Exception = ex
                });
            }
        }

        /// <summary>
        /// Audio 텍스트 인식 이벤트 핸들러 (Fast Track) - UPDATED
        /// </summary>
        private async void OnAudioTranscribed(object sender, AudioTextEventArgs e)
        {
            try
            {
                Console.WriteLine($"[FastTrack-Audio] 음성 인식: {e.Text}");

                // 1. 번역
                var targetLang = await _settingsDAO.GetValueAsync("DefaultTargetLanguage") ?? "KO";
                var translationResult = await _translationManager.TranslateAsync(e.Text, "AUTO", targetLang);

                if (!translationResult.Success)
                {
                    Console.WriteLine($"[FastTrack-Audio] 번역 실패: {translationResult.ErrorMessage}");
                    return;
                }

                // 2. 오디오 파일 저장 (NEW) - 실제 오디오 데이터가 있다면
                // Note: AudioCaptureService에서 오디오 세그먼트를 전달받아야 함
                // 현재는 placeholder
                string audioFilePath = null;
                // audioFilePath = await SaveAudioSegmentAsync(e.AudioData, e.ApplicationName);

                // 3. UI 이벤트 발생
                OnTranslationCompleted(new TranslationCompletedEventArgs
                {
                    OriginalText = e.Text,
                    TranslatedText = translationResult.TranslatedText,
                    SourceLanguage = translationResult.DetectedSourceLanguage ?? "AUTO",
                    TargetLanguage = targetLang,
                    MediaType = MediaType.AUDIO,
                    ApplicationName = e.ApplicationName,
                    Confidence = e.Confidence,
                    ProcessingTimeMs = (DateTime.Now - e.TranscriptionTime).TotalMilliseconds,
                    AudioFilePath = audioFilePath // NEW
                });

                Console.WriteLine($"[FastTrack-Audio] 번역 완료: {translationResult.TranslatedText}");

                // 4. Slow Track로 전달
                var task = new ProcessingTask
                {
                    SourceText = e.Text,
                    TranslatedText = translationResult.TranslatedText,
                    SourceLanguage = translationResult.DetectedSourceLanguage ?? "AUTO",
                    TargetLanguage = targetLang,
                    MediaType = MediaType.AUDIO,
                    ApplicationName = e.ApplicationName,
                    Confidence = e.Confidence,
                    ScreenshotPath = null,
                    AudioFilePath = audioFilePath // NEW
                };

                await _slowTrackQueue.Writer.WriteAsync(task);
            }
            catch (Exception ex)
            {
                OnProcessingError(new ProcessingErrorEventArgs
                {
                    Stage = "FastTrack-Audio",
                    ErrorMessage = ex.Message,
                    Exception = ex
                });
            }
        }

        #endregion

        #region Media File Storage (NEW)

        /// <summary>
        /// 스크린샷 저장 (NEW)
        /// </summary>
        private async Task<string> SaveScreenshotAsync(Bitmap bitmap, string applicationName)
        {
            try
            {
                string screenshotsDir = Path.Combine(_mediaStoragePath, "Screenshots");
                string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
                string appPrefix = SanitizeFileName(applicationName ?? "Unknown");
                string filename = $"{appPrefix}_{timestamp}.png";
                string fullPath = Path.Combine(screenshotsDir, filename);

                await Task.Run(() =>
                {
                    bitmap.Save(fullPath, ImageFormat.Png);
                });

                Console.WriteLine($"[Coordinator] 스크린샷 저장: {fullPath}");
                return fullPath;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Coordinator] 스크린샷 저장 실패: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 오디오 세그먼트 저장 (NEW) - Placeholder
        /// </summary>
        private async Task<string> SaveAudioSegmentAsync(byte[] audioData, string applicationName)
        {
            try
            {
                if (audioData == null || audioData.Length == 0)
                    return null;

                string audioDir = Path.Combine(_mediaStoragePath, "Audio");
                string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
                string appPrefix = SanitizeFileName(applicationName ?? "Unknown");
                string filename = $"{appPrefix}_{timestamp}.wav";
                string fullPath = Path.Combine(audioDir, filename);

                await File.WriteAllBytesAsync(fullPath, audioData);

                Console.WriteLine($"[Coordinator] 오디오 저장: {fullPath}");
                return fullPath;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Coordinator] 오디오 저장 실패: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 파일명 안전성 검사
        /// </summary>
        private string SanitizeFileName(string fileName)
        {
            char[] invalidChars = Path.GetInvalidFileNameChars();
            return string.Join("_", fileName.Split(invalidChars, StringSplitOptions.RemoveEmptyEntries)).TrimEnd('.');
        }

        #endregion

        #region Slow Track - DB 저장 및 학습 데이터 처리 (UPDATED)

        /// <summary>
        /// Slow Track Queue 처리 루프
        /// </summary>
        private async Task ProcessSlowTrackQueueAsync()
        {
            Console.WriteLine("[SlowTrack] 처리 시작");

            await foreach (var task in _slowTrackQueue.Reader.ReadAllAsync())
            {
                try
                {
                    await ProcessSlowTrackAsync(task);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[SlowTrack] 처리 실패: {ex.Message}");
                    OnProcessingError(new ProcessingErrorEventArgs
                    {
                        Stage = "SlowTrack",
                        ErrorMessage = ex.Message,
                        Exception = ex
                    });
                }
            }

            Console.WriteLine("[SlowTrack] 처리 종료");
        }

        /// <summary>
        /// Slow Track 개별 태스크 처리 (UPDATED - Learning Service 통합)
        /// </summary>
        private async Task ProcessSlowTrackAsync(ProcessingTask task)
        {
            try
            {
                // 1. Raw 데이터 저장 (NEW: 미디어 파일 경로 포함)
                var rawData = new RawTranslationData
                {
                    SourceText = task.SourceText,
                    TranslatedText = task.TranslatedText,
                    SourceLanguage = task.SourceLanguage,
                    TargetLanguage = task.TargetLanguage,
                    MediaType = task.MediaType,
                    ApplicationName = task.ApplicationName,
                    WindowTitle = task.WindowTitle,
                    ConfidenceScore = task.Confidence,
                    ScreenshotPath = task.ScreenshotPath, // NEW
                    AudioFilePath = task.AudioFilePath    // NEW
                };

                long rawId = await _rawDataDAO.InsertAsync(rawData);
                Console.WriteLine($"[SlowTrack] DB 저장 완료: ID={rawId}");

                // 2. 통계 업데이트
                _translationStats.AddOrUpdate(task.ApplicationName ?? "Unknown", 1, (key, oldValue) => oldValue + 1);

                // 3. 학습 데이터 처리 (NEW - LearningService 호출)
                bool learningEnabled = await _settingsDAO.GetBoolValueAsync("EnableLearningMode", true);
                
                if (learningEnabled)
                {
                    await ProcessLearningDataAsync(rawId, task);
                }

                // 4. 응용프로그램 필터 업데이트
                if (!string.IsNullOrEmpty(task.ApplicationName))
                {
                    var filterDAO = new ApplicationFilterDAO();
                    await filterDAO.UpdateLastCapturedAsync(task.ApplicationName);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SlowTrack] 태스크 처리 실패: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// 학습 데이터 처리 (NEW - LearningService 통합)
        /// </summary>
        private async Task ProcessLearningDataAsync(long rawId, ProcessingTask task)
        {
            try
            {
                Console.WriteLine($"[Learning] 학습 데이터 분석 시작: RawID={rawId}");

                // LearningService를 통해 Python NLP 분석 수행
                var learningResult = await _learningService.ProcessTranslationForLearningAsync(
                    task.TranslatedText,
                    task.SourceText,
                    rawId
                );

                if (learningResult.Success)
                {
                    // 학습 처리 완료 표시
                    await _rawDataDAO.MarkAsProcessedAsync(rawId);
                    Console.WriteLine($"[Learning] 학습 데이터 처리 완료: {learningResult.ExtractedWordsCount}개 단어 추출");
                }
                else
                {
                    // 필터링된 데이터로 표시
                    await _rawDataDAO.MarkAsFilteredAsync(rawId);
                    Console.WriteLine($"[Learning] 학습 데이터 필터링됨: {learningResult.ErrorMessage}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Learning] 학습 데이터 처리 실패: {ex.Message}");
                // 실패해도 다음 처리는 계속
            }
        }

        #endregion

        #region Error Handlers

        private void OnCaptureError(object sender, CaptureErrorEventArgs e)
        {
            OnProcessingError(new ProcessingErrorEventArgs
            {
                Stage = "OCR Capture",
                ErrorMessage = e.ErrorMessage,
                Exception = e.Exception
            });
        }

        private void OnAudioError(object sender, AudioErrorEventArgs e)
        {
            OnProcessingError(new ProcessingErrorEventArgs
            {
                Stage = "Audio Capture",
                ErrorMessage = e.ErrorMessage,
                Exception = e.Exception
            });
        }

        #endregion

        #region Statistics

        public ConcurrentDictionary<string, int> GetStatistics()
        {
            return _translationStats;
        }

        public void ResetStatistics()
        {
            _translationStats.Clear();
        }

        #endregion

        #region Events

        protected virtual void OnTranslationCompleted(TranslationCompletedEventArgs e)
        {
            TranslationCompleted?.Invoke(this, e);
        }

        protected virtual void OnProcessingError(ProcessingErrorEventArgs e)
        {
            Console.WriteLine($"[Error] {e.Stage}: {e.ErrorMessage}");
            ProcessingError?.Invoke(this, e);
        }

        #endregion

        public void Dispose()
        {
            StopAsync().Wait();
            _ocrService?.Dispose();
            _audioService?.Dispose();
        }
    }

    #region Event Args and Models

    /// <summary>
    /// TranslationCompletedEventArgs (UPDATED v1.1)
    /// NEW: ScreenshotPath, AudioFilePath 추가
    /// </summary>
    public class TranslationCompletedEventArgs : EventArgs
    {
        public string OriginalText { get; set; }
        public string TranslatedText { get; set; }
        public string SourceLanguage { get; set; }
        public string TargetLanguage { get; set; }
        public MediaType MediaType { get; set; }
        public string ApplicationName { get; set; }
        public string WindowTitle { get; set; }
        public double Confidence { get; set; }
        public double ProcessingTimeMs { get; set; }
        public DateTime CompletedAt { get; set; } = DateTime.Now;
        
        // NEW: Context Media
        public string ScreenshotPath { get; set; }
        public string AudioFilePath { get; set; }
    }

    public class ProcessingErrorEventArgs : EventArgs
    {
        public string Stage { get; set; }
        public string ErrorMessage { get; set; }
        public Exception Exception { get; set; }
    }

    /// <summary>
    /// ProcessingTask (UPDATED v1.1)
    /// NEW: ScreenshotPath, AudioFilePath 추가
    /// </summary>
    internal class ProcessingTask
    {
        public string SourceText { get; set; }
        public string TranslatedText { get; set; }
        public string SourceLanguage { get; set; }
        public string TargetLanguage { get; set; }
        public MediaType MediaType { get; set; }
        public string ApplicationName { get; set; }
        public string WindowTitle { get; set; }
        public double Confidence { get; set; }
        
        // NEW
        public string ScreenshotPath { get; set; }
        public string AudioFilePath { get; set; }
    }

    #endregion
}
