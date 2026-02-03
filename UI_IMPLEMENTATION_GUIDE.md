# TransLearn UI 구현 완성 가이드

## 🎉 새로 구현된 파일 (7개)

### **1. App.xaml.cs** - 애플리케이션 초기화 ✅
**위치**: `TransLearn/App.xaml.cs`

**핵심 기능**:
- ✅ CaptureCoordinator 자동 시작
- ✅ LearningOverlay 초기화 (Topmost)
- ✅ 번역 완료 이벤트 처리 (Overlay 표시)
- ✅ 데이터베이스 초기화
- ✅ 종료 시 리소스 정리

**주요 메서드**:
```csharp
protected override async void OnStartup(StartupEventArgs e)
{
    // 1. DB 초기화
    // 2. Learning Overlay 생성
    // 3. CaptureCoordinator 시작
    // 4. 이벤트 연결
}
```

---

### **2. MainWindow.xaml** - 메인 UI (네비게이션) ✅
**위치**: `TransLearn/MainWindow.xaml`

**핵심 기능**:
- ✅ 좌측 사이드바 네비게이션
- ✅ Timeline, Smart Review, History, Settings 메뉴
- ✅ 캡처 시작/중지 버튼
- ✅ 상태 표시 (Active/Paused)
- ✅ Dark Mode 디자인

**UI 구조**:
```
┌─────────────────────────────────────┐
│ Sidebar        │ Main Content       │
│                │                    │
│ 📅 Timeline    │ [Dynamic View]     │
│ 🎴 Review      │                    │
│ 📜 History     │                    │
│ ⚙️ Settings    │                    │
│                │                    │
│ [Status]       │                    │
│ ⏸️ Pause       │                    │
└─────────────────────────────────────┘
```

---

### **3. MainWindow.xaml.cs** - 네비게이션 로직 ✅
**위치**: `TransLearn/MainWindow.xaml.cs`

**핵심 기능**:
- ✅ View 전환 (Timeline ↔ SmartReview ↔ History ↔ Settings)
- ✅ 캡처 시작/중지 토글
- ✅ Anki Export 실행
- ✅ 네비게이션 버튼 활성화 상태 관리

**주요 메서드**:
```csharp
private async void NavigateToTimeline(object sender, RoutedEventArgs e)
private async void NavigateToSmartReview(object sender, RoutedEventArgs e)
private async void ToggleCaptureBtn_Click(object sender, RoutedEventArgs e)
```

---

### **4. SmartReviewViewModel.cs** - 플래시카드 ViewModel ✅
**위치**: `TransLearn/ViewModels/SmartReviewViewModel.cs`

**핵심 기능**:
- ✅ 카드 데이터 로드 (최근 30일)
- ✅ 현재 카드 관리
- ✅ 이전/다음 카드 이동
- ✅ 카드 평가 (Hard/Good/Easy)
- ✅ 난이도 자동 추정

**주요 속성**:
```csharp
public FlashCard CurrentCard { get; set; }
public int CurrentCardIndex { get; set; }
public int TotalCards { get; }
public bool HasPrevious { get; }
public bool HasNext { get; }
```

---

### **5. SmartReviewView.xaml.cs** - 플래시카드 UI 로직 ✅
**위치**: `TransLearn/Views/SmartReviewView.xaml.cs`

**핵심 기능**:
- ✅ 카드 플립 애니메이션 (3D 회전)
- ✅ 앞면/뒷면 전환
- ✅ 이전/다음 카드 버튼
- ✅ Hard/Good/Easy 평가 버튼
- ✅ 키보드 단축키 지원

**키보드 단축키**:
```
Space   → 카드 플립
←       → 이전 카드
→       → 다음 카드
1       → Hard
2       → Good
3       → Easy
```

**주요 메서드**:
```csharp
private void Card_Click(object sender, MouseButtonEventArgs e)
private void FlipToFront()
private void FlipToBack()
private async void MarkGood_Click(object sender, RoutedEventArgs e)
```

---

### **6. TimelineView.xaml.cs** - Timeline 코드비하인드 ✅
**위치**: `TransLearn/Views/TimelineView.xaml.cs`

**핵심 기능**:
- ✅ View 로드 시 데이터 자동 로드
- ✅ 새로고침 기능
- ✅ 에러 처리

---

### **7. AssemblyInfo.cs** - WPF 테마 설정 ✅
**위치**: `TransLearn/Properties/AssemblyInfo.cs`

---

## 📁 파일 배치 위치

```
TransLearn/
├── App.xaml                          [기존]
├── App.xaml.cs                       ✅ [새로 생성]
│
├── MainWindow.xaml                   ✅ [새로 생성]
├── MainWindow.xaml.cs                ✅ [새로 생성]
│
├── Properties/
│   └── AssemblyInfo.cs               ✅ [새로 생성]
│
├── ViewModels/
│   ├── TimelineViewModel.cs          [기존]
│   └── SmartReviewViewModel.cs       ✅ [새로 생성]
│
└── Views/
    ├── LearningOverlay.xaml          [기존]
    ├── LearningOverlay.xaml.cs       [기존]
    ├── TimelineView.xaml             [기존]
    ├── TimelineView.xaml.cs          ✅ [새로 생성]
    ├── SmartReviewView.xaml          [기존]
    └── SmartReviewView.xaml.cs       ✅ [새로 생성]
```

