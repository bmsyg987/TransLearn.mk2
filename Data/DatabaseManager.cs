using System;
using System.Data;
using System.Data.SQLite;
using System.IO;
using System.Threading.Tasks;

namespace TransLearn.Data
{
    /// <summary>
    /// SQLite 데이터베이스 연결 및 스키마 초기화를 담당하는 싱글톤 클래스
    /// Thread-safe lazy initialization 패턴 사용
    /// </summary>
    public sealed class DatabaseManager
    {
        private static readonly Lazy<DatabaseManager> _instance = 
            new Lazy<DatabaseManager>(() => new DatabaseManager());

        private readonly string _connectionString;
        private readonly string _databasePath;
        private readonly object _lockObject = new object();

        // 싱글톤 인스턴스 접근
        public static DatabaseManager Instance => _instance.Value;

        // Private 생성자 (싱글톤 패턴)
        private DatabaseManager()
        {
            // 데이터베이스 파일 경로 설정 (사용자 AppData 폴더)
            string appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appFolder = Path.Combine(appDataPath, "TransLearn");
            
            // 폴더가 없으면 생성
            if (!Directory.Exists(appFolder))
            {
                Directory.CreateDirectory(appFolder);
            }

            _databasePath = Path.Combine(appFolder, "TransLearnData.db");
            _connectionString = $"Data Source={_databasePath};Version=3;Pooling=true;Max Pool Size=100;";

            // 데이터베이스 초기화
            InitializeDatabase();
        }

