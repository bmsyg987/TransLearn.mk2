using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CognitiveServices.Speech;
using Microsoft.CognitiveServices.Speech.Audio;
using Microsoft.VisualBasic.Devices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

{
    
}

namespace TransLearn.Services.Capture
{
    /// <summary>
    /// WASAPI Loopback 기반 시스템 오디오 캡처 및 Azure STT 서비스
    /// 실행 중인 응용프로그램을 감지하여 해당 앱의 오디오만 선택적으로 캡처
    /// </summary>
    public class AudioCaptureService : IDisposable
    {
        private readonly ApplicationMonitorService _appMonitor;
        private readonly Data.DAO.UserSettingsDAO _settingsDAO;
        private readonly Data.DAO.ApplicationFilterDAO _filterDAO;

        // WASAPI Loopback Capture
        private WasapiLoopbackCapture _loopbackCapture;
        private WaveInEvent _microphoneCapture; // 사용자 음성 캡처용 (추가 기능)
        
        // Azure Speech Service
        private SpeechRecognizer _speechRecognizer;
        private PushAudioInputStream _pushStream;
        private AudioConfig _audioConfig;
        
        // 버퍼 관리
        private readonly object _bufferLock = new object();
        private List<byte> _audioBuffer;
        private Timer _processingTimer;
        
        // 설정
        public int BufferDurationMs { get; set; } = 2000; // 2초 버퍼
        public double MinConfidenceThreshold { get; set; } = 0.6;
        public string SourceLanguage { get; set; } = "en-US";
        
        // 상태
        private bool _isCapturing;
        private DateTime _lastProcessedTime;
        private string _lastRecognizedText;
        private HashSet<string> _processedSentences;
        
        // 이벤트
        public event EventHandler<AudioTextEventArgs> AudioTranscribed;
        public event EventHandler<AudioErrorEventArgs> AudioError;

        public AudioCaptureService()
        {
            _appMonitor = new ApplicationMonitorService();
            _settingsDAO = new Data.DAO.UserSettingsDAO();
            _filterDAO = new Data.DAO.ApplicationFilterDAO();
            
            _audioBuffer = new List<byte>();
            _processedSentences = new HashSet<string>();
            _isCapturing = false;

            LoadSettings();
        }

        /// <summary>
        /// 사용자 설정 로드
        /// </summary>
        private async void LoadSettings()
        {
            try
            {
                var threshold = await _settingsDAO.GetValueAsync("STTConfidenceThreshold");
                if (double.TryParse(threshold, out double value))
                {
                    MinConfidenceThreshold = value;
                }

                var duration = await _settingsDAO.GetValueAsync("AudioBufferDuration");
                if (int.TryParse(duration, out int durationMs))
                {
                    BufferDurationMs = durationMs;
                }

                var language = await _settingsDAO.GetValueAsync("DefaultSourceLanguage");
                if (!string.IsNullOrEmpty(language) && language != "AUTO")
                {
                    SourceLanguage = ConvertToAzureLanguageCode(language);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Audio] 설정 로드 실패: {ex.Message}");
            }
        }

        /// <summary>
        /// 시스템 사운드 캡처 시작 (WASAPI Loopback)
        /// </summary>
        public async Task StartSystemAudioCapture()
        {
            if (_isCapturing)
            {
                Console.WriteLine("[Audio] 이미 캡처 중입니다.");
                return;
            }

            try
            {
                // Azure STT 초기화
                await InitializeAzureSTTAsync();

                // WASAPI Loopback Capture 초기화
                _loopbackCapture = new WasapiLoopbackCapture();
                _loopbackCapture.DataAvailable += OnAudioDataAvailable;
                _loopbackCapture.RecordingStopped += OnRecordingStopped;

                // 캡처 시작
                _loopbackCapture.StartRecording();
                _isCapturing = true;

                Console.WriteLine($"[Audio] 시스템 오디오 캡처 시작: {_loopbackCapture.WaveFormat.SampleRate}Hz, {_loopbackCapture.WaveFormat.Channels}ch");

                // 주기적으로 버퍼 처리
                _processingTimer = new Timer(async _ => await ProcessAudioBufferAsync(), 
                    null, BufferDurationMs, BufferDurationMs);
            }
            catch (Exception ex)
            {
                OnAudioError(new AudioErrorEventArgs
                {
                    ErrorMessage = $"오디오 캡처 시작 실패: {ex.Message}",
                    Exception = ex
                });
                throw;
            }
        }

