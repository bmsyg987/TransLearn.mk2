using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Threading.Tasks;
using TransLearn.Data.Models;
namespace TransLearn.Data.Models
{
    /// <summary>
    /// ApplicationFilter 엔티티 - 응용프로그램별 캡처 설정
    /// </summary>
    public class ApplicationFilter
    {
        public long Id { get; set; }
        public string ApplicationName { get; set; }  // 예: "chrome.exe"
        public string DisplayName { get; set; }       // 예: "Google Chrome"
        public bool IsEnabled { get; set; }
        public CaptureMode CaptureMode { get; set; }
        public int Priority { get; set; }
        public string SourceLanguage { get; set; }
        public DateTime? LastCaptured { get; set; }
        public DateTime CreatedDate { get; set; }

        public ApplicationFilter()
        {
            IsEnabled = true;
            CaptureMode = CaptureMode.BOTH;
            Priority = 5;
            CreatedDate = DateTime.Now;
        }
    }

    /// <summary>
    /// 캡처 모드 열거형
    /// </summary>
    public enum CaptureMode
    {
        OCR,    // 화면 텍스트만 캡처
        AUDIO,  // 사운드만 캡처
        BOTH    // 둘 다 캡처
    }
}

namespace TransLearn.Data.DAO
{
    using TransLearn.Data.Models;

    /// <summary>
    /// ApplicationFilter DAO - 응용프로그램별 캡처 설정 관리
    /// </summary>
    public class ApplicationFilterDAO
    {
        private readonly DatabaseManager _dbManager;

        public ApplicationFilterDAO()
        {
            _dbManager = DatabaseManager.Instance;
        }

