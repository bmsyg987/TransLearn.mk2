using System;

namespace TransLearn.Data.Models
{
    /// <summary>
    /// RawTranslationData 엔티티 모델 (UPDATED v1.1)
    /// NEW: ScreenshotPath, AudioFilePath 추가 (Context-Anchored Learning)
    /// </summary>
    public class RawTranslationData
    {
        public long Id { get; set; }
        public DateTime Timestamp { get; set; }
        public string SourceText { get; set; }
        public string TranslatedText { get; set; }
        public string SourceLanguage { get; set; }
        public string TargetLanguage { get; set; }
        public MediaType MediaType { get; set; }
        public string ApplicationName { get; set; }
        public string WindowTitle { get; set; }
        public double? ConfidenceScore { get; set; }
        public bool ProcessedForLearning { get; set; }
        public bool IsFiltered { get; set; }
        public DateTime CreatedDate { get; set; }
        
        // NEW: Context Media Files
        public string ScreenshotPath { get; set; }  // 캡처 순간의 스크린샷 파일 경로
        public string AudioFilePath { get; set; }   // 오디오 소스의 파일 경로

        public RawTranslationData()
        {
            Timestamp = DateTime.Now;
            CreatedDate = DateTime.Today;
            ProcessedForLearning = false;
            IsFiltered = false;
        }
    }

    /// <summary>
    /// 미디어 타입 열거형
    /// </summary>
    public enum MediaType
    {
        OCR,
        AUDIO
    }
}
