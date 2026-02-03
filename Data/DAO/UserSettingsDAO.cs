using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Threading.Tasks;

namespace TransLearn.Data.DAO
{
    /// <summary>
    /// UserSettings DAO - 사용자 환경설정 관리
    /// </summary>
    public class UserSettingsDAO
    {
        private readonly DatabaseManager _dbManager;
        private readonly Dictionary<string, string> _cache;
        private readonly object _cacheLock = new object();

        public UserSettingsDAO()
        {
            _dbManager = DatabaseManager.Instance;
            _cache = new Dictionary<string, string>();
            LoadCacheAsync();
        }

        /// <summary>
        /// 캐시 초기 로드
        /// </summary>
        private async void LoadCacheAsync()
        {
            try
            {
                var settings = await GetAllAsync();
                lock (_cacheLock)
                {
                    _cache.Clear();
                    foreach (var setting in settings)
                    {
                        _cache[setting.Key] = setting.Value;
                    }
                }
                Console.WriteLine($"[SettingsDAO] 캐시 로드 완료: {_cache.Count}개 항목");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SettingsDAO] 캐시 로드 실패: {ex.Message}");
            }
        }

        /// <summary>
        /// 설정 값 조회 (캐시 우선)
        /// </summary>
        public async Task<string> GetValueAsync(string key)
        {
            // 1. 캐시 확인
            lock (_cacheLock)
            {
                if (_cache.ContainsKey(key))
                    return _cache[key];
            }

            // 2. DB 조회
            const string sql = "SELECT Value FROM UserSettings WHERE Key = @Key";

            using (var connection = await _dbManager.GetConnectionAsync())
            using (var command = new SQLiteCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@Key", key);
                var result = await command.ExecuteScalarAsync();
                
                string value = result?.ToString();
                
                // 캐시 업데이트
                if (value != null)
                {
                    lock (_cacheLock)
                    {
                        _cache[key] = value;
                    }
                }
                
                return value;
            }
        }

        /// <summary>
        /// 동기 버전 (Fast Track에서 사용)
        /// </summary>
        public string GetValue(string key)
        {
            lock (_cacheLock)
            {
                return _cache.ContainsKey(key) ? _cache[key] : null;
            }
        }

        /// <summary>
        /// Integer 값 조회
        /// </summary>
        public async Task<int> GetIntValueAsync(string key, int defaultValue = 0)
        {
            string value = await GetValueAsync(key);
            return int.TryParse(value, out int result) ? result : defaultValue;
        }

        /// <summary>
        /// Boolean 값 조회
        /// </summary>
        public async Task<bool> GetBoolValueAsync(string key, bool defaultValue = false)
        {
            string value = await GetValueAsync(key);
            return bool.TryParse(value, out bool result) ? result : defaultValue;
        }

        /// <summary>
        /// Double 값 조회
        /// </summary>
        public async Task<double> GetDoubleValueAsync(string key, double defaultValue = 0.0)
        {
            string value = await GetValueAsync(key);
            return double.TryParse(value, out double result) ? result : defaultValue;
        }

        /// <summary>
        /// 설정 값 저장 또는 업데이트
        /// </summary>
        public async Task SetValueAsync(string key, string value)
        {
            const string sql = @"
                INSERT INTO UserSettings (Key, Value, UpdatedDate)
                VALUES (@Key, @Value, CURRENT_TIMESTAMP)
                ON CONFLICT(Key) DO UPDATE SET 
                    Value = @Value,
                    UpdatedDate = CURRENT_TIMESTAMP
            ";

            using (var connection = await _dbManager.GetConnectionAsync())
            using (var command = new SQLiteCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@Key", key);
                command.Parameters.AddWithValue("@Value", value);
                await command.ExecuteNonQueryAsync();
            }

            // 캐시 업데이트
            lock (_cacheLock)
            {
                _cache[key] = value;
            }

            Console.WriteLine($"[SettingsDAO] 설정 업데이트: {key} = {value}");
        }

