using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using TransLearn.ViewModels;

namespace TransLearn.Views
{
    /// <summary>
    /// SmartReviewView - 플래시카드 학습 UI
    /// </summary>
    public partial class SmartReviewView : UserControl
    {
        private SmartReviewViewModel ViewModel => DataContext as SmartReviewViewModel;
        private bool _isCardFlipped = false;

        public SmartReviewView()
        {
            InitializeComponent();
        }

        #region Card Flip Animation

        /// <summary>
        /// 카드 클릭 - 플립 애니메이션
        /// </summary>
        private void Card_Click(object sender, MouseButtonEventArgs e)
        {
            try
            {
                if (_isCardFlipped)
                {
                    FlipToFront();
                }
                else
                {
                    FlipToBack();
                }

                _isCardFlipped = !_isCardFlipped;
                ViewModel?.FlipCard();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SmartReview] 카드 플립 실패: {ex.Message}");
            }
        }

        /// <summary>
        /// 앞면으로 플립
        /// </summary>
        private void FlipToFront()
        {
            var storyboard = (Storyboard)Resources["FlipToFront"];
            
            // 180도일 때 카드 뒷면 숨기기
            var animation = storyboard.Children[0] as DoubleAnimation;
            animation.Completed += (s, e) =>
            {
                CardBack.Visibility = Visibility.Collapsed;
                CardFront.Visibility = Visibility.Visible;
            };

            storyboard.Begin();
        }

        /// <summary>
        /// 뒷면으로 플립
        /// </summary>
        private void FlipToBack()
        {
            var storyboard = (Storyboard)Resources["FlipToBack"];
            
            // 90도 지나면 카드 앞면 숨기기
            var animation = storyboard.Children[0] as DoubleAnimation;
            EventHandler handler = null;
            handler = (s, e) =>
            {
                if (FlipTransform.Angle >= 90)
                {
                    CardFront.Visibility = Visibility.Collapsed;
                    CardBack.Visibility = Visibility.Visible;
                    animation.CurrentTimeInvalidated -= handler;
                }
            };
            animation.CurrentTimeInvalidated += handler;

            storyboard.Begin();
        }

        #endregion

        #region Navigation Buttons

        /// <summary>
        /// 이전 카드
        /// </summary>
        private void PreviousCard_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                ViewModel?.PreviousCard();
                ResetCardState();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SmartReview] 이전 카드 이동 실패: {ex.Message}");
            }
        }

        /// <summary>
        /// 다음 카드
        /// </summary>
        private void NextCard_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                ViewModel?.NextCard();
                ResetCardState();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SmartReview] 다음 카드 이동 실패: {ex.Message}");
            }
        }

        /// <summary>
        /// 카드 상태 리셋 (앞면으로)
        /// </summary>
        private void ResetCardState()
        {
            _isCardFlipped = false;
            FlipTransform.Angle = 0;
            CardFront.Visibility = Visibility.Visible;
            CardBack.Visibility = Visibility.Collapsed;
        }

        #endregion

        #region Rating Buttons

        /// <summary>
        /// Hard 버튼 - 어려웠음
        /// </summary>
        private async void MarkHard_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await ViewModel?.RateCardAsync("Hard");
                ResetCardState();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SmartReview] Hard 평가 실패: {ex.Message}");
            }
        }

        /// <summary>
        /// Good 버튼 - 적당했음
        /// </summary>
        private async void MarkGood_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await ViewModel?.RateCardAsync("Good");
                ResetCardState();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SmartReview] Good 평가 실패: {ex.Message}");
            }
        }

        /// <summary>
        /// Easy 버튼 - 쉬웠음
        /// </summary>
        private async void MarkEasy_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await ViewModel?.RateCardAsync("Easy");
                ResetCardState();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SmartReview] Easy 평가 실패: {ex.Message}");
            }
        }

        #endregion

        #region Keyboard Shortcuts

        /// <summary>
        /// 키보드 단축키 처리
        /// </summary>
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);

            try
            {
                switch (e.Key)
                {
                    case Key.Space:
                        // 스페이스바: 카드 플립
                        Card_Click(this, null);
                        break;

                    case Key.Left:
                        // 왼쪽 화살표: 이전 카드
                        if (ViewModel?.HasPrevious == true)
                            PreviousCard_Click(this, null);
                        break;

                    case Key.Right:
                        // 오른쪽 화살표: 다음 카드
                        if (ViewModel?.HasNext == true)
                            NextCard_Click(this, null);
                        break;

                    case Key.D1:
                        // 1: Hard
                        MarkHard_Click(this, null);
                        break;

                    case Key.D2:
                        // 2: Good
                        MarkGood_Click(this, null);
                        break;

                    case Key.D3:
                        // 3: Easy
                        MarkEasy_Click(this, null);
                        break;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SmartReview] 키보드 단축키 처리 실패: {ex.Message}");
            }
        }

        #endregion

        /// <summary>
        /// View 로드 시
        /// </summary>
        private async void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                // 포커스를 받아서 키보드 단축키 작동하도록
                this.Focusable = true;
                this.Focus();

                // 데이터 로드
                if (ViewModel != null)
                {
                    await ViewModel.LoadCardsAsync();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SmartReview] View 로드 실패: {ex.Message}");
            }
        }
    }
}
