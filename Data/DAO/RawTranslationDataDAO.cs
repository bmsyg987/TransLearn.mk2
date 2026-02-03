using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.Threading.Tasks;

namespace TransLearn.Data.DAO
{
    using TransLearn.Data.Models;

    /// <summary>
    /// RawTranslationData DAO (UPDATED v1.1)
    /// NEW: ScreenshotPath, AudioFilePath 컬럼 처리
    /// </summary>
    public class RawTranslationDataDAO
    {
        private readonly DatabaseManager _dbManager;
        public async Task<List<RawTranslationData>> GetAllAsync()
        {
            var list = new List<RawTranslationData>();
            const string sql = "SELECT * FROM RawTranslationData ORDER BY Timestamp DESC LIMIT 100";

            try
            {
                using (var connection = await _dbManager.GetConnectionAsync())
                using (var command = new SQLiteCommand(sql, connection))
                {
                    // [수정] (SQLiteDataReader) 형변환 추가로 CS1503 오류 해결
                    using (var reader = (SQLiteDataReader)await command.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            list.Add(MapFromReader(reader));
                        }
                    }
                }
            }
            catch { /* 테이블이 없거나 데이터 오류 시 무시 */ }

            return list;
        }
        public RawTranslationDataDAO()
        {
            _dbManager = DatabaseManager.Instance;
        }

