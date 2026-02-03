# TransLearn - 프로젝트 설정 및 패키지 가이드

## 📦 필수 NuGet 패키지

### 1. 데이터베이스 (SQLite)
```bash
Install-Package System.Data.SQLite.Core -Version 1.0.118
```
- SQLite 데이터베이스 연결 및 쿼리 실행

### 2. 오디오 캡처 (NAudio)
```bash
Install-Package NAudio -Version 2.2.1
```
- WASAPI Loopback 캡처
- 오디오 포맷 변환
- 마이크 입력 처리

### 3. Azure Speech Service (STT)
```bash
Install-Package Microsoft.CognitiveServices.Speech -Version 1.34.0
```
- 음성 → 텍스트 변환 (Speech-to-Text)
- Continuous Recognition 지원

### 4. Windows OCR (UWP APIs)
```xml
<!-- .csproj 파일에 추가 -->
<ItemGroup>
  <PackageReference Include="Microsoft.Windows.SDK.Contracts" Version="10.0.22621.2" />
</ItemGroup>
```
- Windows.Media.Ocr 사용
- UWP API 접근

### 5. HTTP 클라이언트 (번역 API)
```bash
Install-Package System.Net.Http.Json -Version 8.0.0
```
- DeepL, Gemini, Google Translate API 호출

### 6. JSON 처리
```bash
Install-Package System.Text.Json -Version 8.0.0
```
- API 응답 파싱
- 설정 직렬화

### 7. Python 연동 (선택적 - spaCy용)
```bash
Install-Package Python.Runtime -Version 3.0.3
# 또는
Install-Package IronPython -Version 3.4.1
```
- Python spaCy 라이브러리 호출
- NLP 분석

---

## 🛠️ 프로젝트 파일 구조

```
TransLearn/
├── TransLearn.csproj
├── App.xaml
├── App.xaml.cs
├── MainWindow.xaml
├── MainWindow.xaml.cs
│
├── Data/
│   ├── DatabaseManager.cs
│   ├── Models/
│   │   ├── RawTranslationData.cs
│   │   ├── ApplicationFilter.cs
│   │   └── UserSetting.cs
│   └── DAO/
│       ├── RawTranslationDataDAO.cs
│       ├── ApplicationFilterDAO.cs
│       └── UserSettingsDAO.cs
│
├── Services/
│   ├── ApplicationMonitorService.cs
│   ├── CaptureCoordinator.cs
│   ├── Capture/
│   │   ├── OCRCaptureService.cs
│   │   └── AudioCaptureService.cs
│   └── Translation/
│       └── TranslationManager.cs
│
├── ViewModels/
│   ├── ViewModelBase.cs
│   ├── MainViewModel.cs
│   ├── SettingsViewModel.cs
│   └── LearningViewModel.cs
│
├── Views/
│   ├── MainView.xaml
│   ├── SettingsView.xaml
│   ├── LearningView.xaml
│   └── HistoryView.xaml
│
└── Resources/
    ├── TransLearn_Database_Schema.sql
    └── Styles/
        └── MainStyles.xaml
```

---

