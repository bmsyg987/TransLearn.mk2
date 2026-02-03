using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.CognitiveServices.Speech;
using Microsoft.CognitiveServices.Speech.Audio;
using Microsoft.CognitiveServices.Speech.PronunciationAssessment;

namespace TransLearn.Services.Learning
{
    /// <summary>
    /// Pronunciation Service - Azure Speech SDK 기반 발음 평가
    /// </summary>
    public class PronunciationService
    {
        private readonly Data.DAO.UserSettingsDAO _settingsDAO;
        private SpeechRecognizer _recognizer;
        private PronunciationAssessmentConfig _pronunciationConfig;

        public PronunciationService()
        {
            _settingsDAO = new Data.DAO.UserSettingsDAO();
        }

        /// <summary>
        /// Azure Speech 초기화
        /// </summary>
        private async Task InitializeAsync()
        {
            try
            {
                string apiKey = await _settingsDAO.GetValueAsync("AzureSTTKey");
                string region = await _settingsDAO.GetValueAsync("AzureSTTRegion") ?? "eastus";

                if (string.IsNullOrEmpty(apiKey))
                {
                    throw new Exception("Azure STT API key not configured");
                }

                var speechConfig = SpeechConfig.FromSubscription(apiKey, region);
                speechConfig.SpeechRecognitionLanguage = "en-US";

                // 발음 평가 설정
                _pronunciationConfig = new PronunciationAssessmentConfig(
                    "",  // referenceText는 나중에 설정
                    GradingSystem.HundredMark,
                    Granularity.Phoneme,
                    enableMiscue: true
                );

                var audioConfig = AudioConfig.FromDefaultMicrophoneInput();
                _recognizer = new SpeechRecognizer(speechConfig, audioConfig);

                Console.WriteLine("[Pronunciation] 초기화 완료");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Pronunciation] 초기화 실패: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// 발음 평가 수행
        /// </summary>
        public async Task<PronunciationResult> AssessPronunciationAsync(
            string referenceText,
            string audioFilePath = null)
        {
            try
            {
                await InitializeAsync();

                // 참조 텍스트 설정
                _pronunciationConfig.ReferenceText = referenceText;
                _pronunciationConfig.ApplyTo(_recognizer);

                Console.WriteLine($"[Pronunciation] 평가 시작: '{referenceText}'");

                // 음성 인식 및 발음 평가
                var result = await _recognizer.RecognizeOnceAsync();

                if (result.Reason == ResultReason.RecognizedSpeech)
                {
                    var pronunciationResult = PronunciationAssessmentResult.FromResult(result);

                    return new PronunciationResult
                    {
                        Success = true,
                        RecognizedText = result.Text,
                        AccuracyScore = pronunciationResult.AccuracyScore,
                        FluencyScore = pronunciationResult.FluencyScore,
                        CompletenessScore = pronunciationResult.CompletenessScore,
                        PronunciationScore = pronunciationResult.PronunciationScore
                    };
                }
                else
                {
                    return new PronunciationResult
                    {
                        Success = false,
                        ErrorMessage = $"Recognition failed: {result.Reason}"
                    };
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Pronunciation] 평가 실패: {ex.Message}");
                return new PronunciationResult
                {
                    Success = false,
                    ErrorMessage = ex.Message
                };
            }
        }

        /// <summary>
        /// 참조 오디오 재생
        /// </summary>
        public async Task PlayReferenceAudioAsync(string audioFilePath)
        {
            try
            {
                if (!File.Exists(audioFilePath))
                {
                    Console.WriteLine($"[Pronunciation] 오디오 파일 없음: {audioFilePath}");
                    return;
                }

                // NAudio 또는 System.Media.SoundPlayer 사용
                var player = new System.Media.SoundPlayer(audioFilePath);
                player.Play();
                
                Console.WriteLine($"[Pronunciation] 참조 오디오 재생: {audioFilePath}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Pronunciation] 재생 실패: {ex.Message}");
            }
        }

        public void Dispose()
        {
            _recognizer?.Dispose();
        }
    }

    /// <summary>
    /// 발음 평가 결과
    /// </summary>
    public class PronunciationResult
    {
        public bool Success { get; set; }
        public string RecognizedText { get; set; }
        
        /// <summary>
        /// 정확도 점수 (0-100)
        /// </summary>
        public double AccuracyScore { get; set; }
        
        /// <summary>
        /// 유창성 점수 (0-100)
        /// </summary>
        public double FluencyScore { get; set; }
        
        /// <summary>
        /// 완전성 점수 (0-100)
        /// </summary>
        public double CompletenessScore { get; set; }
        
        /// <summary>
        /// 종합 발음 점수 (0-100)
        /// </summary>
        public double PronunciationScore { get; set; }
        
        public string ErrorMessage { get; set; }

        /// <summary>
        /// 등급 (A-F)
        /// </summary>
        public string Grade
        {
            get
            {
                if (PronunciationScore >= 90) return "A";
                if (PronunciationScore >= 80) return "B";
                if (PronunciationScore >= 70) return "C";
                if (PronunciationScore >= 60) return "D";
                return "F";
            }
        }

        /// <summary>
        /// 피드백 메시지
        /// </summary>
        public string Feedback
        {
            get
            {
                if (PronunciationScore >= 90)
                    return "Excellent! Your pronunciation is near-native.";
                if (PronunciationScore >= 80)
                    return "Great job! Keep practicing to improve further.";
                if (PronunciationScore >= 70)
                    return "Good effort! Focus on accuracy and fluency.";
                if (PronunciationScore >= 60)
                    return "Keep practicing! Pay attention to individual sounds.";
                return "Needs improvement. Try listening to native speakers more.";
            }
        }
    }
}
