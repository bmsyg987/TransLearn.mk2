using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace TransLearn.Services
{
    /// <summary>
    /// 실행 중인 응용프로그램을 감지하고 캡처 대상을 관리하는 서비스
    /// </summary>
    public class ApplicationMonitorService
    {
        #region Win32 API Imports

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

        [DllImport("user32.dll")]
        private static extern int GetWindowTextLength(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;

            public int Width => Right - Left;
            public int Height => Bottom - Top;
        }

        #endregion

        private readonly Data.DAO.ApplicationFilterDAO _filterDAO;
        private Dictionary<string, Data.Models.ApplicationFilter> _cachedFilters;
        private DateTime _lastCacheUpdate;
        private readonly TimeSpan _cacheExpiration = TimeSpan.FromMinutes(5);

        public ApplicationMonitorService()
        {
            _filterDAO = new Data.DAO.ApplicationFilterDAO();
            _cachedFilters = new Dictionary<string, Data.Models.ApplicationFilter>();
            _lastCacheUpdate = DateTime.MinValue;
        }

        /// <summary>
        /// 현재 포커스된 창 정보 가져오기
        /// </summary>
        public ApplicationInfo GetForegroundApplication()
        {
            IntPtr hWnd = GetForegroundWindow();
            
            if (hWnd == IntPtr.Zero)
                return null;

            // 윈도우가 보이는지 확인
            if (!IsWindowVisible(hWnd))
                return null;

            // 프로세스 ID 가져오기
            uint processId;
            GetWindowThreadProcessId(hWnd, out processId);

            try
            {
                Process process = Process.GetProcessById((int)processId);
                
                // 윈도우 제목 가져오기
                int length = GetWindowTextLength(hWnd);
                StringBuilder windowTitle = new StringBuilder(length + 1);
                GetWindowText(hWnd, windowTitle, windowTitle.Capacity);

                // 윈도우 영역 가져오기
                GetWindowRect(hWnd, out RECT rect);

                return new ApplicationInfo
                {
                    ProcessName = process.ProcessName + ".exe",
                    WindowTitle = windowTitle.ToString(),
                    ProcessId = processId,
                    WindowHandle = hWnd,
                    WindowRect = rect,
                    MainModule = process.MainModule?.FileName
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Monitor] 프로세스 정보 가져오기 실패 (PID: {processId}): {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 특정 응용프로그램이 캡처 대상인지 확인
        /// </summary>
        public async Task<bool> IsCaptureTargetAsync(string processName, Data.Models.CaptureMode requiredMode)
        {
            await RefreshCacheIfNeededAsync();

            // 캐시에서 확인
            if (_cachedFilters.TryGetValue(processName, out var filter))
            {
                if (!filter.IsEnabled)
                    return false;

                return filter.CaptureMode == Data.Models.CaptureMode.BOTH || 
                       filter.CaptureMode == requiredMode;
            }

            // 캐시에 없으면 자동 등록 후 캡처 활성화
            var newFilter = await _filterDAO.AutoRegisterApplicationAsync(processName);
            _cachedFilters[processName] = newFilter;

            return newFilter.IsEnabled && 
                   (newFilter.CaptureMode == Data.Models.CaptureMode.BOTH || 
                    newFilter.CaptureMode == requiredMode);
        }

        /// <summary>
        /// 특정 응용프로그램의 캡처 설정 가져오기
        /// </summary>
        public async Task<Data.Models.ApplicationFilter> GetFilterAsync(string processName)
        {
            await RefreshCacheIfNeededAsync();

            if (_cachedFilters.TryGetValue(processName, out var filter))
                return filter;

            // 없으면 자동 등록
            var newFilter = await _filterDAO.AutoRegisterApplicationAsync(processName);
            _cachedFilters[processName] = newFilter;
            return newFilter;
        }

        /// <summary>
        /// 실행 중인 모든 응용프로그램 스캔
        /// </summary>
        public List<ApplicationInfo> ScanRunningApplications()
        {
            var applications = new List<ApplicationInfo>();
            var processedIds = new HashSet<uint>();

            try
            {
                var processes = Process.GetProcesses()
                    .Where(p => p.MainWindowHandle != IntPtr.Zero)
                    .ToList();

                foreach (var process in processes)
                {
                    try
                    {
                        if (processedIds.Contains((uint)process.Id))
                            continue;

                        processedIds.Add((uint)process.Id);

                        // 윈도우 제목 가져오기
                        int length = GetWindowTextLength(process.MainWindowHandle);
                        if (length == 0)
                            continue;

                        StringBuilder windowTitle = new StringBuilder(length + 1);
                        GetWindowText(process.MainWindowHandle, windowTitle, windowTitle.Capacity);

                        // 윈도우 영역 가져오기
                        GetWindowRect(process.MainWindowHandle, out RECT rect);

                        applications.Add(new ApplicationInfo
                        {
                            ProcessName = process.ProcessName + ".exe",
                            WindowTitle = windowTitle.ToString(),
                            ProcessId = (uint)process.Id,
                            WindowHandle = process.MainWindowHandle,
                            WindowRect = rect,
                            MainModule = process.MainModule?.FileName
                        });
                    }
                    catch (Exception ex)
                    {
                        // 권한 없는 프로세스는 건너뛰기
                        Console.WriteLine($"[Monitor] 프로세스 접근 실패: {process.ProcessName} - {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Monitor] 응용프로그램 스캔 실패: {ex.Message}");
            }

            return applications;
        }

        /// <summary>
        /// 특정 응용프로그램이 실행 중인지 확인
        /// </summary>
        public bool IsApplicationRunning(string processName)
        {
            try
            {
                return Process.GetProcessesByName(processName.Replace(".exe", "")).Length > 0;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 캐시 갱신 (필요 시)
        /// </summary>
        private async Task RefreshCacheIfNeededAsync()
        {
            if (DateTime.Now - _lastCacheUpdate > _cacheExpiration)
            {
                await RefreshCacheAsync();
            }
        }

        /// <summary>
        /// 필터 캐시 강제 갱신
        /// </summary>
        public async Task RefreshCacheAsync()
        {
            var filters = await _filterDAO.GetAllAsync();
            _cachedFilters = filters.ToDictionary(f => f.ApplicationName);
            _lastCacheUpdate = DateTime.Now;
            Console.WriteLine($"[Monitor] 필터 캐시 갱신 완료: {_cachedFilters.Count}개 항목");
        }

        /// <summary>
        /// 응용프로그램 캡처 활성화/비활성화
        /// </summary>
        public async Task SetCaptureEnabledAsync(string processName, bool enabled)
        {
            await _filterDAO.ToggleEnabledAsync(processName);
            await RefreshCacheAsync();
        }

        /// <summary>
        /// 응용프로그램 캡처 모드 변경
        /// </summary>
        public async Task SetCaptureModeAsync(string processName, Data.Models.CaptureMode mode)
        {
            var filter = await _filterDAO.GetByApplicationNameAsync(processName);
            if (filter != null)
            {
                filter.CaptureMode = mode;
                await _filterDAO.UpsertAsync(filter);
                await RefreshCacheAsync();
            }
        }

        /// <summary>
        /// 응용프로그램 우선순위 변경
        /// </summary>
        public async Task SetPriorityAsync(string processName, int priority)
        {
            var filter = await _filterDAO.GetByApplicationNameAsync(processName);
            if (filter != null)
            {
                filter.Priority = Math.Clamp(priority, 1, 10);
                await _filterDAO.UpsertAsync(filter);
                await RefreshCacheAsync();
            }
        }
    }

    /// <summary>
    /// 응용프로그램 정보 데이터 클래스
    /// </summary>
    public class ApplicationInfo
    {
        public string ProcessName { get; set; }
        public string WindowTitle { get; set; }
        public uint ProcessId { get; set; }
        public IntPtr WindowHandle { get; set; }
        public ApplicationMonitorService.RECT WindowRect { get; set; }
        public string MainModule { get; set; }

        public override string ToString()
        {
            return $"{ProcessName} - {WindowTitle} (PID: {ProcessId})";
        }
    }
}