## 📝 .csproj 파일 구성 예시

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net6.0-windows</TargetFramework>
    <UseWPF>true</UseWPF>
    <ApplicationManifest>app.manifest</ApplicationManifest>
    <Platforms>x64</Platforms>
    <RuntimeIdentifiers>win-x64</RuntimeIdentifiers>
    <SelfContained>true</SelfContained>
    <PublishSingleFile>true</PublishSingleFile>
    <IncludeNativeLibrariesForSelfExtract>true</IncludeNativeLibrariesForSelfExtract>
    <EnableWindowsTargeting>true</EnableWindowsTargeting>
  </PropertyGroup>

  <ItemGroup>
    <!-- Database -->
    <PackageReference Include="System.Data.SQLite.Core" Version="1.0.118" />
    
    <!-- Audio -->
    <PackageReference Include="NAudio" Version="2.2.1" />
    <PackageReference Include="Microsoft.CognitiveServices.Speech" Version="1.34.0" />
    
    <!-- UWP APIs (OCR) -->
    <PackageReference Include="Microsoft.Windows.SDK.Contracts" Version="10.0.22621.2" />
    
    <!-- HTTP & JSON -->
    <PackageReference Include="System.Net.Http.Json" Version="8.0.0" />
    <PackageReference Include="System.Text.Json" Version="8.0.0" />
    
    <!-- Python Interop (선택) -->
    <PackageReference Include="Python.Runtime" Version="3.0.3" />
    
    <!-- MVVM Toolkit -->
    <PackageReference Include="CommunityToolkit.Mvvm" Version="8.2.2" />
  </ItemGroup>

  <ItemGroup>
    <!-- SQL 스키마 파일을 빌드 시 복사 -->
    <None Update="Resources\TransLearn_Database_Schema.sql">
      <CopyToOutputDirectory>Always</CopyToOutputDirectory>
    </None>
  </ItemGroup>
</Project>
```

---

## 🚀 빌드 및 실행 가이드

### 1. 개발 환경 설정
- **Visual Studio 2022** (또는 VS Code + C# Extension)
- **.NET 6.0 SDK** 이상
- **Windows 10/11** (64-bit)

### 2. NuGet 패키지 복원
```bash
dotnet restore
```

### 3. 빌드
```bash
dotnet build --configuration Release
```

### 4. 실행
```bash
dotnet run
```

### 5. 단일 실행 파일 생성 (배포용)
```bash
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

출력 경로: `bin\Release\net6.0-windows\win-x64\publish\TransLearn.exe`

---

## ⚙️ app.manifest 설정 (관리자 권한)

일부 Win32 API 호출을 위해 관리자 권한이 필요할 수 있습니다.

```xml
<?xml version="1.0" encoding="utf-8"?>
<assembly manifestVersion="1.0" xmlns="urn:schemas-microsoft-com:asm.v1">
  <assemblyIdentity version="1.0.0.0" name="TransLearn.app"/>
  <trustInfo xmlns="urn:schemas-microsoft-com:asm.v2">
    <security>
      <requestedPrivileges xmlns="urn:schemas-microsoft-com:asm.v3">
        <!-- UAC 관리자 권한 요청 (선택적) -->
        <requestedExecutionLevel level="requireAdministrator" uiAccess="false" />
      </requestedPrivileges>
    </security>
  </trustInfo>
  
  <!-- Windows 10/11 호환성 -->
  <compatibility xmlns="urn:schemas-microsoft-com:compatibility.v1">
    <application>
      <supportedOS Id="{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}" />
    </application>
  </compatibility>
</assembly>
```

---

## 🐍 Python 환경 설정 (spaCy용)

### 1. Python 3.9+ 설치
```bash
python --version
```

### 2. spaCy 설치
```bash
pip install spacy
python -m spacy download en_core_web_sm
python -m spacy download ko_core_news_sm
```

### 3. Python.NET 연동 예시
```csharp
using Python.Runtime;

public class SpacyNLPService
{
    public void Initialize()
    {
        Runtime.PythonDLL = @"C:\Python39\python39.dll"; // Python 경로
        PythonEngine.Initialize();
        
        dynamic spacy = Py.Import("spacy");
        dynamic nlp = spacy.load("en_core_web_sm");
        
        // 사용 예시
        dynamic doc = nlp("This is a test sentence.");
        foreach (dynamic token in doc)
        {
            Console.WriteLine($"{token.text} - {token.pos_}");
        }
    }
}
```

---

## 🔑 API 키 설정 방법

### 1. 첫 실행 시 Settings 화면에서 입력
- DeepL API Key
- Azure Speech API Key + Region
- Gemini API Key

### 2. 또는 직접 DB에 삽입
```sql
INSERT INTO UserSettings (Key, Value) VALUES 
('DeepLApiKey', 'YOUR_DEEPL_KEY_HERE'),
('AzureSTTKey', 'YOUR_AZURE_KEY_HERE'),
('AzureSTTRegion', 'eastus'),
('GeminiApiKey', 'YOUR_GEMINI_KEY_HERE');
```

