using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TransLearn.Data.DAO;
using TransLearn.Data.Models;

namespace TransLearn.Services.Learning
{
    /// <summary>
    /// Anki Export Service - 학습 데이터를 Anki 형식으로 내보내기
    /// </summary>
    public class AnkiExportService
    {
        private readonly LearnVocabularyDAO _vocabularyDAO;
        private readonly LearnSentencesDAO _sentencesDAO;
        private readonly RawTranslationDataDAO _rawDataDAO;

        public AnkiExportService()
        {
            _vocabularyDAO = new LearnVocabularyDAO();
            _sentencesDAO = new LearnSentencesDAO();
            _rawDataDAO = new RawTranslationDataDAO();
        }

        /// <summary>
        /// CSV 형식으로 내보내기
        /// </summary>
        public async Task<string> ExportToCSVAsync(string outputPath = null)
        {
            try
            {
                if (string.IsNullOrEmpty(outputPath))
                {
                    string documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                    string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    outputPath = Path.Combine(documentsPath, $"TransLearn_Export_{timestamp}.csv");
                }

                // 학습 단어 조회
                var vocabularies = await GetAllVocabulariesWithContextAsync();

                // CSV 생성
                var csv = new StringBuilder();
                
                // CSV 헤더
                csv.AppendLine("Word,Meaning,Part of Speech,Context Sentence,Difficulty,Frequency,Screenshot Path,Audio Path");

                // 데이터 행
                foreach (var vocab in vocabularies)
                {
                    var row = new string[]
                    {
                        EscapeCSV(vocab.OriginalWord),
                        EscapeCSV(vocab.TranslatedWord),
                        EscapeCSV(vocab.PartOfSpeech),
                        EscapeCSV(vocab.ContextSentence),
                        EscapeCSV(vocab.DifficultyLevel),
                        vocab.Frequency.ToString(),
                        EscapeCSV(vocab.ScreenshotPath),
                        EscapeCSV(vocab.AudioPath)
                    };

                    csv.AppendLine(string.Join(",", row));
                }

                // 파일 저장
                await File.WriteAllTextAsync(outputPath, csv.ToString(), Encoding.UTF8);

                Console.WriteLine($"[Anki] CSV 내보내기 완료: {outputPath}");
                return outputPath;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Anki] CSV 내보내기 실패: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// Anki 가져오기용 텍스트 형식 (탭 구분)
        /// </summary>
        public async Task<string> ExportToAnkiTextAsync(string outputPath = null)
        {
            try
            {
                if (string.IsNullOrEmpty(outputPath))
                {
                    string documentsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                    string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    outputPath = Path.Combine(documentsPath, $"TransLearn_Anki_{timestamp}.txt");
                }

                var vocabularies = await GetAllVocabulariesWithContextAsync();

                var ankiText = new StringBuilder();

                foreach (var vocab in vocabularies)
                {
                    // Anki 형식: Front \t Back \t Tags
                    // Front: 단어 + 문맥 문장
                    // Back: 의미 + 품사 + 난이도
                    
                    string front = $"{vocab.OriginalWord}<br><br><i>{vocab.ContextSentence}</i>";
                    string back = $"<b>{vocab.TranslatedWord}</b><br>({vocab.PartOfSpeech})<br>Level: {vocab.DifficultyLevel}";
                    string tags = $"TransLearn {vocab.DifficultyLevel} Frequency{vocab.Frequency}";

                    ankiText.AppendLine($"{front}\t{back}\t{tags}");
                }

                await File.WriteAllTextAsync(outputPath, ankiText.ToString(), Encoding.UTF8);

                Console.WriteLine($"[Anki] Anki 텍스트 내보내기 완료: {outputPath}");
                Console.WriteLine($"[Anki] Anki에서 가져오기: File → Import → {Path.GetFileName(outputPath)}");
                
                return outputPath;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Anki] Anki 텍스트 내보내기 실패: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// APKG 형식으로 내보내기 (고급 기능 - 외부 라이브러리 필요)
        /// </summary>
        public async Task<string> ExportToAPKGAsync(string outputPath = null)
        {
            // TODO: genanki 또는 AnkiSharp 라이브러리 사용하여 구현
            // 현재는 CSV 내보내기 후 사용자가 Anki에서 수동 변환하도록 안내
            
            throw new NotImplementedException(
                "APKG export requires additional library. " +
                "Please use ExportToAnkiTextAsync() and import in Anki manually."
            );
        }

        /// <summary>
        /// 모든 학습 단어와 컨텍스트 정보 조회
        /// </summary>
        private async Task<List<VocabularyExportData>> GetAllVocabulariesWithContextAsync()
        {
            var result = new List<VocabularyExportData>();

            // TODO: 실제 DAO에서 JOIN 쿼리로 조회
            // 현재는 간단한 placeholder

            return result;
        }

        /// <summary>
        /// CSV 값 이스케이프
        /// </summary>
        private string EscapeCSV(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "";

            // 쌍따옴표와 쉼표 처리
            if (value.Contains("\"") || value.Contains(",") || value.Contains("\n"))
            {
                value = "\"" + value.Replace("\"", "\"\"") + "\"";
            }

            return value;
        }
    }

    /// <summary>
    /// 내보내기용 데이터 모델
    /// </summary>
    public class VocabularyExportData
    {
        public string OriginalWord { get; set; }
        public string TranslatedWord { get; set; }
        public string PartOfSpeech { get; set; }
        public string ContextSentence { get; set; }
        public string DifficultyLevel { get; set; }
        public int Frequency { get; set; }
        public string ScreenshotPath { get; set; }
        public string AudioPath { get; set; }
    }
}
