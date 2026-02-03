using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using TransLearn.Data.DAO;
using TransLearn.Data;

namespace TransLearn.Services.Learning
{
    /// <summary>
    /// Learning Service - Python NLP 분석 및 학습 데이터 관리
    /// </summary>
    public class LearningService
    {
        private readonly LearnVocabularyDAO _vocabularyDAO;
        private readonly LearnSentencesDAO _sentencesDAO;
        private readonly UserSettingsDAO _settingsDAO;
        private string _pythonExecutablePath;
        private string _analyzerScriptPath;

        public LearningService()
        {
            _vocabularyDAO = new LearnVocabularyDAO();
            _sentencesDAO = new LearnSentencesDAO();
            _settingsDAO = new UserSettingsDAO();

            InitializePythonPaths();
        }

        /// <summary>
        /// Python 실행 경로 초기화
        /// </summary>
        private void InitializePythonPaths()
        {
            // 현재 프로그램(.exe)이 실행되는 위치 (보통 ...\bin\Debug\net6.0-windows)
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;

            // ---------------------------------------------------------
            // 1. Python 실행 파일 찾기 (venv 우선)
            // ---------------------------------------------------------

            // 전략 A: 사용자 지정 절대 경로 (가장 확실함)
            string absolutePath = @"C:\TransLearn\venv\Scripts\python.exe";

            // 전략 B: 개발 환경 (프로젝트 루트의 venv 찾기 - 실행 위치에서 위로 3칸 이동)
            // 설명: bin -> Debug -> net6.0 -> (위로 3칸) -> C:\TransLearn
            string devVenvPath = Path.GetFullPath(Path.Combine(baseDir, @"..\..\..\..\venv\Scripts\python.exe"));

            // 전략 C: 배포 환경 (exe 파일 옆에 venv 폴더가 있는 경우)
            string deployVenvPath = Path.Combine(baseDir, "venv", "Scripts", "python.exe");

            if (File.Exists(absolutePath))
            {
                _pythonExecutablePath = absolutePath;
            }
            else if (File.Exists(devVenvPath))
            {
                _pythonExecutablePath = devVenvPath;
            }
            else if (File.Exists(deployVenvPath))
            {
                _pythonExecutablePath = deployVenvPath;
            }
            else
            {
                // 최후의 수단: 시스템에 설치된 python 명령어 시도
                _pythonExecutablePath = "python";
            }

            // ---------------------------------------------------------
            // 2. analyzer.py 스크립트 찾기
            // ---------------------------------------------------------

            // 전략 A: 개발 환경 (프로젝트 루트의 Python 폴더)
            // 실행 위치에서 위로 3칸(..\..\..\) 올라가서 Python 폴더 찾기
            string devScriptPath = Path.GetFullPath(Path.Combine(baseDir, @"..\..\..\Python\analyzer.py"));

            // 전략 B: 배포 환경 (exe 옆의 Python 폴더)
            string deployScriptPath = Path.Combine(baseDir, "Python", "analyzer.py");

            if (File.Exists(devScriptPath))
            {
                _analyzerScriptPath = devScriptPath;
            }
            else
            {
                // 없으면 배포 경로로 설정 (경고 메시지용)
                _analyzerScriptPath = deployScriptPath;
            }

            // ---------------------------------------------------------
            // 3. 결과 확인 로그
            // ---------------------------------------------------------
            if (!File.Exists(_pythonExecutablePath) && _pythonExecutablePath != "python")
            {
                Console.WriteLine($"[CRITICAL ERROR] Python을 찾을 수 없습니다! 설정된 경로: {_pythonExecutablePath}");
            }

            if (!File.Exists(_analyzerScriptPath))
            {
                Console.WriteLine($"[CRITICAL ERROR] analyzer.py를 찾을 수 없습니다! 예상 경로: {_analyzerScriptPath}");
            }

            Console.WriteLine($"[Setup] Python Path: {_pythonExecutablePath}");
            Console.WriteLine($"[Setup] Script Path: {_analyzerScriptPath}");
        }

        /// <summary>
        /// Python 실행 파일 찾기
        /// </summary>
        private string FindPythonExecutable()
        {
            // 1. 환경변수에서 python3 확인
            string[] possibleNames = { "python3", "python", "py" };
            
            foreach (var name in possibleNames)
            {
                try
                {
                    var process = new Process
                    {
                        StartInfo = new ProcessStartInfo
                        {
                            FileName = name,
                            Arguments = "--version",
                            UseShellExecute = false,
                            RedirectStandardOutput = true,
                            CreateNoWindow = true
                        }
                    };
                    process.Start();
                    process.WaitForExit();
                    
                    if (process.ExitCode == 0)
                    {
                        return name;
                    }
                }
                catch { }
            }

            // 2. 기본 경로 확인
            string[] defaultPaths = {
                @"C:\Python39\python.exe",
                @"C:\Python310\python.exe",
                @"C:\Python311\python.exe",
                @"C:\Python312\python.exe",
                @"C:\Program Files\Python39\python.exe"
            };

            foreach (var path in defaultPaths)
            {
                if (File.Exists(path))
                    return path;
            }

            return "python"; // Fallback
        }