        /// <summary>
        /// 데이터베이스 스키마 초기화 (최초 실행 시 테이블 생성)
        /// </summary>
        private void InitializeDatabase()
        {
            try
            {
                bool isNewDatabase = !File.Exists(_databasePath);

                // 연결 테스트 및 스키마 생성
                using (var connection = GetConnection())
                {
                    connection.Open();

                    if (isNewDatabase)
                    {
                        Console.WriteLine($"[DB] 새 데이터베이스 생성: {_databasePath}");
                    }

                    // SQL 스키마 파일 실행 (임베디드 리소스 또는 외부 파일)
                    ExecuteSchemaScript(connection);

                    Console.WriteLine("[DB] 데이터베이스 초기화 완료");
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"데이터베이스 초기화 실패: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// SQL 스키마 스크립트 실행
        /// </summary>
        private void ExecuteSchemaScript(SQLiteConnection connection)
        {
            // 스크립트 로드
            string schemaScript = LoadSchemaScript();

            if (string.IsNullOrEmpty(schemaScript))
            {
                throw new Exception("스키마 스크립트를 찾을 수 없습니다.");
            }

            // [수정됨] Split 로직 제거. 통째로 실행.
            using (var transaction = connection.BeginTransaction())
            {
                try
                {
                    using (var command = new SQLiteCommand(connection))
                    {
                        command.Transaction = transaction;
                        command.CommandText = schemaScript;

                        // 한 번에 실행 (SQLite 엔진이 내부적으로 문장을 구분하여 처리함)
                        command.ExecuteNonQuery();
                    }

                    transaction.Commit();
                }
                catch (Exception ex)
                {
                    transaction.Rollback();
                    // 구체적인 오류 원인을 파악하기 위해 메시지 보강
                    throw new Exception($"스키마 실행 중 오류 발생: {ex.Message}", ex);
                }
            }
        }
        

        /// <summary>
        /// 스키마 스크립트 로드 (임베디드 리소스 또는 파일)
        /// </summary>
        private string LoadSchemaScript()
        {
            // 방법 1: 프로젝트에 임베디드 리소스로 추가한 경우
            // var assembly = Assembly.GetExecutingAssembly();
            // string resourceName = "TransLearn.Resources.TransLearn_Database_Schema.sql";
            // using (Stream stream = assembly.GetManifestResourceStream(resourceName))
            // using (StreamReader reader = new StreamReader(stream))
            // {
            //     return reader.ReadToEnd();
            // }

            // 방법 2: 외부 파일에서 로드 (개발 단계)
            string scriptPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "TransLearn_Database_Schema.sql");
            
            if (File.Exists(scriptPath))
            {
                return File.ReadAllText(scriptPath);
            }

            // 방법 3: 하드코딩 (간단한 스키마만 포함)
            return GetEmbeddedSchema();
        }

        /// <summary>
        /// 기본 스키마 (파일을 찾지 못한 경우 대체용)
        /// </summary>
        private string GetEmbeddedSchema()
        {
            return @"
                CREATE TABLE IF NOT EXISTS RawTranslationData (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Timestamp DATETIME DEFAULT CURRENT_TIMESTAMP,
                    SourceText TEXT NOT NULL,
                    TranslatedText TEXT NOT NULL,
                    SourceLanguage TEXT NOT NULL,
                    TargetLanguage TEXT NOT NULL,
                    MediaType TEXT NOT NULL,
                    ApplicationName TEXT,
                    WindowTitle TEXT,
                    ConfidenceScore REAL,
                    ProcessedForLearning INTEGER DEFAULT 0,
                    IsFiltered INTEGER DEFAULT 0,
                    CreatedDate DATE DEFAULT (date('now'))
                );

                CREATE TABLE IF NOT EXISTS LearnVocabulary (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    OriginalWord TEXT NOT NULL,
                    TranslatedWord TEXT NOT NULL,
                    PartOfSpeech TEXT,
                    Frequency INTEGER DEFAULT 1,
                    DifficultyLevel TEXT,
                    FirstSeen DATETIME DEFAULT CURRENT_TIMESTAMP,
                    LastSeen DATETIME DEFAULT CURRENT_TIMESTAMP,
                    ContextSentenceId INTEGER,
                    UserMarked INTEGER DEFAULT 0,
                    MasteryLevel INTEGER DEFAULT 0,
                    UNIQUE(OriginalWord, PartOfSpeech)
                );

                CREATE TABLE IF NOT EXISTS UserSettings (
                    Key TEXT PRIMARY KEY,
                    Value TEXT NOT NULL,
                    DataType TEXT DEFAULT 'STRING',
                    Category TEXT,
                    Description TEXT,
                    UpdatedDate DATETIME DEFAULT CURRENT_TIMESTAMP
                );

                INSERT OR IGNORE INTO UserSettings (Key, Value) VALUES ('DefaultTargetLanguage', 'KO');
            ";
        }

        /// <summary>
        /// 새 SQLite 연결 생성 (Connection Pooling 활성화)
        /// </summary>
        public SQLiteConnection GetConnection()
        {
            return new SQLiteConnection(_connectionString);
        }

        /// <summary>
        /// 비동기 연결 생성 및 열기
        /// </summary>
        public async Task<SQLiteConnection> GetConnectionAsync()
        {
            var connection = new SQLiteConnection(_connectionString);
            await connection.OpenAsync();
            return connection;
        }

        /// <summary>
        /// 데이터베이스 무결성 검사
        /// </summary>
        public bool CheckDatabaseIntegrity()
        {
            try
            {
                using (var connection = GetConnection())
                {
                    connection.Open();
                    using (var command = new SQLiteCommand("PRAGMA integrity_check;", connection))
                    {
                        var result = command.ExecuteScalar()?.ToString();
                        return result == "ok";
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[DB] 무결성 검사 실패: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 데이터베이스 백업
        /// </summary>
        public void BackupDatabase(string backupPath = null)
        {
            try
            {
                if (string.IsNullOrEmpty(backupPath))
                {
                    string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    backupPath = Path.Combine(Path.GetDirectoryName(_databasePath), $"TransLearnData_Backup_{timestamp}.db");
                }

                File.Copy(_databasePath, backupPath, true);
                Console.WriteLine($"[DB] 백업 완료: {backupPath}");
            }
            catch (Exception ex)
            {
                throw new Exception($"데이터베이스 백업 실패: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// 데이터베이스 최적화 (VACUUM)
        /// </summary>
        public void OptimizeDatabase()
        {
            try
            {
                using (var connection = GetConnection())
                {
                    connection.Open();
                    using (var command = new SQLiteCommand("VACUUM; ANALYZE;", connection))
                    {
                        command.ExecuteNonQuery();
                    }
                }
                Console.WriteLine("[DB] 데이터베이스 최적화 완료");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[DB] 최적화 실패: {ex.Message}");
            }
        }

        /// <summary>
        /// 데이터베이스 경로 반환
        /// </summary>
        public string GetDatabasePath() => _databasePath;

        /// <summary>
        /// 연결 문자열 반환
        /// </summary>
        public string GetConnectionString() => _connectionString;
    }
}