        /// <summary>
        /// 응용프로그램 필터 추가 또는 업데이트
        /// </summary>
        public async Task<long> UpsertAsync(ApplicationFilter filter)
        {
            const string sql = @"
                INSERT INTO ApplicationFilters 
                (ApplicationName, DisplayName, IsEnabled, CaptureMode, Priority, SourceLanguage)
                VALUES 
                (@ApplicationName, @DisplayName, @IsEnabled, @CaptureMode, @Priority, @SourceLanguage)
                ON CONFLICT(ApplicationName) DO UPDATE SET
                    DisplayName = @DisplayName,
                    IsEnabled = @IsEnabled,
                    CaptureMode = @CaptureMode,
                    Priority = @Priority,
                    SourceLanguage = @SourceLanguage;
                SELECT last_insert_rowid();
            ";

            try
            {
                using (var connection = await _dbManager.GetConnectionAsync())
                using (var command = new SQLiteCommand(sql, connection))
                {
                    command.Parameters.AddWithValue("@ApplicationName", filter.ApplicationName);
                    command.Parameters.AddWithValue("@DisplayName", filter.DisplayName ?? filter.ApplicationName);
                    command.Parameters.AddWithValue("@IsEnabled", filter.IsEnabled ? 1 : 0);
                    command.Parameters.AddWithValue("@CaptureMode", filter.CaptureMode.ToString());
                    command.Parameters.AddWithValue("@Priority", filter.Priority);
                    command.Parameters.AddWithValue("@SourceLanguage", (object)filter.SourceLanguage ?? DBNull.Value);

                    var result = await command.ExecuteScalarAsync();
                    return Convert.ToInt64(result);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[DAO] ApplicationFilter Upsert 실패: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// 특정 응용프로그램 필터 조회
        /// </summary>
        public async Task<ApplicationFilter> GetByApplicationNameAsync(string applicationName)
        {
            const string sql = "SELECT * FROM ApplicationFilters WHERE ApplicationName = @AppName";

            using (var connection = await _dbManager.GetConnectionAsync())
            using (var command = new SQLiteCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@AppName", applicationName);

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
        /// 활성화된 모든 응용프로그램 필터 조회 (우선순위 순)
        /// </summary>
        public async Task<List<ApplicationFilter>> GetEnabledFiltersAsync()
        {
            const string sql = @"
                SELECT * FROM ApplicationFilters 
                WHERE IsEnabled = 1
                ORDER BY Priority DESC, ApplicationName ASC
            ";

            var results = new List<ApplicationFilter>();

            using (var connection = await _dbManager.GetConnectionAsync())
            using (var command = new SQLiteCommand(sql, connection))
            using (var reader = (SQLiteDataReader)await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    results.Add(MapFromReader(reader));
                }
            }

            return results;
        }

        /// <summary>
        /// 모든 응용프로그램 필터 조회
        /// </summary>
        public async Task<List<ApplicationFilter>> GetAllAsync()
        {
            const string sql = "SELECT * FROM ApplicationFilters ORDER BY Priority DESC";

            var results = new List<ApplicationFilter>();

            using (var connection = await _dbManager.GetConnectionAsync())
            using (var command = new SQLiteCommand(sql, connection))
            using (var reader = (SQLiteDataReader)await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    results.Add(MapFromReader(reader));
                }
            }

            return results;
        }

        /// <summary>
        /// 응용프로그램 활성화/비활성화 토글
        /// </summary>
        public async Task ToggleEnabledAsync(string applicationName)
        {
            const string sql = @"
                UPDATE ApplicationFilters 
                SET IsEnabled = (CASE WHEN IsEnabled = 1 THEN 0 ELSE 1 END)
                WHERE ApplicationName = @AppName
            ";

            using (var connection = await _dbManager.GetConnectionAsync())
            using (var command = new SQLiteCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@AppName", applicationName);
                await command.ExecuteNonQueryAsync();
            }
        }

        /// <summary>
        /// 마지막 캡처 시간 업데이트
        /// </summary>
        public async Task UpdateLastCapturedAsync(string applicationName)
        {
            const string sql = @"
                UPDATE ApplicationFilters 
                SET LastCaptured = CURRENT_TIMESTAMP
                WHERE ApplicationName = @AppName
            ";

            using (var connection = await _dbManager.GetConnectionAsync())
            using (var command = new SQLiteCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@AppName", applicationName);
                await command.ExecuteNonQueryAsync();
            }
        }

        /// <summary>
        /// 응용프로그램 필터 삭제
        /// </summary>
        public async Task DeleteAsync(string applicationName)
        {
            const string sql = "DELETE FROM ApplicationFilters WHERE ApplicationName = @AppName";

            using (var connection = await _dbManager.GetConnectionAsync())
            using (var command = new SQLiteCommand(sql, connection))
            {
                command.Parameters.AddWithValue("@AppName", applicationName);
                await command.ExecuteNonQueryAsync();
            }
        }

        /// <summary>
        /// 특정 응용프로그램의 캡처 모드 확인
        /// </summary>
        public async Task<CaptureMode?> GetCaptureModeAsync(string applicationName)
        {
            var filter = await GetByApplicationNameAsync(applicationName);
            return filter?.IsEnabled == true ? filter.CaptureMode : null;
        }

        /// <summary>
        /// 응용프로그램이 캡처 대상인지 확인
        /// </summary>
        public async Task<bool> IsCaptureEnabledAsync(string applicationName, CaptureMode requiredMode)
        {
            var filter = await GetByApplicationNameAsync(applicationName);
            
            if (filter == null || !filter.IsEnabled)
                return false;

            return filter.CaptureMode == CaptureMode.BOTH || filter.CaptureMode == requiredMode;
        }

        /// <summary>
        /// 자동으로 새 응용프로그램 등록
        /// </summary>
        public async Task<ApplicationFilter> AutoRegisterApplicationAsync(string applicationName, string windowTitle = null)
        {
            // 이미 존재하는지 확인
            var existing = await GetByApplicationNameAsync(applicationName);
            if (existing != null)
                return existing;

            // 새로운 필터 생성
            var newFilter = new ApplicationFilter
            {
                ApplicationName = applicationName,
                DisplayName = ExtractDisplayName(applicationName, windowTitle),
                IsEnabled = true,  // 기본적으로 활성화
                CaptureMode = CaptureMode.BOTH,
                Priority = 5,  // 중간 우선순위
                SourceLanguage = null  // AUTO 감지
            };

            await UpsertAsync(newFilter);
            Console.WriteLine($"[DAO] 새 응용프로그램 자동 등록: {applicationName}");

            return newFilter;
        }

        /// <summary>
        /// 응용프로그램 이름에서 표시 이름 추출
        /// </summary>
        private string ExtractDisplayName(string applicationName, string windowTitle)
        {
            // 확장자 제거
            string displayName = applicationName.Replace(".exe", "");

            // 알려진 응용프로그램 매핑
            var knownApps = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "chrome", "Google Chrome" },
                { "firefox", "Mozilla Firefox" },
                { "msedge", "Microsoft Edge" },
                { "discord", "Discord" },
                { "zoom", "Zoom" },
                { "slack", "Slack" },
                { "teams", "Microsoft Teams" },
                { "code", "Visual Studio Code" },
                { "vlc", "VLC Media Player" }
            };

            foreach (var kvp in knownApps)
            {
                if (displayName.ToLower().Contains(kvp.Key))
                    return kvp.Value;
            }

            // 윈도우 제목에서 추출 시도
            if (!string.IsNullOrEmpty(windowTitle))
            {
                // 제목의 첫 부분 사용 (예: "YouTube - Google Chrome" → "YouTube")
                var parts = windowTitle.Split(new[] { " - ", " — ", " | " }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length > 0)
                    return parts[0];
            }

            // 기본값: 프로세스 이름 그대로 반환 (첫 글자 대문자)
            return char.ToUpper(displayName[0]) + displayName.Substring(1);
        }

        /// <summary>
        /// SQLiteDataReader에서 엔티티로 매핑
        /// </summary>
        private ApplicationFilter MapFromReader(SQLiteDataReader reader)
        {
            return new ApplicationFilter
            {
                Id = reader.GetInt64(reader.GetOrdinal("Id")),
                ApplicationName = reader.GetString(reader.GetOrdinal("ApplicationName")),
                DisplayName = reader.GetString(reader.GetOrdinal("DisplayName")),
                IsEnabled = reader.GetInt32(reader.GetOrdinal("IsEnabled")) == 1,
                CaptureMode = Enum.Parse<CaptureMode>(reader.GetString(reader.GetOrdinal("CaptureMode"))),
                Priority = reader.GetInt32(reader.GetOrdinal("Priority")),
                SourceLanguage = reader.IsDBNull(reader.GetOrdinal("SourceLanguage")) ?
                    null : reader.GetString(reader.GetOrdinal("SourceLanguage")),
                LastCaptured = reader.IsDBNull(reader.GetOrdinal("LastCaptured")) ?
                    null : reader.GetDateTime(reader.GetOrdinal("LastCaptured")),
                CreatedDate = reader.GetDateTime(reader.GetOrdinal("CreatedDate"))
            };
        }
    }
}
