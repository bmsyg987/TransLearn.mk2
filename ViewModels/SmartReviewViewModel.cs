using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using TransLearn.Data.DAO;
using TransLearn.Data.Models;

namespace TransLearn.ViewModels
{
    /// <summary>
    /// Smart Review ViewModel - 플래시카드 학습
    /// </summary>
    public class SmartReviewViewModel : INotifyPropertyChanged
    {
        private readonly Data.DAO.RawTranslationDataDAO _rawDataDAO;
        private List<FlashCard> _allCards;
        private int _currentIndex;
        private FlashCard _currentCard;
        private bool _isCardFlipped;

        public ObservableCollection<FlashCard> Cards { get; set; }

        public FlashCard CurrentCard
        {
            get => _currentCard;
            set { _currentCard = value; OnPropertyChanged(); }
        }

        public int CurrentCardIndex
        {
            get => _currentIndex + 1;
            set { _currentIndex = value - 1; OnPropertyChanged(); }
        }

        public int TotalCards => _allCards?.Count ?? 0;

        public bool HasPrevious => _currentIndex > 0;
        public bool HasNext => _currentIndex < TotalCards - 1;

        public bool IsCardFlipped
        {
            get => _isCardFlipped;
            set { _isCardFlipped = value; OnPropertyChanged(); }
        }

        public SmartReviewViewModel()
        {
            _rawDataDAO = new Data.DAO.RawTranslationDataDAO();
            Cards = new ObservableCollection<FlashCard>();
            _allCards = new List<FlashCard>();
            _currentIndex = 0;
        }

        /// <summary>
        /// 카드 데이터 로드
        /// </summary>
        public async Task LoadCardsAsync()
        {
            try
            {
                // 최근 30일 데이터 조회
                var endDate = DateTime.Today;
                var startDate = endDate.AddDays(-30);
                var rawData = await _rawDataDAO.GetByDateRangeAsync(startDate, endDate);

                // FlashCard로 변환
                _allCards = rawData
                    .Where(r => !string.IsNullOrEmpty(r.SourceText) && !string.IsNullOrEmpty(r.TranslatedText))
                    .Select(r => new FlashCard
                    {
                        Word = ExtractMainWord(r.SourceText),
                        TranslatedWord = ExtractMainWord(r.TranslatedText),
                        ContextSentence = r.SourceText,
                        PartOfSpeech = "NOUN", // TODO: NLP 분석 결과에서 가져오기
                        DifficultyLevel = EstimateDifficulty(r.SourceText),
                        ScreenshotPath = r.ScreenshotPath,
                        AudioPath = r.AudioFilePath,
                        RawDataId = r.Id
                    })
                    .ToList();

                // 첫 번째 카드 로드
                if (_allCards.Count > 0)
                {
                    _currentIndex = 0;
                    CurrentCard = _allCards[_currentIndex];
                }

                OnPropertyChanged(nameof(TotalCards));
                OnPropertyChanged(nameof(HasPrevious));
                OnPropertyChanged(nameof(HasNext));

                Console.WriteLine($"[SmartReview] {TotalCards}개 카드 로드 완료");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SmartReview] 카드 로드 실패: {ex.Message}");
            }
        }

        /// <summary>
        /// 카드 뒤집기
        /// </summary>
        public void FlipCard()
        {
            IsCardFlipped = !IsCardFlipped;
        }

        /// <summary>
        /// 이전 카드
        /// </summary>
        public void PreviousCard()
        {
            if (HasPrevious)
            {
                _currentIndex--;
                CurrentCard = _allCards[_currentIndex];
                IsCardFlipped = false;

                OnPropertyChanged(nameof(CurrentCardIndex));
                OnPropertyChanged(nameof(HasPrevious));
                OnPropertyChanged(nameof(HasNext));
            }
        }

        /// <summary>
        /// 다음 카드
        /// </summary>
        public void NextCard()
        {
            if (HasNext)
            {
                _currentIndex++;
                CurrentCard = _allCards[_currentIndex];
                IsCardFlipped = false;

                OnPropertyChanged(nameof(CurrentCardIndex));
                OnPropertyChanged(nameof(HasPrevious));
                OnPropertyChanged(nameof(HasNext));
            }
        }

        /// <summary>
        /// 카드 평가 (Hard/Good/Easy)
        /// </summary>
        public async Task RateCardAsync(string rating)
        {
            try
            {
                // TODO: LearningProgress 테이블에 기록
                Console.WriteLine($"[SmartReview] 카드 평가: {rating}");

                // 자동으로 다음 카드로
                await Task.Delay(300);
                NextCard();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SmartReview] 평가 저장 실패: {ex.Message}");
            }
        }

        /// <summary>
        /// 메인 단어 추출 (간단한 구현)
        /// </summary>
        private string ExtractMainWord(string text)
        {
            if (string.IsNullOrEmpty(text))
                return "";

            // 첫 번째 단어 추출 (공백 기준)
            var words = text.Split(new[] { ' ', ',', '.', '!', '?' }, 
                StringSplitOptions.RemoveEmptyEntries);
            
            return words.Length > 0 ? words[0] : text;
        }

        /// <summary>
        /// 난이도 추정 (간단한 휴리스틱)
        /// </summary>
        private string EstimateDifficulty(string text)
        {
            int length = text.Length;

            if (length < 20) return "A1";
            if (length < 40) return "A2";
            if (length < 60) return "B1";
            if (length < 80) return "B2";
            return "C1";
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    /// <summary>
    /// 플래시카드 모델
    /// </summary>
    public class FlashCard
    {
        public string Word { get; set; }
        public string TranslatedWord { get; set; }
        public string ContextSentence { get; set; }
        public string PartOfSpeech { get; set; }
        public string DifficultyLevel { get; set; }
        public string ScreenshotPath { get; set; }
        public string AudioPath { get; set; }
        public long RawDataId { get; set; }
    }
}
