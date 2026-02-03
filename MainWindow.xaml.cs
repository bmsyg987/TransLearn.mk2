using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TransLearn.ViewModels;
using TransLearn.Views;
using TransLearn.Services.Learning;

namespace TransLearn
{
    /// <summary>
    /// MainWindow - 메인 UI 및 네비게이션
    /// </summary>
    public partial class MainWindow : Window
    {
        // ViewModels
        private readonly TimelineViewModel _timelineViewModel;
        private SmartReviewViewModel _smartReviewViewModel;

        // Views (캐시)
        private TimelineView _timelineView;
        private SmartReviewView _smartReviewView;
        private UserControl _historyView;
        private UserControl _settingsView;

        // 캡처 상태
        private bool _isCaptureActive = true;

        public MainWindow()
        {
            InitializeComponent();

            // ViewModels 초기화
            _timelineViewModel = new TimelineViewModel();

            // Views 초기화
            _timelineView = TimelineViewControl;
            _timelineView.DataContext = _timelineViewModel;

            // 초기 데이터 로드
            Loaded += async (s, e) => 
            {
                await _timelineViewModel.LoadTimelineAsync();
            };
        }

        #region Navigation Methods

        /// <summary>
        /// Timeline View로 이동
        /// </summary>
        private async void NavigateToTimeline(object sender, RoutedEventArgs e)
        {
            try
            {
                SetActiveButton(BtnTimeline);
                
                if (_timelineView == null)
                {
                    _timelineView = new TimelineView();
                    _timelineView.DataContext = _timelineViewModel;
                }

                MainContentArea.Content = _timelineView;
                await _timelineViewModel.LoadTimelineAsync();
            }
            catch (Exception ex)
            {
                ShowError("Timeline 로드 실패", ex.Message);
            }
        }

        /// <summary>
        /// Smart Review View로 이동
        /// </summary>
        private async void NavigateToSmartReview(object sender, RoutedEventArgs e)
        {
            try
            {
                SetActiveButton(BtnSmartReview);
                
                if (_smartReviewView == null)
                {
                    _smartReviewView = new SmartReviewView();
                    _smartReviewViewModel = new SmartReviewViewModel();
                    _smartReviewView.DataContext = _smartReviewViewModel;
                }

                MainContentArea.Content = _smartReviewView;
                await _smartReviewViewModel.LoadCardsAsync();
            }
            catch (Exception ex)
            {
                ShowError("Smart Review 로드 실패", ex.Message);
            }
        }

        /// <summary>
        /// History View로 이동
        /// </summary>
        private void NavigateToHistory(object sender, RoutedEventArgs e)
        {
            try
            {
                SetActiveButton(BtnHistory);
                
                if (_historyView == null)
                {
                    // TODO: HistoryView 생성
                    var placeholder = CreatePlaceholderView("📜 History", "번역 기록이 여기에 표시됩니다.");
                    _historyView = placeholder;
                }

                MainContentArea.Content = _historyView;
            }
            catch (Exception ex)
            {
                ShowError("History 로드 실패", ex.Message);
            }
        }

        /// <summary>
        /// Settings View로 이동
        /// </summary>
        private void NavigateToSettings(object sender, RoutedEventArgs e)
        {
            try
            {
                SetActiveButton(BtnSettings);
                
                if (_settingsView == null)
                {
                    // TODO: SettingsView 생성
                    var placeholder = CreatePlaceholderView("⚙️ Settings", "설정 화면이 곧 추가됩니다.");
                    _settingsView = placeholder;
                }

                MainContentArea.Content = _settingsView;
            }
            catch (Exception ex)
            {
                ShowError("Settings 로드 실패", ex.Message);
            }
        }

        /// <summary>
        /// Anki Export
        /// </summary>
        private async void ExportToAnki(object sender, RoutedEventArgs e)
        {
            try
            {
                var result = MessageBox.Show(
                    "학습한 단어를 Anki로 내보내시겠습니까?",
                    "Anki Export",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    var exportService = new AnkiExportService();
                    string outputPath = await exportService.ExportToAnkiTextAsync();

                    MessageBox.Show(
                        $"내보내기 완료!\n\n파일 위치:\n{outputPath}\n\nAnki에서 File → Import로 가져올 수 있습니다.",
                        "성공",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                ShowError("Anki Export 실패", ex.Message);
            }
        }

        #endregion

        #region Capture Control

        /// <summary>
        /// 캡처 시작/중지 토글
        /// </summary>
        private async void ToggleCaptureBtn_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                _isCaptureActive = !_isCaptureActive;

                if (_isCaptureActive)
                {
                    // 캡처 재시작
                    // TODO: CaptureCoordinator.StartAsync() 호출
                    StatusIndicator.Fill = new SolidColorBrush(Color.FromRgb(29, 185, 84)); // Green
                    StatusText.Text = "Active";
                    ToggleCaptureBtn.Content = "⏸️ Pause Capture";
                }
                else
                {
                    // 캡처 일시중지
                    // TODO: CaptureCoordinator.StopAsync() 호출
                    StatusIndicator.Fill = new SolidColorBrush(Color.FromRgb(255, 87, 34)); // Orange
                    StatusText.Text = "Paused";
                    ToggleCaptureBtn.Content = "▶️ Resume Capture";
                }
            }
            catch (Exception ex)
            {
                ShowError("캡처 제어 실패", ex.Message);
            }
        }

        #endregion

        #region UI Helpers

        /// <summary>
        /// 네비게이션 버튼 활성화 상태 설정
        /// </summary>
        private void SetActiveButton(Button activeButton)
        {
            // 모든 버튼 비활성화
            BtnTimeline.Tag = null;
            BtnSmartReview.Tag = null;
            BtnHistory.Tag = null;
            BtnSettings.Tag = null;

            // 선택된 버튼 활성화
            activeButton.Tag = "Active";
        }

        /// <summary>
        /// Placeholder View 생성
        /// </summary>
        private UserControl CreatePlaceholderView(string title, string message)
        {
            var grid = new Grid
            {
                Background = new SolidColorBrush(Color.FromRgb(18, 18, 18))
            };

            var stack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            stack.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 48,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 20)
            });

            stack.Children.Add(new TextBlock
            {
                Text = message,
                FontSize = 18,
                Foreground = new SolidColorBrush(Color.FromRgb(179, 179, 179)),
                HorizontalAlignment = HorizontalAlignment.Center
            });

            grid.Children.Add(stack);

            return new UserControl { Content = grid };
        }

        /// <summary>
        /// 에러 메시지 표시
        /// </summary>
        private void ShowError(string title, string message)
        {
            MessageBox.Show(
                message,
                title,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }

        #endregion
    }
}