---

## 🎯 주요 기능 구현 현황

### **✅ 완성된 기능**

1. **애플리케이션 초기화**
   - CaptureCoordinator 자동 시작
   - Learning Overlay 생성
   - DB 초기화

2. **메인 네비게이션**
   - Timeline View
   - Smart Review View
   - History View (Placeholder)
   - Settings View (Placeholder)

3. **플래시카드 학습**
   - 카드 데이터 로드
   - 3D 플립 애니메이션
   - 이전/다음 카드 이동
   - Hard/Good/Easy 평가
   - 키보드 단축키

4. **캡처 제어**
   - 캡처 시작/중지 버튼
   - 상태 표시 (Active/Paused)

5. **Anki Export**
   - 내보내기 버튼
   - CSV/텍스트 파일 생성

---

## 🚀 실행 흐름

### **앱 시작 시**
```
1. App.OnStartup()
   ↓
2. DatabaseManager 초기화
   ↓
3. LearningOverlay 생성 (숨김 상태)
   ↓
4. CaptureCoordinator.StartAsync()
   ↓
5. MainWindow 표시 (Timeline View)
```

### **번역 발생 시**
```
1. OCR/Audio 캡처
   ↓
2. TranslationManager 번역
   ↓
3. TranslationCompleted 이벤트
   ↓
4. App.OnTranslationCompleted()
   ↓
5. LearningOverlay.ShowTranslation() (Topmost)
   ↓
6. DB 저장 (Slow Track)
```

### **Smart Review 시작 시**
```
1. MainWindow.NavigateToSmartReview()
   ↓
2. SmartReviewViewModel.LoadCardsAsync()
   ↓
3. RawTranslationDataDAO 조회 (최근 30일)
   ↓
4. FlashCard 리스트 생성
   ↓
5. 첫 번째 카드 표시
```

---

## ⚙️ .csproj 파일 설정

App.xaml과 MainWindow.xaml을 빌드에 포함:

```xml
<ItemGroup>
  <ApplicationDefinition Include="App.xaml">
    <Generator>MSBuild:Compile</Generator>
    <SubType>Designer</SubType>
  </ApplicationDefinition>
  
  <Page Include="MainWindow.xaml">
    <Generator>MSBuild:Compile</Generator>
    <SubType>Designer</SubType>
  </Page>
  
  <Page Include="Views\TimelineView.xaml">
    <Generator>MSBuild:Compile</Generator>
    <SubType>Designer</SubType>
  </Page>
  
  <Page Include="Views\SmartReviewView.xaml">
    <Generator>MSBuild:Compile</Generator>
    <SubType>Designer</SubType>
  </Page>
  
  <Page Include="Views\LearningOverlay.xaml">
    <Generator>MSBuild:Compile</Generator>
    <SubType>Designer</SubType>
  </Page>
</ItemGroup>
```

---

## 🎨 UI 스타일 가이드

### **Dark Mode Palette**
- Background: `#0D0D0D`
- Sidebar: `#1A1A1A`
- Accent: `#1DB954` (Spotify Green)
- Text Primary: `#FFFFFF`
- Text Secondary: `#B3B3B3`

### **Button States**
- Normal: `Transparent`
- Hover: `#2A2A2A`
- Active: `#282828` + Accent Color

---

## 🐛 알려진 제한사항

### **History View & Settings View**
현재 Placeholder로 구현되어 있습니다. 추가 구현 필요:
- `HistoryView.xaml` + `HistoryView.xaml.cs`
- `SettingsView.xaml` + `SettingsView.xaml.cs`
- `HistoryViewModel.cs`
- `SettingsViewModel.cs`

### **LearningProgress 저장**
`SmartReviewViewModel.RateCardAsync()`에서 TODO로 표시:
```csharp
// TODO: LearningProgress 테이블에 기록
```

### **NLP 분석 통합**
현재 품사와 난이도가 휴리스틱으로 추정됩니다:
```csharp
PartOfSpeech = "NOUN", // TODO: analyzer.py 결과 사용
DifficultyLevel = EstimateDifficulty(text)
```

---

## ✅ 테스트 체크리스트

- [ ] 앱 시작 확인 (`dotnet run`)
- [ ] Timeline View 데이터 로드
- [ ] Smart Review로 네비게이션
- [ ] 플래시카드 플립 애니메이션
- [ ] 이전/다음 카드 이동
- [ ] Hard/Good/Easy 평가
- [ ] 키보드 단축키 (Space, ←, →, 1, 2, 3)
- [ ] 캡처 시작/중지 버튼
- [ ] Anki Export 실행

---

## 🚧 다음 단계

1. **HistoryView 구현**
   - 번역 기록 테이블 표시
   - 검색 및 필터링

2. **SettingsView 구현**
   - API 키 설정
   - 캡처 간격 조정
   - 언어 설정

3. **LearningProgress 저장**
   - Hard/Good/Easy 평가 DB 저장
   - 숙련도 계산

4. **Python NLP 통합**
   - analyzer.py 결과 사용
   - 실제 품사 및 난이도

---

**문서 버전**: 1.0  
**최종 업데이트**: 2025-02-03  
**구현 파일 수**: 7개 (새로 생성)