        /// <summary>
        /// 새 번역 데이터 삽입 (비동기) - UPDATED
        /// </summary>
        public async Task<long> InsertAsync(RawTranslationData data)
        {
            const string sql = @"
                INSERT INTO RawTranslationData 
                (SourceText, TranslatedText, SourceLanguage, TargetLanguage, MediaType, 
                 ApplicationName, WindowTitle, ConfidenceScore, ScreenshotPath, AudioFilePath)
                VALUES 
                (@SourceText, @TranslatedText, @SourceLanguage, @TargetLanguage, @MediaType,
                 @ApplicationName, @WindowTitle, @ConfidenceScore, @ScreenshotPath, @AudioFilePath);
                SELECT last_insert_rowid();
            ";

            try
            {
                using (var connection = await _dbManager.GetConnectionAsync())
                using (var command = new SQLiteCommand(sql, connection))
                {
                    AddParameters(command, data);
                    var result = await command.ExecuteScalarAsync();
                    return Convert.ToInt64(result);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[DAO] RawData 삽입 실패: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// 동기 삽입 (Fast Track에서 사용) - UPDATED
        /// </summary>
        public long Insert(RawTranslationData data)
        {
            const string sql = @"
                INSERT INTO RawTranslationData 
                (SourceText, TranslatedText, SourceLanguage, TargetLanguage, MediaType, 
                 ApplicationName, WindowTitle, ConfidenceScore, ScreenshotPath, AudioFilePath)
                VALUES 
                (@SourceText, @TranslatedText, @SourceLanguage, @TargetLanguage, @MediaType,
                 @ApplicationName, @WindowTitle, @ConfidenceScore, @ScreenshotPath, @AudioFilePath);
                SELECT last_insert_rowid();
            ";

            try
            {
                using (var connection = _dbManager.GetConnection())
                {
                    connection.Open();
                    using (var command = new SQLiteCommand(sql, connection))
                    {
                        AddParameters(command, data);
                        var result = command.ExecuteScalar();
                        return Convert.ToInt64(result);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[DAO] RawData 삽입 실패: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// ID로 데이터 조회
        /// </summary>
        public async Task<RawTranslationData> GetByIdAsync(long id)
        {
            const string sql = "SELECT * FROM RawTranslationData WHERE Id = @Id";

            using (var connection = await _dbManager.GetConnectionAsync())
            using (var command = new SQLiteCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@Id", id);
                
                using (var reader = (SQLiteDataReader)await command.ExecuteReaderAsync())
                {
                    if (await reader.ReadAsync())
                    {
                        return MapFromReader(reader);
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// 날짜 범위로 데이터 조회
        /// </summary>
        public async Task<List<RawTranslationData>> GetByDateRangeAsync(DateTime startDate, DateTime endDate)
        {
            const string sql = @"
                SELECT * FROM RawTranslationData 
                WHERE CreatedDate BETWEEN @StartDate AND @EndDate
                ORDER BY Timestamp DESC
            ";

            var results = new List<RawTranslationData>();

            using (var connection = await _dbManager.GetConnectionAsync())
            using (var command = new SQLiteCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@StartDate", startDate.Date);
                command.Parameters.AddWithValue("@EndDate", endDate.Date);

                using (var reader = (SQLiteDataReader)await command.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        results.Add(MapFromReader(reader));
                    }
                }
            }

            return results;
        }

        /// <summary>
        /// 특정 응용프로그램의 번역 기록 조회
        /// </summary>
        public async Task<List<RawTranslationData>> GetByApplicationAsync(string applicationName, int limit = 100)
        {
            const string sql = @"
                SELECT * FROM RawTranslationData 
                WHERE ApplicationName = @AppName
                ORDER BY Timestamp DESC
                LIMIT @Limit
            ";

            var results = new List<RawTranslationData>();

            using (var connection = await _dbManager.GetConnectionAsync())
            using (var command = new SQLiteCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@AppName", applicationName);
                command.Parameters.AddWithValue("@Limit", limit);

                using (var reader = (SQLiteDataReader)await command.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        results.Add(MapFromReader(reader));
                    }
                }
            }

            return results;
        }

        /// <summary>
        /// 미처리 학습 데이터 조회 (Slow Track에서 사용)
        /// </summary>
        public async Task<List<RawTranslationData>> GetUnprocessedForLearningAsync(int limit = 50)
        {
            const string sql = @"
                SELECT * FROM RawTranslationData 
                WHERE ProcessedForLearning = 0 AND IsFiltered = 0
                ORDER BY Timestamp ASC
                LIMIT @Limit
            ";

            var results = new List<RawTranslationData>();

            using (var connection = await _dbManager.GetConnectionAsync())
            using (var command = new SQLiteCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@Limit", limit);

                using (var reader = (SQLiteDataReader)await command.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        results.Add(MapFromReader(reader));
                    }
                }
            }

            return results;
        }

        /// <summary>
        /// 학습 처리 완료 표시
        /// </summary>
        public async Task MarkAsProcessedAsync(long id)
        {
            const string sql = "UPDATE RawTranslationData SET ProcessedForLearning = 1 WHERE Id = @Id";

            using (var connection = await _dbManager.GetConnectionAsync())
            using (var command = new SQLiteCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@Id", id);
                await command.ExecuteNonQueryAsync();
            }
        }

        /// <summary>
        /// 필터링된 데이터로 표시
        /// </summary>
        public async Task MarkAsFilteredAsync(long id)
        {
            const string sql = "UPDATE RawTranslationData SET IsFiltered = 1 WHERE Id = @Id";

            using (var connection = await _dbManager.GetConnectionAsync())
            using (var command = new SQLiteCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@Id", id);
                await command.ExecuteNonQueryAsync();
            }
        }

        /// <summary>
        /// 오래된 데이터 정리
        /// </summary>
        public async Task<int> CleanupOldDataAsync(int retentionDays)
        {
            const string sql = @"
                DELETE FROM RawTranslationData 
                WHERE CreatedDate < date('now', '-' || @Days || ' days')
            ";

            using (var connection = await _dbManager.GetConnectionAsync())
            using (var command = new SQLiteCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@Days", retentionDays);
                return await command.ExecuteNonQueryAsync();
            }
        }

        /// <summary>
        /// 통계 조회 - 응용프로그램별 번역 횟수
        /// </summary>
        public async Task<Dictionary<string, int>> GetApplicationStatisticsAsync(DateTime? startDate = null)
        {
            string sql = @"
                SELECT ApplicationName, COUNT(*) as Count
                FROM RawTranslationData
                WHERE ApplicationName IS NOT NULL
            ";

            if (startDate.HasValue)
            {
                sql += " AND CreatedDate >= @StartDate";
            }

            sql += " GROUP BY ApplicationName ORDER BY Count DESC";

            var stats = new Dictionary<string, int>();

            using (var connection = await _dbManager.GetConnectionAsync())
            using (var command = new SQLiteCommand(sql, connection))
            {
                if (startDate.HasValue)
                {
                    command.Parameters.AddWithValue("@StartDate", startDate.Value.Date);
                }

                using (var reader = await command.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        string appName = reader.GetString(0);
                        int count = reader.GetInt32(1);
                        stats[appName] = count;
                    }
                }
            }

            return stats;
        }

        /// <summary>
        /// SQLiteCommand에 파라미터 추가 - UPDATED
        /// </summary>
        private void AddParameters(SQLiteCommand command, RawTranslationData data)
        {
            command.Parameters.AddWithValue("@SourceText", data.SourceText);
            command.Parameters.AddWithValue("@TranslatedText", data.TranslatedText);
            command.Parameters.AddWithValue("@SourceLanguage", data.SourceLanguage);
            command.Parameters.AddWithValue("@TargetLanguage", data.TargetLanguage);
            command.Parameters.AddWithValue("@MediaType", data.MediaType.ToString());
            command.Parameters.AddWithValue("@ApplicationName", (object)data.ApplicationName ?? DBNull.Value);
            command.Parameters.AddWithValue("@WindowTitle", (object)data.WindowTitle ?? DBNull.Value);
            command.Parameters.AddWithValue("@ConfidenceScore", data.ConfidenceScore.HasValue ? 
                (object)data.ConfidenceScore.Value : DBNull.Value);
            
            // NEW: Media file paths
            command.Parameters.AddWithValue("@ScreenshotPath", (object)data.ScreenshotPath ?? DBNull.Value);
            command.Parameters.AddWithValue("@AudioFilePath", (object)data.AudioFilePath ?? DBNull.Value);
        }

        /// <summary>
        /// SQLiteDataReader에서 엔티티로 매핑 - UPDATED
        /// </summary>
        private RawTranslationData MapFromReader(SQLiteDataReader reader)
        {
            return new RawTranslationData
            {
                Id = reader.GetInt64(reader.GetOrdinal("Id")),
                Timestamp = reader.GetDateTime(reader.GetOrdinal("Timestamp")),
                SourceText = reader.GetString(reader.GetOrdinal("SourceText")),
                TranslatedText = reader.GetString(reader.GetOrdinal("TranslatedText")),
                SourceLanguage = reader.GetString(reader.GetOrdinal("SourceLanguage")),
                TargetLanguage = reader.GetString(reader.GetOrdinal("TargetLanguage")),
                MediaType = Enum.Parse<MediaType>(reader.GetString(reader.GetOrdinal("MediaType"))),
                ApplicationName = reader.IsDBNull(reader.GetOrdinal("ApplicationName")) ? 
                    null : reader.GetString(reader.GetOrdinal("ApplicationName")),
                WindowTitle = reader.IsDBNull(reader.GetOrdinal("WindowTitle")) ? 
                    null : reader.GetString(reader.GetOrdinal("WindowTitle")),
                ConfidenceScore = reader.IsDBNull(reader.GetOrdinal("ConfidenceScore")) ? 
                    null : reader.GetDouble(reader.GetOrdinal("ConfidenceScore")),
                ProcessedForLearning = reader.GetInt32(reader.GetOrdinal("ProcessedForLearning")) == 1,
                IsFiltered = reader.GetInt32(reader.GetOrdinal("IsFiltered")) == 1,
                CreatedDate = reader.GetDateTime(reader.GetOrdinal("CreatedDate")),
                
                // NEW: Media file paths
                ScreenshotPath = reader.IsDBNull(reader.GetOrdinal("ScreenshotPath")) ? 
                    null : reader.GetString(reader.GetOrdinal("ScreenshotPath")),
                AudioFilePath = reader.IsDBNull(reader.GetOrdinal("AudioFilePath")) ? 
                    null : reader.GetString(reader.GetOrdinal("AudioFilePath"))
            };
        }
    }
}