        /// <summary>
        /// 마이크 입력 캡처 시작 (사용자 음성)
        /// </summary>
        public async Task StartMicrophoneCapture()
        {
            if (_isCapturing)
            {
                Console.WriteLine("[Audio] 이미 캡처 중입니다.");
                return;
            }

            try
            {
                await InitializeAzureSTTAsync();

                _microphoneCapture = new WaveInEvent
                {
                    WaveFormat = new WaveFormat(16000, 1) // 16kHz, Mono
                };
                _microphoneCapture.DataAvailable += OnAudioDataAvailable;
                _microphoneCapture.RecordingStopped += OnRecordingStopped;

                _microphoneCapture.StartRecording();
                _isCapturing = true;

                Console.WriteLine("[Audio] 마이크 캡처 시작");

                _processingTimer = new Timer(async _ => await ProcessAudioBufferAsync(), 
                    null, BufferDurationMs, BufferDurationMs);
            }
            catch (Exception ex)
            {
                OnAudioError(new AudioErrorEventArgs
                {
                    ErrorMessage = $"마이크 캡처 시작 실패: {ex.Message}",
                    Exception = ex
                });
                throw;
            }
        }

        /// <summary>
        /// Azure Speech Service 초기화
        /// </summary>
        private async Task InitializeAzureSTTAsync()
        {
            try
            {
                string apiKey = await _settingsDAO.GetValueAsync("AzureSTTKey");
                string region = await _settingsDAO.GetValueAsync("AzureSTTRegion") ?? "eastus";

                if (string.IsNullOrEmpty(apiKey))
                {
                    throw new Exception("Azure STT API 키가 설정되지 않았습니다. Settings에서 키를 입력하세요.");
                }

                var speechConfig = SpeechConfig.FromSubscription(apiKey, region);
                speechConfig.SpeechRecognitionLanguage = SourceLanguage;

                // Continuous recognition을 위한 PushStream 사용
                var format = AudioStreamFormat.GetWaveFormatPCM(16000, 16, 1);
                _pushStream = AudioInputStream.CreatePushStream(format);
                _audioConfig = AudioConfig.FromStreamInput(_pushStream);

                _speechRecognizer = new SpeechRecognizer(speechConfig, _audioConfig);

                // 이벤트 핸들러 등록
                _speechRecognizer.Recognized += OnSpeechRecognized;
                _speechRecognizer.Recognizing += OnSpeechRecognizing;
                _speechRecognizer.Canceled += OnRecognitionCanceled;

                // Continuous recognition 시작
                await _speechRecognizer.StartContinuousRecognitionAsync();

                Console.WriteLine($"[Audio] Azure STT 초기화 완료: {SourceLanguage}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Audio] Azure STT 초기화 실패: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// 오디오 데이터 수신 핸들러 (WASAPI/Microphone)
        /// </summary>
        private void OnAudioDataAvailable(object sender, WaveInEventArgs e)
        {
            if (e.BytesRecorded == 0)
                return;

            // 샘플레이트 변환 (필요시)
            byte[] convertedAudio = ConvertAudioFormat(e.Buffer, e.BytesRecorded);

            lock (_bufferLock)
            {
                _audioBuffer.AddRange(convertedAudio);
            }

            // Azure STT로 스트리밍
            _pushStream?.Write(convertedAudio);
        }

        /// <summary>
        /// 오디오 포맷 변환 (16kHz Mono PCM으로 통일)
        /// </summary>
        private byte[] ConvertAudioFormat(byte[] buffer, int bytesRecorded)
        {
            try
            {
                WaveFormat sourceFormat = _loopbackCapture?.WaveFormat ?? _microphoneCapture?.WaveFormat;
                
                // 이미 16kHz Mono라면 그대로 반환
                if (sourceFormat.SampleRate == 16000 && sourceFormat.Channels == 1)
                {
                    byte[] result = new byte[bytesRecorded];
                    Array.Copy(buffer, result, bytesRecorded);
                    return result;
                }

                // NAudio Resampler 사용
                var targetFormat = new WaveFormat(16000, 1);
                
                using (var sourceStream = new RawSourceWaveStream(buffer, 0, bytesRecorded, sourceFormat))
                using (var resampler = new MediaFoundationResampler(sourceStream, targetFormat))
                {
                    var outputBuffer = new byte[bytesRecorded * 2]; // 여유 공간
                    int read = resampler.Read(outputBuffer, 0, outputBuffer.Length);
                    
                    byte[] result = new byte[read];
                    Array.Copy(outputBuffer, result, read);
                    return result;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Audio] 포맷 변환 실패: {ex.Message}");
                
                // Fallback: 원본 반환
                byte[] result = new byte[bytesRecorded];
                Array.Copy(buffer, result, bytesRecorded);
                return result;
            }
        }

        /// <summary>
        /// 주기적으로 버퍼 처리
        /// </summary>
        private async Task ProcessAudioBufferAsync()
        {
            byte[] bufferCopy;
            
            lock (_bufferLock)
            {
                if (_audioBuffer.Count == 0)
                    return;

                bufferCopy = _audioBuffer.ToArray();
                _audioBuffer.Clear();
            }

            // 현재 재생 중인 응용프로그램 식별
            string currentApp = await IdentifyPlayingApplicationAsync();
            
            Console.WriteLine($"[Audio] 버퍼 처리: {bufferCopy.Length} bytes, App: {currentApp ?? "Unknown"}");
        }

        /// <summary>
        /// Azure STT 인식 완료 이벤트
        /// </summary>
        private async void OnSpeechRecognized(object sender, SpeechRecognitionEventArgs e)
        {
            if (e.Result.Reason == ResultReason.RecognizedSpeech)
            {
                string recognizedText = e.Result.Text;
                
                if (string.IsNullOrWhiteSpace(recognizedText))
                    return;

                // 중복 제거
                if (IsDuplicateSentence(recognizedText))
                    return;

                _processedSentences.Add(recognizedText);
                _lastRecognizedText = recognizedText;

                // 신뢰도 추출 (Azure는 JSON에 포함)
                double confidence = ExtractConfidence(e.Result);

                if (confidence < MinConfidenceThreshold)
                {
                    Console.WriteLine($"[Audio] 낮은 신뢰도로 무시: {confidence:F2} < {MinConfidenceThreshold}");
                    return;
                }

                // 현재 재생 중인 응용프로그램 식별
                string currentApp = await IdentifyPlayingApplicationAsync();

                // 이벤트 발생
                OnAudioTranscribed(new AudioTextEventArgs
                {
                    Text = recognizedText,
                    Confidence = confidence,
                    ApplicationName = currentApp,
                    TranscriptionTime = DateTime.Now,
                    AudioDuration = TimeSpan.FromMilliseconds(BufferDurationMs)
                });

                Console.WriteLine($"[Audio] 인식: [{confidence:F2}] {recognizedText}");
            }
            else if (e.Result.Reason == ResultReason.NoMatch)
            {
                Console.WriteLine("[Audio] 음성 인식 실패 (NoMatch)");
            }
        }

        /// <summary>
        /// Azure STT 중간 인식 이벤트 (실시간 피드백용)
        /// </summary>
        private void OnSpeechRecognizing(object sender, SpeechRecognitionEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(e.Result.Text))
            {
                // 실시간 자막용 (선택적)
                Console.WriteLine($"[Audio] 인식 중: {e.Result.Text}");
            }
        }

        /// <summary>
        /// 인식 취소 이벤트
        /// </summary>
        private void OnRecognitionCanceled(object sender, SpeechRecognitionCanceledEventArgs e)
        {
            Console.WriteLine($"[Audio] 인식 취소: {e.Reason}");
            
            if (e.Reason == CancellationReason.Error)
            {
                OnAudioError(new AudioErrorEventArgs
                {
                    ErrorMessage = $"Azure STT 오류: {e.ErrorDetails}",
                    Exception = null
                });
            }
        }

        /// <summary>
        /// Azure 결과에서 신뢰도 추출
        /// </summary>
        private double ExtractConfidence(SpeechRecognitionResult result)
        {
            try
            {
                // Azure는 JSON 형태로 confidence를 제공
                var json = result.Properties.GetProperty(PropertyId.SpeechServiceResponse_JsonResult);
                
                if (string.IsNullOrEmpty(json))
                    return 0.8; // 기본값

                // JSON 파싱 (간단한 구현)
                if (json.Contains("\"Confidence\":"))
                {
                    int startIdx = json.IndexOf("\"Confidence\":") + 13;
                    int endIdx = json.IndexOf(",", startIdx);
                    if (endIdx == -1)
                        endIdx = json.IndexOf("}", startIdx);

                    string confidenceStr = json.Substring(startIdx, endIdx - startIdx).Trim();
                    if (double.TryParse(confidenceStr, out double confidence))
                    {
                        return confidence;
                    }
                }

                return 0.8;
            }
            catch
            {
                return 0.8;
            }
        }

        /// <summary>
        /// 현재 재생 중인 응용프로그램 식별
        /// </summary>
        private async Task<string> IdentifyPlayingApplicationAsync()
        {
            try
            {
                // 1. 포커스된 창 확인
                var foregroundApp = _appMonitor.GetForegroundApplication();
                if (foregroundApp != null)
                {
                    bool isAudioTarget = await _appMonitor.IsCaptureTargetAsync(
                        foregroundApp.ProcessName, 
                        Data.Models.CaptureMode.AUDIO);

                    if (isAudioTarget)
                        return foregroundApp.ProcessName;
                }

                // 2. 오디오 세션 열거 (Windows Core Audio API)
                var audioApp = GetAudioPlayingApplication();
                if (audioApp != null)
                    return audioApp;

                // 3. Unknown
                return null;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Audio] 응용프로그램 식별 실패: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Windows Audio Session에서 재생 중인 앱 찾기
        /// </summary>
        private string GetAudioPlayingApplication()
        {
            try
            {
                var enumerator = new MMDeviceEnumerator();
                var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);

                var sessionManager = device.AudioSessionManager;
                var sessions = sessionManager.Sessions;

                for (int i = 0; i < sessions.Count; i++)
                {
                    var session = sessions[i];
                    

                    if (session.State == NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateActive)
                    {
                        uint processId = session.GetProcessID;
                        if (processId > 0)
                        {
                            try
                            {
                                var process = System.Diagnostics.Process.GetProcessById((int)processId);
                                return process.ProcessName + ".exe";
                            }
                            catch { }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Audio] 오디오 세션 열거 실패: {ex.Message}");
            }

            return null;
        }

        /// <summary>
        /// 중복 문장 확인
        /// </summary>
        private bool IsDuplicateSentence(string text)
        {
            if (_processedSentences.Contains(text))
                return true;

            // 최근 3초 이내 동일 텍스트 확인
            if (!string.IsNullOrEmpty(_lastRecognizedText))
            {
                if (_lastRecognizedText.Equals(text, StringComparison.OrdinalIgnoreCase))
                {
                    if ((DateTime.Now - _lastProcessedTime).TotalSeconds < 3)
                        return true;
                }
            }

            _lastProcessedTime = DateTime.Now;
            
            // 캐시 크기 제한 (메모리 관리)
            if (_processedSentences.Count > 100)
            {
                _processedSentences.Clear();
            }

            return false;
        }

        /// <summary>
        /// 언어 코드 변환 (ISO 639-1 → Azure Speech Language Code)
        /// </summary>
        private string ConvertToAzureLanguageCode(string isoCode)
        {
            var mapping = new Dictionary<string, string>
            {
                { "EN", "en-US" },
                { "KO", "ko-KR" },
                { "JA", "ja-JP" },
                { "ZH", "zh-CN" },
                { "ES", "es-ES" },
                { "FR", "fr-FR" },
                { "DE", "de-DE" }
            };

            return mapping.ContainsKey(isoCode.ToUpper()) ? mapping[isoCode.ToUpper()] : "en-US";
        }

        /// <summary>
        /// 캡처 중지
        /// </summary>
        public async Task StopCapture()
        {
            _isCapturing = false;
            _processingTimer?.Dispose();
            _processingTimer = null;

            if (_loopbackCapture != null)
            {
                _loopbackCapture.StopRecording();
                _loopbackCapture.Dispose();
                _loopbackCapture = null;
            }

            if (_microphoneCapture != null)
            {
                _microphoneCapture.StopRecording();
                _microphoneCapture.Dispose();
                _microphoneCapture = null;
            }

            if (_speechRecognizer != null)
            {
                await _speechRecognizer.StopContinuousRecognitionAsync();
                _speechRecognizer.Dispose();
                _speechRecognizer = null;
            }

            _pushStream?.Close();
            _audioConfig?.Dispose();

            Console.WriteLine("[Audio] 캡처 중지");
        }

        /// <summary>
        /// 녹음 중지 이벤트
        /// </summary>
        private void OnRecordingStopped(object sender, StoppedEventArgs e)
        {
            if (e.Exception != null)
            {
                OnAudioError(new AudioErrorEventArgs
                {
                    ErrorMessage = $"녹음 중 오류: {e.Exception.Message}",
                    Exception = e.Exception
                });
            }
        }

        /// <summary>
        /// 이벤트 발생
        /// </summary>
        protected virtual void OnAudioTranscribed(AudioTextEventArgs e)
        {
            AudioTranscribed?.Invoke(this, e);
        }

        protected virtual void OnAudioError(AudioErrorEventArgs e)
        {
            AudioError?.Invoke(this, e);
        }

        public void Dispose()
        {
            StopCapture().Wait();
        }
    }

    #region Event Args

    public class AudioTextEventArgs : EventArgs
    {
        public string Text { get; set; }
        public double Confidence { get; set; }
        public string ApplicationName { get; set; }
        public DateTime TranscriptionTime { get; set; }
        public TimeSpan AudioDuration { get; set; }
    }

    public class AudioErrorEventArgs : EventArgs
    {
        public string ErrorMessage { get; set; }
        public Exception Exception { get; set; }
    }

    #endregion
}