        /// <summary>
        /// 여러 설정 한번에 저장
        /// </summary>
        public async Task SetMultipleAsync(Dictionary<string, string> settings)
        {
            using (var connection = await _dbManager.GetConnectionAsync())
            using (var transaction = connection.BeginTransaction())
            {
                try
                {
                    const string sql = @"
                        INSERT INTO UserSettings (Key, Value, UpdatedDate)
                        VALUES (@Key, @Value, CURRENT_TIMESTAMP)
                        ON CONFLICT(Key) DO UPDATE SET 
                            Value = @Value,
                            UpdatedDate = CURRENT_TIMESTAMP
                    ";

                    foreach (var kvp in settings)
                    {
                        using (var command = new SQLiteCommand(sql, connection, transaction))
                        {
                            command.Parameters.AddWithValue("@Key", kvp.Key);
                            command.Parameters.AddWithValue("@Value", kvp.Value);
                            await command.ExecuteNonQueryAsync();
                        }

                        // 캐시 업데이트
                        lock (_cacheLock)
                        {
                            _cache[kvp.Key] = kvp.Value;
                        }
                    }

                    transaction.Commit();
                    Console.WriteLine($"[SettingsDAO] {settings.Count}개 설정 업데이트 완료");
                }
                catch
                {
                    transaction.Rollback();
                    throw;
                }
            }
        }

        /// <summary>
        /// 설정 삭제
        /// </summary>
        public async Task DeleteAsync(string key)
        {
            const string sql = "DELETE FROM UserSettings WHERE Key = @Key";

            using (var connection = await _dbManager.GetConnectionAsync())
            using (var command = new SQLiteCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@Key", key);
                await command.ExecuteNonQueryAsync();
            }

            // 캐시에서 제거
            lock (_cacheLock)
            {
                _cache.Remove(key);
            }
        }

        /// <summary>
        /// 모든 설정 조회
        /// </summary>
        public async Task<List<UserSetting>> GetAllAsync()
        {
            const string sql = "SELECT * FROM UserSettings ORDER BY Category, Key";

            var settings = new List<UserSetting>();

            using (var connection = await _dbManager.GetConnectionAsync())
            using (var command = new SQLiteCommand(sql, connection))
            using (var reader = (SQLiteDataReader)await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    settings.Add(MapFromReader(reader));
                }
            }

            return settings;
        }

        /// <summary>
        /// 카테고리별 설정 조회
        /// </summary>
        public async Task<List<UserSetting>> GetByCategoryAsync(string category)
        {
            const string sql = "SELECT * FROM UserSettings WHERE Category = @Category ORDER BY Key";

            var settings = new List<UserSetting>();

            using (var connection = await _dbManager.GetConnectionAsync())
            using (var command = new SQLiteCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@Category", category);

                using (var reader = (SQLiteDataReader)await command.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        settings.Add(MapFromReader(reader));
                    }
                }
            }

            return settings;
        }

        /// <summary>
        /// 기본값으로 초기화
        /// </summary>
        public async Task ResetToDefaultsAsync()
        {
            const string sql = "DELETE FROM UserSettings";

            using (var connection = await _dbManager.GetConnectionAsync())
            using (var command = new SQLiteCommand(sql, connection))
            {
                await command.ExecuteNonQueryAsync();
            }

            // 기본 설정 다시 삽입 (DatabaseManager의 스키마에 정의됨)
            // 캐시 리로드
            LoadCacheAsync();

            Console.WriteLine("[SettingsDAO] 설정 초기화 완료");
        }

        /// <summary>
        /// SQLiteDataReader에서 엔티티로 매핑
        /// </summary>
        private UserSetting MapFromReader(SQLiteDataReader reader)
        {
            return new UserSetting
            {
                Key = reader.GetString(reader.GetOrdinal("Key")),
                Value = reader.GetString(reader.GetOrdinal("Value")),
                DataType = reader.GetString(reader.GetOrdinal("DataType")),
                Category = reader.IsDBNull(reader.GetOrdinal("Category")) ? 
                    null : reader.GetString(reader.GetOrdinal("Category")),
                Description = reader.IsDBNull(reader.GetOrdinal("Description")) ? 
                    null : reader.GetString(reader.GetOrdinal("Description")),
                UpdatedDate = reader.GetDateTime(reader.GetOrdinal("UpdatedDate"))
            };
        }
    }

    /// <summary>
    /// UserSetting 엔티티
    /// </summary>
    public class UserSetting
    {
        public string Key { get; set; }
        public string Value { get; set; }
        public string DataType { get; set; }
        public string Category { get; set; }
        public string Description { get; set; }
        public DateTime UpdatedDate { get; set; }
    }
}