        /// <summary>
        /// 번역 데이터를 학습용으로 처리
        /// </summary>
        public async Task<LearningResult> ProcessTranslationForLearningAsync(
            string translatedText,
            string originalText,
            long rawDataId)
        {
            try
            {
                // 1. Python NLP 분석 실행
                var analysisResult = await RunPythonAnalysisAsync(translatedText);

                if (!analysisResult.Success)
                {
                    return new LearningResult
                    {
                        Success = false,
                        ErrorMessage = analysisResult.ErrorMessage
                    };
                }

                // 2. 문장 저장
                var sentenceId = await SaveSentenceAsync(originalText, translatedText, rawDataId);

                // 3. 추출된 단어 저장
                int savedCount = 0;
                foreach (var wordData in analysisResult.Words)
                {
                    bool success = await SaveVocabularyAsync(wordData, sentenceId);
                    if (success)
                        savedCount++;
                }

                return new LearningResult
                {
                    Success = true,
                    ExtractedWordsCount = analysisResult.Words.Count,
                    SavedWordsCount = savedCount
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Learning] 처리 실패: {ex.Message}");
                return new LearningResult
                {
                    Success = false,
                    ErrorMessage = ex.Message
                };
            }
        }

        /// <summary>
        /// Python analyzer.py 실행
        /// </summary>
        private async Task<PythonAnalysisResult> RunPythonAnalysisAsync(string text)
        {
            try
            {
                // JSON 입력 생성
                var input = new { text = text };
                string inputJson = JsonSerializer.Serialize(input);

                // Python 프로세스 실행
                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = _pythonExecutablePath,
                        Arguments = $"\"{_analyzerScriptPath}\" \"{inputJson.Replace("\"", "\\\"")}\"",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true,
                        StandardOutputEncoding = System.Text.Encoding.UTF8
                    }
                };

                process.Start();
                string output = await process.StandardOutput.ReadToEndAsync();
                string error = await process.StandardError.ReadToEndAsync();
                await process.WaitForExitAsync();

                if (process.ExitCode != 0)
                {
                    Console.WriteLine($"[Learning] Python Error: {error}");
                    return new PythonAnalysisResult
                    {
                        Success = false,
                        ErrorMessage = error
                    };
                }

                // JSON 파싱
                var result = JsonSerializer.Deserialize<PythonAnalysisResult>(output, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                return result;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Learning] Python 실행 실패: {ex.Message}");
                return new PythonAnalysisResult
                {
                    Success = false,
                    ErrorMessage = ex.Message
                };
            }
        }

        /// <summary>
        /// 문장 저장
        /// </summary>
        private async Task<long> SaveSentenceAsync(string originalSentence, string translatedSentence, long rawDataId)
        {
            return await _sentencesDAO.InsertAsync(new Data.Models.LearnSentence
            {
                OriginalSentence = originalSentence,
                TranslatedSentence = translatedSentence,
                GrammarScore = 0.8, // Placeholder
                Complexity = "MEDIUM",
                SourceRawId = rawDataId
            });
        }

        /// <summary>
        /// 단어 저장 또는 업데이트
        /// </summary>
        private async Task<bool> SaveVocabularyAsync(WordData wordData, long? sentenceId)
        {
            try
            {
                // 번역 (간단한 구현 - 실제로는 TranslationManager 사용)
                string translatedWord = await TranslateWordAsync(wordData.Word);

                var vocab = new Data.Models.LearnVocabulary
                {
                    OriginalWord = wordData.Word,
                    TranslatedWord = translatedWord,
                    PartOfSpeech = wordData.Pos,
                    DifficultyLevel = wordData.Difficulty,
                    ContextSentenceId = sentenceId
                };

                await _vocabularyDAO.UpsertAsync(vocab);
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Learning] 단어 저장 실패: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 단어 번역 (간단한 구현)
        /// </summary>
        private async Task<string> TranslateWordAsync(string word)
        {
            // TODO: TranslationManager 사용하여 실제 번역
            // 현재는 placeholder
            return $"[{word}]";
        }
    }

    #region Data Models

    /// <summary>
    /// Python 분석 결과
    /// </summary>
    public class PythonAnalysisResult
    {
        public bool Success { get; set; }
        public List<WordData> Words { get; set; } = new List<WordData>();
        public int TotalCount { get; set; }
        public string ErrorMessage { get; set; }

        // Alias for total_count (Python snake_case)
        [System.Text.Json.Serialization.JsonPropertyName("total_count")]
        public int Total_Count
        {
            get => TotalCount;
            set => TotalCount = value;
        }
    }

    /// <summary>
    /// 단어 데이터 (JSON 키 매칭 확인)
    /// </summary>
    public class WordData
    {
        [System.Text.Json.Serialization.JsonPropertyName("word")]
        public string Word { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("pos")]
        public string Pos { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("difficulty")]
        public string Difficulty { get; set; }
    }

    /// <summary>
    /// 학습 처리 결과
    /// </summary>
    public class LearningResult
    {
        public bool Success { get; set; }
        public int ExtractedWordsCount { get; set; }
        public int SavedWordsCount { get; set; }
        public string ErrorMessage { get; set; }
    }

    #endregion

    #region DAO Classes (Placeholder - 실제로는 별도 파일)

    /// <summary>
    /// LearnVocabulary DAO
    /// </summary>
    public class LearnVocabularyDAO
    {
        private readonly DatabaseManager _dbManager;

        public LearnVocabularyDAO()
        {
            _dbManager = DatabaseManager.Instance;
        }

        public async Task UpsertAsync(Data.Models.LearnVocabulary vocab)
        {
            const string sql = @"
                INSERT INTO LearnVocabulary 
                (OriginalWord, TranslatedWord, PartOfSpeech, DifficultyLevel, ContextSentenceId, Frequency)
                VALUES (@OriginalWord, @TranslatedWord, @PartOfSpeech, @DifficultyLevel, @ContextSentenceId, 1)
                ON CONFLICT(OriginalWord, PartOfSpeech) DO UPDATE SET
                    Frequency = Frequency + 1,
                    LastSeen = CURRENT_TIMESTAMP,
                    ContextSentenceId = COALESCE(@ContextSentenceId, ContextSentenceId)
            ";

            using (var connection = await _dbManager.GetConnectionAsync())
            using (var command = new System.Data.SQLite.SQLiteCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@OriginalWord", vocab.OriginalWord);
                command.Parameters.AddWithValue("@TranslatedWord", vocab.TranslatedWord);
                command.Parameters.AddWithValue("@PartOfSpeech", (object)vocab.PartOfSpeech ?? DBNull.Value);
                command.Parameters.AddWithValue("@DifficultyLevel", (object)vocab.DifficultyLevel ?? DBNull.Value);
                command.Parameters.AddWithValue("@ContextSentenceId", vocab.ContextSentenceId.HasValue ? 
                    (object)vocab.ContextSentenceId.Value : DBNull.Value);

                await command.ExecuteNonQueryAsync();
            }
        }
    }

    /// <summary>
    /// LearnSentences DAO
    /// </summary>
    public class LearnSentencesDAO
    {
        private readonly DatabaseManager _dbManager;

        public LearnSentencesDAO()
        {
            _dbManager = DatabaseManager.Instance;
        }

        public async Task<long> InsertAsync(Data.Models.LearnSentence sentence)
        {
            const string sql = @"
                INSERT OR IGNORE INTO LearnSentences 
                (OriginalSentence, TranslatedSentence, GrammarScore, Complexity, SourceRawId)
                VALUES (@OriginalSentence, @TranslatedSentence, @GrammarScore, @Complexity, @SourceRawId);
                SELECT last_insert_rowid();
            ";

            using (var connection = await _dbManager.GetConnectionAsync())
            using (var command = new System.Data.SQLite.SQLiteCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@OriginalSentence", sentence.OriginalSentence);
                command.Parameters.AddWithValue("@TranslatedSentence", sentence.TranslatedSentence);
                command.Parameters.AddWithValue("@GrammarScore", sentence.GrammarScore.HasValue ? 
                    (object)sentence.GrammarScore.Value : DBNull.Value);
                command.Parameters.AddWithValue("@Complexity", (object)sentence.Complexity ?? DBNull.Value);
                command.Parameters.AddWithValue("@SourceRawId", sentence.SourceRawId.HasValue ? 
                    (object)sentence.SourceRawId.Value : DBNull.Value);

                var result = await command.ExecuteScalarAsync();
                return Convert.ToInt64(result);
            }
        }
    }

    #endregion
}

namespace TransLearn.Data.Models
{
    /// <summary>
    /// LearnVocabulary 모델
    /// </summary>
    public class LearnVocabulary
    {
        public long Id { get; set; }
        public string OriginalWord { get; set; }
        public string TranslatedWord { get; set; }
        public string PartOfSpeech { get; set; }
        public int Frequency { get; set; }
        public string DifficultyLevel { get; set; }
        public DateTime FirstSeen { get; set; }
        public DateTime LastSeen { get; set; }
        public long? ContextSentenceId { get; set; }
        public bool UserMarked { get; set; }
        public int MasteryLevel { get; set; }
    }

    /// <summary>
    /// LearnSentence 모델
    /// </summary>
    public class LearnSentence
    {
        public long Id { get; set; }
        public string OriginalSentence { get; set; }
        public string TranslatedSentence { get; set; }
        public double? GrammarScore { get; set; }
        public string Complexity { get; set; }
        public string ContainsVocabIds { get; set; }
        public int UsageCount { get; set; }
        public DateTime CreatedDate { get; set; }
        public long? SourceRawId { get; set; }
    }
}
