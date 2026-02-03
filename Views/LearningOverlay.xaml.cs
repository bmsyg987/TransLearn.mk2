using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using TransLearn.Services.Learning;

namespace TransLearn.Views
{
    /// <summary>
    /// Learning Overlay - 실시간 번역 오버레이
    /// </summary>
    public partial class LearningOverlay : Window
    {
        private readonly LearningService _learningService;
        public ObservableCollection<WordItem> TranslatedWords { get; set; }

        public LearningOverlay()
        {
            InitializeComponent();
            _learningService = new LearningService();
            TranslatedWords = new ObservableCollection<WordItem>();
            this.DataContext = this;
        }

        /// <summary>
        /// 번역된 텍스트 표시
        /// </summary>
        public void ShowTranslation(string translatedText, string originalText, string screenshotPath)
        {
            // 단어 분리
            var words = translatedText.Split(new[] { ' ', ',', '.', '!', '?', ';', ':' }, 
                StringSplitOptions.RemoveEmptyEntries);

            TranslatedWords.Clear();
            foreach (var word in words)
            {
                TranslatedWords.Add(new WordItem
                {
                    Word = word.Trim(),
                    OriginalText = originalText,
                    ScreenshotPath = screenshotPath
                });
            }

            // 윈도우 표시
            this.Show();
            this.Activate();
        }

        /// <summary>
        /// 단어 클릭 이벤트 - 북마크 저장
        /// </summary>
        private async void Word_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var wordItem = button?.Tag as WordItem;

            if (wordItem == null)
                return;

            try
            {
                // 단어 북마크 처리
                // TODO: LearningService를 통해 즉시 저장
                MessageBox.Show($"'{wordItem.Word}' bookmarked for learning!", 
                    "Bookmark Added", 
                    MessageBoxButton.OK, 
                    MessageBoxImage.Information);

                // 시각적 피드백
                button.Background = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(0, 120, 212));
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to bookmark word: {ex.Message}", 
                    "Error", 
                    MessageBoxButton.OK, 
                    MessageBoxImage.Error);
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            this.Hide();
        }
    }

    /// <summary>
    /// 단어 아이템 모델
    /// </summary>
    public class WordItem
    {
        public string Word { get; set; }
        public string OriginalText { get; set; }
        public string ScreenshotPath { get; set; }
    }
}
