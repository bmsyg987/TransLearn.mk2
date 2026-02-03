using System;
using System.Windows;
using TransLearn.Services;
using TransLearn.Data;
using TransLearn.Views;

namespace TransLearn
{
    /// <summary>
    /// TransLearn Application - 실시간 번역 및 학습 시스템
    /// </summary>
    public partial class App : Application
    {
        private CaptureCoordinator _captureCoordinator;
        private LearningOverlay _learningOverlay;

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            try
            {
                // 1. 데이터베이스 초기화
                InitializeDatabase();

                // 2. Learning Overlay 생성 (Topmost Window)
                _learningOverlay = new LearningOverlay();

                // 3. CaptureCoordinator 초기화
                _captureCoordinator = new CaptureCoordinator();
                
                // 4. 번역 완료 이벤트 연결 (Overlay 표시)
                _captureCoordinator.TranslationCompleted += OnTranslationCompleted;
                _captureCoordinator.ProcessingError += OnProcessingError;

                // 5. 캡처 시스템 시작
                await _captureCoordinator.StartAsync();

                Console.WriteLine("[App] TransLearn 시스템 시작 완료");
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"TransLearn 초기화 실패:\n{ex.Message}", 
                    "오류", 
                    MessageBoxButton.OK, 
                    MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 데이터베이스 초기화
        /// </summary>
        private void InitializeDatabase()
        {
            try
            {
                var dbManager = DatabaseManager.Instance;
                Console.WriteLine("[App] 데이터베이스 초기화 완료");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[App] 데이터베이스 초기화 실패: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// 번역 완료 이벤트 핸들러 - Learning Overlay 표시
        /// </summary>
        private void OnTranslationCompleted(object sender, TranslationCompletedEventArgs e)
        {
            // UI 스레드에서 실행
            Dispatcher.Invoke(() =>
            {
                try
                {
                    // Learning Overlay에 번역 결과 표시
                    _learningOverlay.ShowTranslation(
                        e.TranslatedText, 
                        e.OriginalText, 
                        e.ScreenshotPath
                    );

                    Console.WriteLine($"[App] 번역 완료: {e.OriginalText} → {e.TranslatedText}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[App] Overlay 표시 실패: {ex.Message}");
                }
            });
        }

        /// <summary>
        /// 처리 오류 이벤트 핸들러
        /// </summary>
        private void OnProcessingError(object sender, ProcessingErrorEventArgs e)
        {
            Console.WriteLine($"[App] 처리 오류 [{e.Stage}]: {e.ErrorMessage}");
            
            // 심각한 오류만 사용자에게 표시
            if (e.Stage == "OCR Capture" || e.Stage == "Audio Capture")
            {
                Dispatcher.Invoke(() =>
                {
                    // 조용히 로그만 기록 (사용자 방해 최소화)
                    // MessageBox는 너무 방해가 되므로 생략
                });
            }
        }

        protected override async void OnExit(ExitEventArgs e)
        {
            try
            {
                // CaptureCoordinator 정리
                if (_captureCoordinator != null)
                {
                    await _captureCoordinator.StopAsync();
                    _captureCoordinator.Dispose();
                }

                // Learning Overlay 닫기
                _learningOverlay?.Close();

                Console.WriteLine("[App] TransLearn 종료");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[App] 종료 중 오류: {ex.Message}");
            }

            base.OnExit(e);
        }
    }
}