---

## 📊 성능 최적화 팁

### 1. 릴리스 빌드 최적화
```xml
<PropertyGroup Condition="'$(Configuration)'=='Release'">
  <Optimize>true</Optimize>
  <DebugType>none</DebugType>
  <DebugSymbols>false</DebugSymbols>
</PropertyGroup>
```

### 2. SQLite 성능 튜닝
```csharp
// DatabaseManager.cs에 추가
public void OptimizeDatabaseSettings()
{
    using (var connection = GetConnection())
    {
        connection.Open();
        using (var command = new SQLiteCommand(connection))
        {
            // WAL 모드 활성화 (Write-Ahead Logging)
            command.CommandText = "PRAGMA journal_mode = WAL;";
            command.ExecuteNonQuery();
            
            // 캐시 크기 증가
            command.CommandText = "PRAGMA cache_size = 10000;";
            command.ExecuteNonQuery();
            
            // Synchronous OFF (속도 우선)
            command.CommandText = "PRAGMA synchronous = NORMAL;";
            command.ExecuteNonQuery();
        }
    }
}
```

### 3. 메모리 관리
- Bitmap 객체는 반드시 `using` 블록 사용
- 이벤트 핸들러 해제 (`-= OnEvent`)
- 주기적으로 `GC.Collect()` 호출 (신중하게)

---

## 🧪 테스트 프로젝트 설정

### 1. xUnit 테스트 프로젝트 추가
```bash
dotnet new xunit -n TransLearn.Tests
cd TransLearn.Tests
dotnet add reference ../TransLearn/TransLearn.csproj
```

### 2. 테스트 패키지
```bash
Install-Package xunit
Install-Package xunit.runner.visualstudio
Install-Package Moq
Install-Package FluentAssertions
```

### 3. 예시 테스트
```csharp
[Fact]
public async Task OCRService_ShouldRecognizeText()
{
    // Arrange
    var ocrService = new OCRCaptureService();
    
    // Act
    var result = await ocrService.RecognizeTextAsync(testBitmap);
    
    // Assert
    result.Text.Should().Contain("Expected");
    result.Confidence.Should().BeGreaterThan(0.7);
}
```

---

## 📄 라이선스 및 법적 고지

### 사용된 오픈소스 라이브러리
- **NAudio**: MIT License
- **System.Data.SQLite**: Public Domain
- **Microsoft.CognitiveServices.Speech**: Microsoft License
- **Python.NET**: MIT License

### API 서비스 약관
- **DeepL**: https://www.deepl.com/pro-license
- **Azure Speech**: https://azure.microsoft.com/pricing/details/cognitive-services/
- **Google Translate**: Fair Use Policy

---

## 🐛 트러블슈팅

### 문제: "Windows.Media.Ocr을 찾을 수 없습니다"
**해결책**: 
- `Microsoft.Windows.SDK.Contracts` NuGet 패키지 설치
- 프로젝트 타겟을 `net6.0-windows` 이상으로 설정

### 문제: "WASAPI 캡처 실패"
**해결책**:
- 관리자 권한으로 실행
- 오디오 드라이버 업데이트
- NAudio 버전 확인 (2.2.1 권장)

### 문제: "Azure STT 인증 실패"
**해결책**:
- API 키 및 리전 확인
- 네트워크 연결 확인
- Azure Portal에서 할당량 확인

---

## 📚 추가 참고 자료

- [NAudio Documentation](https://github.com/naudio/NAudio)
- [Azure Speech SDK](https://learn.microsoft.com/azure/cognitive-services/speech-service/)
- [DeepL API Docs](https://www.deepl.com/docs-api)
- [Windows UWP APIs](https://learn.microsoft.com/windows/uwp/get-started/)

---

**문서 버전**: 1.0.0  
**최종 수정일**: 2025-01-26
