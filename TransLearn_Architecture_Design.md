# TransLearn 소프트웨어 아키텍처 설계 문서

## 📋 목차
1. [시스템 개요](#시스템-개요)
2. [아키텍처 설계](#아키텍처-설계)
3. [데이터베이스 설계](#데이터베이스-설계)
4. [모듈별 상세 설계](#모듈별-상세-설계)
5. [비동기 처리 전략](#비동기-처리-전략)
6. [응용프로그램별 캡처 전략](#응용프로그램별-캡처-전략)
7. [API 통합 설계](#api-통합-설계)
8. [보안 및 성능 고려사항](#보안-및-성능-고려사항)

---

## 1. 시스템 개요

### 1.1 프로젝트 목표
TransLearn은 사용자가 PC에서 접하는 모든 시청각 콘텐츠를 실시간으로 번역하고, 해당 데이터를 분석하여 개인 맞춤형 학습 자료를 제공하는 Standalone Desktop Application입니다.

### 1.2 핵심 기술 스택
```
┌─────────────────────────────────────────────────────────────┐
│ Frontend/UI Layer                                           │
│ - WPF (MVVM Pattern)                                        │
│ - .NET Framework 4.7.2+ / .NET 6/8                         │
│ - C# 10+                                                    │
└─────────────────────────────────────────────────────────────┘
                            ↓
┌─────────────────────────────────────────────────────────────┐
│ Business Logic Layer                                        │
│ - Capture Services (OCR, Audio)                            │
│ - Translation Manager                                       │
│ - Learning Analysis Engine                                  │
└─────────────────────────────────────────────────────────────┘
                            ↓
┌─────────────────────────────────────────────────────────────┐
│ Data Access Layer (DAO Pattern)                            │
│ - DatabaseManager (Singleton)                              │
│ - Entity Models + DAO Classes                              │
│ - SQLite Connection Pooling                                │
└─────────────────────────────────────────────────────────────┘
                            ↓
┌─────────────────────────────────────────────────────────────┐
│ External Services                                           │
│ - DeepL API (번역)                                         │
│ - Azure STT (음성 인식)                                    │
│ - Windows.Media.Ocr (OCR)                                  │
│ - Python (spaCy) via IronPython/Python.NET                 │
└─────────────────────────────────────────────────────────────┘
```

### 1.3 시스템 요구사항
- **OS**: Windows 10/11 (64-bit)
- **Runtime**: .NET Framework 4.7.2+ 또는 .NET 6/8
- **Python**: Python 3.9+ (spaCy 분석용)
- **Database**: SQLite 3.x
- **네트워크**: API 호출용 인터넷 연결 필수

---

## 2. 아키텍처 설계

### 2.1 전체 시스템 구조도

```
┌──────────────────────────────────────────────────────────────────────┐
│                         USER INTERFACE (WPF)                         │
│  ┌────────────┐  ┌────────────┐  ┌────────────┐  ┌────────────┐   │
│  │ Main View  │  │ Settings   │  │ Learning   │  │ History    │   │
│  │            │  │ View       │  │ View       │  │ View       │   │
│  └────────────┘  └────────────┘  └────────────┘  └────────────┘   │
│         ↕ViewModel (MVVM Pattern) ↕                                │
└──────────────────────────────────────────────────────────────────────┘
                              ↓
┌──────────────────────────────────────────────────────────────────────┐
│                      BUSINESS LOGIC LAYER                            │
│                                                                      │
│  ┌─────────────────────────┐    ┌─────────────────────────┐        │
│  │ ApplicationMonitor      │    │ TranslationManager      │        │
│  │ Service                 │    │                         │        │
│  │ - 응용프로그램 감지     │    │ - API 라우팅           │        │
│  │ - 캡처 대상 필터링      │    │ - 언어 감지            │        │
│  └─────────────────────────┘    └─────────────────────────┘        │
│                                                                      │
│  ┌───────────────────┐  ┌───────────────────┐  ┌─────────────────┐ │
│  │ OCR Capture       │  │ Audio Capture     │  │ Learning        │ │
│  │ Service           │  │ Service           │  │ Analysis        │ │
│  │ - BitBlt 화면캡처 │  │ - WASAPI Loopback │  │ Service         │ │
│  │ - Win.Media.Ocr   │  │ - Azure STT       │  │ - spaCy NLP     │ │
│  └───────────────────┘  └───────────────────┘  └─────────────────┘ │
└──────────────────────────────────────────────────────────────────────┘
                              ↓
┌──────────────────────────────────────────────────────────────────────┐
│                       DATA ACCESS LAYER (DAO)                        │
│                                                                      │
│  ┌────────────────┐  ┌────────────────┐  ┌─────────────────┐      │
│  │ DatabaseManager│  │ RawTranslation │  │ ApplicationFilter│      │
│  │ (Singleton)    │  │ DataDAO        │  │ DAO             │      │
│  └────────────────┘  └────────────────┘  └─────────────────┘      │
│                                                                      │
│  ┌────────────────┐  ┌────────────────┐  ┌─────────────────┐      │
│  │ LearnVocabulary│  │ LearningProgress│  │ UserSettings    │      │
│  │ DAO            │  │ DAO             │  │ DAO             │      │
│  └────────────────┘  └────────────────┘  └─────────────────┘      │
└──────────────────────────────────────────────────────────────────────┘
                              ↓
┌──────────────────────────────────────────────────────────────────────┐
│                      DATABASE (SQLite)                               │
│  %LocalAppData%/TransLearn/TransLearnData.db                        │
│                                                                      │
│  Tables: RawTranslationData, LearnVocabulary, LearnSentences,      │
│          ApplicationFilters, LearningProgress, UserSettings         │
└──────────────────────────────────────────────────────────────────────┘
```

### 2.2 MVVM 패턴 적용

```
View (XAML)
    ↕ Data Binding
ViewModel (INotifyPropertyChanged)
    ↕ Service Calls
Model + Services
    ↕ DAO Pattern
Database
```

#### 주요 ViewModel 구조
```csharp
public class MainViewModel : ViewModelBase
{
    private readonly OCRCaptureService _ocrService;
    private readonly AudioCaptureService _audioService;
    private readonly TranslationManager _translationManager;
    private readonly ApplicationMonitorService _appMonitor;
    
    public ObservableCollection<TranslationItem> RecentTranslations { get; set; }
    public bool IsOCRCaptureEnabled { get; set; }
    public bool IsAudioCaptureEnabled { get; set; }
    
    public ICommand StartCaptureCommand { get; }
    public ICommand StopCaptureCommand { get; }
    public ICommand ToggleOCRCommand { get; }
    public ICommand ToggleAudioCommand { get; }
}
```

---

## 3. 데이터베이스 설계

### 3.1 ERD (Entity Relationship Diagram)

```
┌────────────────────────┐
│ RawTranslationData     │
├────────────────────────┤
│ Id (PK)                │
│ Timestamp              │
│ SourceText             │
│ TranslatedText         │
│ SourceLanguage         │
│ TargetLanguage         │
│ MediaType              │
│ ApplicationName        │◄───────┐
│ WindowTitle            │        │
│ ConfidenceScore        │        │
│ ProcessedForLearning   │        │
│ IsFiltered             │        │
│ CreatedDate            │        │
└────────────────────────┘        │
        │                          │
        │ 1:N                      │
        ↓                          │
┌────────────────────────┐        │
│ LearnSentences         │        │
├────────────────────────┤        │
│ Id (PK)                │        │
│ OriginalSentence       │        │
│ TranslatedSentence     │        │
│ GrammarScore           │        │
│ Complexity             │        │
│ ContainsVocabIds (JSON)│        │
│ UsageCount             │        │
│ SourceRawId (FK)       │────────┘
└────────────────────────┘
        │
        │ 1:N
        ↓
┌────────────────────────┐
│ LearnVocabulary        │
├────────────────────────┤
│ Id (PK)                │
│ OriginalWord           │
│ TranslatedWord         │
│ PartOfSpeech           │
│ Frequency              │
│ DifficultyLevel        │
│ FirstSeen              │
│ LastSeen               │
│ ContextSentenceId (FK) │
│ UserMarked             │
│ MasteryLevel           │
└────────────────────────┘
        │
        │ 1:N
        ↓
┌────────────────────────┐
│ LearningProgress       │
├────────────────────────┤
│ Id (PK)                │
│ VocabId (FK)           │
│ QuizDate               │
│ IsCorrect              │
│ ResponseTime           │
│ QuizType               │
└────────────────────────┘

┌────────────────────────┐
│ ApplicationFilters     │
├────────────────────────┤
│ Id (PK)                │
│ ApplicationName (UQ)   │
│ DisplayName            │
│ IsEnabled              │
│ CaptureMode            │
│ Priority               │
│ SourceLanguage         │
│ LastCaptured           │
└────────────────────────┘

┌────────────────────────┐
│ UserSettings           │
├────────────────────────┤
│ Key (PK)               │
│ Value                  │
│ DataType               │
│ Category               │
│ Description            │
└────────────────────────┘
```

### 3.2 인덱스 전략
```sql
-- 성능 최적화를 위한 주요 인덱스
CREATE INDEX idx_raw_timestamp ON RawTranslationData(Timestamp);
CREATE INDEX idx_raw_app ON RawTranslationData(ApplicationName);
CREATE INDEX idx_vocab_frequency ON LearnVocabulary(Frequency DESC);
CREATE INDEX idx_app_enabled ON ApplicationFilters(IsEnabled);
```

---

## 4. 모듈별 상세 설계

### 4.1 OCR Capture Module

#### 4.1.1 기능 흐름
```
1. ApplicationMonitor가 포커스된 창 감지
   ↓
2. ApplicationFilter 확인 (OCR 캡처 활성화 여부)
   ↓
3. BitBlt API로 특정 윈도우 영역 캡처
   ↓
4. Windows.Media.Ocr로 텍스트 추출
   ↓
5. 신뢰도(ConfidenceScore) 임계값 검증
   ↓
6. TranslationManager로 번역 요청
   ↓
7. UI 오버레이 출력 (Fast Track)
   ↓
8. DB 저장 (Slow Track - 비동기)
```

#### 4.1.2 핵심 클래스 설계
```csharp
public class OCRCaptureService
{
    private readonly ApplicationMonitorService _appMonitor;
    private readonly OcrEngine _ocrEngine;
    private readonly System.Threading.Timer _captureTimer;
    
    // 설정
    public int CaptureIntervalMs { get; set; } = 1000;
    public double MinConfidenceThreshold { get; set; } = 0.7;
    
    // 이벤트
    public event EventHandler<TextCapturedEventArgs> TextCaptured;
    
    // 메서드
    public void StartCapture(IntPtr targetWindowHandle);
    public void StopCapture();
    private Bitmap CaptureWindow(IntPtr hWnd, RECT region);
    private async Task<OcrResult> RecognizeTextAsync(Bitmap image);
}

public class TextCapturedEventArgs : EventArgs
{
    public string Text { get; set; }
    public double Confidence { get; set; }
    public string ApplicationName { get; set; }
    public DateTime CaptureTime { get; set; }
}
```

### 4.2 Audio Capture Module

#### 4.2.1 기능 흐름
```
1. WASAPI Loopback 모드로 시스템 오디오 스트림 캡처
   ↓
2. 오디오 버퍼 축적 (1~3초 단위)
   ↓
3. ApplicationMonitor로 현재 재생 중인 응용프로그램 식별
   ↓
4. ApplicationFilter 확인 (Audio 캡처 활성화 여부)
   ↓
5. Azure STT API로 음성→텍스트 변환
   ↓
6. 신뢰도 검증 + 중복 제거
   ↓
7. TranslationManager로 번역 요청
   ↓
8. UI 출력 (Fast Track)
   ↓
9. DB 저장 (Slow Track)
```

#### 4.2.2 핵심 클래스 설계
```csharp
public class AudioCaptureService
{
    private readonly WasapiLoopbackCapture _capture;
    private readonly AudioBufferManager _bufferManager;
    private readonly AzureSTTClient _sttClient;
    private readonly ApplicationMonitorService _appMonitor;
    
    // 설정
    public int BufferDurationMs { get; set; } = 2000;
    public double MinConfidenceThreshold { get; set; } = 0.6;
    
    // 이벤트
    public event EventHandler<AudioTextEventArgs> AudioTranscribed;
    
    // 메서드
    public void StartListening();
    public void StopListening();
    private async Task ProcessAudioBufferAsync(byte[] audioData);
    private string IdentifyPlayingApplication();
}

public class AudioTextEventArgs : EventArgs
{
    public string Text { get; set; }
    public double Confidence { get; set; }
    public string ApplicationName { get; set; }
    public TimeSpan AudioDuration { get; set; }
}
```

### 4.3 Translation Manager

#### 4.3.1 API 라우팅 전략
```csharp
public class TranslationManager
{
    private readonly Dictionary<string, ITranslationAPI> _apiClients;
    private readonly UserSettingsDAO _settingsDAO;
    
    // 우선순위: DeepL → Gemini → Google Translate (Fallback)
    public async Task<TranslationResult> TranslateAsync(
        string text, 
        string sourceLang, 
        string targetLang)
    {
        string preferredAPI = await _settingsDAO.GetValueAsync("TranslationAPI");
        
        try
        {
            return await _apiClients[preferredAPI].TranslateAsync(text, sourceLang, targetLang);
        }
        catch (Exception ex)
        {
            // Fallback to next available API
            Console.WriteLine($"[Translation] {preferredAPI} 실패, Fallback 시작");
            return await TryFallbackAPIs(text, sourceLang, targetLang);
        }
    }
}

public interface ITranslationAPI
{
    Task<TranslationResult> TranslateAsync(string text, string sourceLang, string targetLang);
    Task<string> DetectLanguageAsync(string text);
    bool IsAvailable();
}

public class DeepLTranslationAPI : ITranslationAPI { /* 구현 */ }
public class GeminiTranslationAPI : ITranslationAPI { /* 구현 */ }
public class GoogleTranslateAPI : ITranslationAPI { /* 구현 */ }
```

---

## 5. 비동기 처리 전략

### 5.1 Fast Track vs Slow Track 분리

#### Fast Track (UI 출력 우선)
```csharp
// OCR/STT → 번역 → UI 출력 (목표: 2초 이내)
public async Task<TranslationResult> FastTrackPipeline(CaptureData data)
{
    // 1. 번역 (우선순위 높음)
    var translation = await _translationManager.TranslateAsync(
        data.SourceText, 
        data.SourceLanguage, 
        data.TargetLanguage
    );
    
    // 2. 즉시 UI 출력
    await Dispatcher.InvokeAsync(() => 
    {
        ShowOverlay(translation);
    });
    
    // 3. Slow Track로 전달 (Fire-and-Forget)
    _ = Task.Run(() => SlowTrackPipeline(data, translation));
    
    return translation;
}
```

#### Slow Track (데이터 저장 및 분석)
```csharp
// DB 저장 → NLP 분석 → 학습 데이터 생성 (백그라운드)
private async Task SlowTrackPipeline(CaptureData data, TranslationResult translation)
{
    try
    {
        // 1. Raw 데이터 저장
        var rawId = await _rawDataDAO.InsertAsync(new RawTranslationData
        {
            SourceText = data.SourceText,
            TranslatedText = translation.TranslatedText,
            MediaType = data.MediaType,
            ApplicationName = data.ApplicationName,
            ConfidenceScore = data.Confidence
        });
        
        // 2. 필터링 (문법 검증)
        if (!await _nlpService.IsGrammaticallyValid(translation.TranslatedText))
        {
            await _rawDataDAO.MarkAsFilteredAsync(rawId);
            return;
        }
        
        // 3. 학습 데이터 추출 (spaCy)
        var learningData = await _nlpService.ExtractLearningData(
            translation.TranslatedText, 
            translation.SourceText
        );
        
        // 4. 학습 DB 업데이트
        await _vocabDAO.UpsertVocabularyAsync(learningData);
        
        // 5. 처리 완료 표시
        await _rawDataDAO.MarkAsProcessedAsync(rawId);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[SlowTrack] 처리 실패: {ex.Message}");
    }
}
```

### 5.2 비동기 Queue 관리
```csharp
public class AsyncProcessingQueue
{
    private readonly Channel<RawTranslationData> _queue;
    private readonly Task _processingTask;
    
    public AsyncProcessingQueue()
    {
        _queue = Channel.CreateUnbounded<RawTranslationData>();
        _processingTask = Task.Run(ProcessQueueAsync);
    }
    
    public async Task EnqueueAsync(RawTranslationData data)
    {
        await _queue.Writer.WriteAsync(data);
    }
    
    private async Task ProcessQueueAsync()
    {
        await foreach (var item in _queue.Reader.ReadAllAsync())
        {
            try
            {
                await SlowTrackPipeline(item);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Queue] 처리 실패: {ex.Message}");
            }
        }
    }
}
```

---

## 6. 응용프로그램별 캡처 전략

### 6.1 자동 응용프로그램 인식 흐름

```
┌─────────────────────────────────────────────────────────────┐
│ 1. 포커스 변경 감지 (Win32 Hook)                           │
│    - WH_CALLWNDPROC Hook으로 WM_ACTIVATE 메시지 감지       │
└─────────────────────────────────────────────────────────────┘
                         ↓
┌─────────────────────────────────────────────────────────────┐
│ 2. ApplicationMonitorService.GetForegroundApplication()    │
│    - GetForegroundWindow() → 프로세스 정보 추출            │
│    - ProcessName, WindowTitle, WindowRect 수집             │
└─────────────────────────────────────────────────────────────┘
                         ↓
┌─────────────────────────────────────────────────────────────┐
│ 3. ApplicationFilterDAO 조회                               │
│    - 캐시 확인 (5분 TTL)                                   │
│    - 없으면 AutoRegisterApplicationAsync() 실행            │
└─────────────────────────────────────────────────────────────┘
                         ↓
┌─────────────────────────────────────────────────────────────┐
│ 4. 캡처 모드 확인                                          │
│    - IsEnabled == true?                                    │
│    - CaptureMode == OCR/AUDIO/BOTH?                        │
└─────────────────────────────────────────────────────────────┘
                         ↓
┌─────────────────────────────────────────────────────────────┐
│ 5. 캡처 서비스 시작                                        │
│    - OCRCaptureService.StartCapture(windowHandle)          │
│    - AudioCaptureService.SetTargetApplication(processName) │
└─────────────────────────────────────────────────────────────┘
```

### 6.2 특수 케이스 처리

#### 게임 (FullScreen Exclusive Mode)
```csharp
public class FullScreenCaptureHandler
{
    // DirectX/Vulkan 게임의 경우 Desktop Duplication API 사용
    public Bitmap CaptureFullscreenApplication(string processName)
    {
        using (var duplicator = new DesktopDuplicator(0)) // Primary Monitor
        {
            var frame = duplicator.GetLatestFrame();
            return frame?.DesktopImage;
        }
    }
}
```

#### 웹 브라우저 (탭별 분리)
```csharp
// Chrome/Edge의 경우 WindowTitle에서 탭 제목 추출
public string ExtractBrowserTabInfo(string windowTitle)
{
    // "YouTube - Google Chrome" → "YouTube"
    var parts = windowTitle.Split(new[] { " - " }, StringSplitOptions.None);
    return parts.Length > 1 ? parts[0] : windowTitle;
}
```

---

## 7. API 통합 설계

### 7.1 DeepL API 통합
```csharp
public class DeepLTranslationAPI : ITranslationAPI
{
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;
    
    public async Task<TranslationResult> TranslateAsync(
        string text, string sourceLang, string targetLang)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "https://api-free.deepl.com/v2/translate");
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            { "auth_key", _apiKey },
            { "text", text },
            { "source_lang", sourceLang },
            { "target_lang", targetLang }
        });
        
        var response = await _httpClient.SendAsync(request);
        var json = await response.Content.ReadAsStringAsync();
        
        // JSON 파싱 및 결과 반환
        return ParseDeepLResponse(json);
    }
}
```

### 7.2 Azure STT 통합
```csharp
public class AzureSTTClient
{
    private readonly SpeechRecognizer _recognizer;
    
    public async Task<SpeechRecognitionResult> RecognizeAsync(byte[] audioData)
    {
        using (var audioInput = AudioConfig.FromStreamInput(
            new PushAudioInputStream(AudioStreamFormat.GetWaveFormatPCM(16000, 16, 1))))
        {
            audioInput.Write(audioData);
            var result = await _recognizer.RecognizeOnceAsync();
            
            return new SpeechRecognitionResult
            {
                Text = result.Text,
                Confidence = result.Properties.GetProperty(
                    PropertyId.SpeechServiceResponse_JsonResult)
            };
        }
    }
}
```

### 7.3 Windows.Media.Ocr 통합
```csharp
public class WindowsOCREngine
{
    private readonly OcrEngine _engine;
    
    public WindowsOCREngine(string languageCode = "en")
    {
        var language = new Language(languageCode);
        _engine = OcrEngine.TryCreateFromLanguage(language);
    }
    
    public async Task<OcrResult> RecognizeAsync(Bitmap image)
    {
        using (var stream = new MemoryStream())
        {
            image.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
            stream.Seek(0, SeekOrigin.Begin);
            
            var decoder = await BitmapDecoder.CreateAsync(stream.AsRandomAccessStream());
            var softwareBitmap = await decoder.GetSoftwareBitmapAsync();
            
            var ocrResult = await _engine.RecognizeAsync(softwareBitmap);
            
            return new OcrResult
            {
                Text = ocrResult.Text,
                Lines = ocrResult.Lines.Select(l => new OcrLine
                {
                    Text = l.Text,
                    Words = l.Words.Select(w => w.Text).ToList()
                }).ToList()
            };
        }
    }
}
```

---

## 8. 보안 및 성능 고려사항

### 8.1 API 키 보안
```csharp
// Windows DPAPI (Data Protection API) 사용
public class SecureSettingsManager
{
    public void SaveApiKey(string keyName, string apiKey)
    {
        byte[] encrypted = ProtectedData.Protect(
            Encoding.UTF8.GetBytes(apiKey),
            null,
            DataProtectionScope.CurrentUser
        );
        
        _settingsDAO.SetValue(keyName, Convert.ToBase64String(encrypted));
    }
    
    public string LoadApiKey(string keyName)
    {
        string encryptedBase64 = _settingsDAO.GetValue(keyName);
        byte[] encrypted = Convert.FromBase64String(encryptedBase64);
        
        byte[] decrypted = ProtectedData.Unprotect(
            encrypted,
            null,
            DataProtectionScope.CurrentUser
        );
        
        return Encoding.UTF8.GetString(decrypted);
    }
}
```

### 8.2 성능 최적화

#### 메모리 관리
```csharp
// 이미지 캡처 후 즉시 Dispose
using (var bitmap = CaptureWindow(hWnd))
{
    var ocrResult = await RecognizeTextAsync(bitmap);
    // bitmap은 using 블록 종료 시 자동 해제
}

// 오래된 데이터 자동 정리
await _scheduler.ScheduleAsync(async () =>
{
    int retentionDays = await _settingsDAO.GetIntValueAsync("MaxRawDataRetention");
    await _rawDataDAO.CleanupOldDataAsync(retentionDays);
}, TimeSpan.FromDays(1));
```

#### CPU 사용률 제어
```csharp
// OCR 캡처 간격 동적 조정
public class AdaptiveCaptureScheduler
{
    private int _currentIntervalMs = 1000;
    
    public void AdjustInterval(double cpuUsage)
    {
        if (cpuUsage > 80)
            _currentIntervalMs = Math.Min(_currentIntervalMs + 200, 3000);
        else if (cpuUsage < 50)
            _currentIntervalMs = Math.Max(_currentIntervalMs - 200, 500);
    }
}
```

### 8.3 에러 핸들링
```csharp
public class ResilientTranslationManager
{
    public async Task<TranslationResult> TranslateWithRetryAsync(
        string text, int maxRetries = 3)
    {
        for (int i = 0; i < maxRetries; i++)
        {
            try
            {
                return await _translationManager.TranslateAsync(text);
            }
            catch (HttpRequestException ex) when (i < maxRetries - 1)
            {
                Console.WriteLine($"[Retry {i+1}] 번역 실패, 재시도 중...");
                await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, i))); // Exponential backoff
            }
        }
        
        throw new Exception("번역 실패: 최대 재시도 횟수 초과");
    }
}
```

---

## 9. 배포 전략

### 9.1 빌드 구성
```xml
<!-- .csproj 파일 -->
<PropertyGroup>
  <OutputType>WinExe</OutputType>
  <TargetFramework>net6.0-windows</TargetFramework>
  <UseWPF>true</UseWPF>
  <PublishSingleFile>true</PublishSingleFile>
  <SelfContained>true</SelfContained>
  <RuntimeIdentifier>win-x64</RuntimeIdentifier>
  <IncludeNativeLibrariesForSelfExtract>true</IncludeNativeLibrariesForSelfExtract>
</PropertyGroup>
```

### 9.2 설치 프로그램
- **Inno Setup** 또는 **WiX Toolset** 사용
- 필수 구성요소 자동 설치:
  - .NET 6 Runtime
  - Python 3.9+ (spaCy용)
  - Visual C++ Redistributable

---

## 10. 테스트 계획

### 10.1 단위 테스트 (NUnit/xUnit)
```csharp
[Test]
public async Task OCRService_ShouldExtractText_FromScreenshot()
{
    // Arrange
    var ocrService = new OCRCaptureService();
    var testImage = LoadTestImage("sample_text.png");
    
    // Act
    var result = await ocrService.RecognizeTextAsync(testImage);
    
    // Assert
    Assert.That(result.Text, Does.Contain("Expected Text"));
    Assert.That(result.Confidence, Is.GreaterThan(0.7));
}
```

### 10.2 통합 테스트
- 실제 응용프로그램 캡처 시나리오
- API 호출 성공/실패 시나리오
- 데이터베이스 CRUD 작업

### 10.3 성능 테스트
- OCR 처리 지연 시간 측정 (목표: <1.5초)
- STT 처리 지연 시간 측정 (목표: <2초)
- 메모리 누수 검사 (24시간 연속 실행)

---

## 11. 향후 확장 계획

### Phase 2 기능
- [ ] 모바일 연동 (Android/iOS 앱)
- [ ] 클라우드 동기화 (선택적)
- [ ] 실시간 협업 번역 (WebRTC)
- [ ] AI 음성 합성 (TTS)
- [ ] 커스텀 번역 엔진 훈련

### Phase 3 기능
- [ ] 브라우저 확장 프로그램
- [ ] 게임 오버레이 SDK
- [ ] 엔터프라이즈 버전 (팀 학습 분석)

---

**문서 버전**: 1.0.0  
**최종 수정일**: 2025-01-26  
**작성자**: TransLearn Development Team
