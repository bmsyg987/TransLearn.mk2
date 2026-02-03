using System;
using System.Windows;
using System.Windows.Controls;
using TransLearn.ViewModels;

namespace TransLearn.Views
{
    /// <summary>
    /// TimelineView - Netflix 스타일 학습 타임라인
    /// </summary>
    public partial class TimelineView : UserControl
    {
        private TimelineViewModel ViewModel => DataContext as TimelineViewModel;

        public TimelineView()
        {
            InitializeComponent();
            Loaded += TimelineView_Loaded;
        }

        /// <summary>
        /// View 로드 시 데이터 로드
        /// </summary>
        private async void TimelineView_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                if (ViewModel != null && ViewModel.TimelineGroups.Count == 0)
                {
                    await ViewModel.LoadTimelineAsync();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[TimelineView] 로드 실패: {ex.Message}");
                MessageBox.Show(
                    $"Timeline 로드 실패:\n{ex.Message}",
                    "오류",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 새로고침 버튼 (선택적)
        /// </summary>
        private async void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (ViewModel != null)
                {
                    await ViewModel.LoadTimelineAsync();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[TimelineView] 새로고침 실패: {ex.Message}");
            }
        }
    }
}
