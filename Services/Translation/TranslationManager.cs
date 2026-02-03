using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace TransLearn.Services.Translation
{
    /// <summary>
    /// 번역 API 통합 관리자
    /// DeepL → Gemini → Google Translate 순으로 Fallback
    /// </summary>
    public class TranslationManager
    {
        private readonly Dictionary<string, ITranslationAPI> _apiClients;
        private readonly Data.DAO.UserSettingsDAO _settingsDAO;
        private string _preferredAPI;

        public TranslationManager()
        {
            _settingsDAO = new Data.DAO.UserSettingsDAO();
            _apiClients = new Dictionary<string, ITranslationAPI>();

            InitializeAPIs();
        }

        /// <summary>
        /// 번역 API 클라이언트 초기화
        /// </summary>
        private async void InitializeAPIs()
        {
            try
            {
                // DeepL
                string deepLKey = await _settingsDAO.GetValueAsync("DeepLApiKey");
                if (!string.IsNullOrEmpty(deepLKey))
                {
                    _apiClients["DEEPL"] = new DeepLTranslationAPI(deepLKey);
                    Console.WriteLine("[Translation] DeepL API 로드 완료");
                }

                // Gemini
                string geminiKey = await _settingsDAO.GetValueAsync("GeminiApiKey");
                if (!string.IsNullOrEmpty(geminiKey))
                {
                    _apiClients["GEMINI"] = new GeminiTranslationAPI(geminiKey);
                    Console.WriteLine("[Translation] Gemini API 로드 완료");
                }

                // Google Translate (무료, Fallback용)
                _apiClients["GOOGLE"] = new GoogleTranslateAPI();
                Console.WriteLine("[Translation] Google Translate API 로드 완료");

                // 기본 API 설정
                _preferredAPI = await _settingsDAO.GetValueAsync("TranslationAPI") ?? "DEEPL";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Translation] API 초기화 실패: {ex.Message}");
            }
        }

        /// <summary>
        /// 텍스트 번역 (Fallback 포함)
        /// </summary>
        public async Task<TranslationResult> TranslateAsync(
            string text, 
            string sourceLang = "AUTO", 
            string targetLang = "KO")
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return new TranslationResult
                {
                    OriginalText = text,
                    TranslatedText = "",
                    Success = false,
                    ErrorMessage = "입력 텍스트가 비어있습니다."
                };
            }

            // 1차 시도: 선호 API
            var result = await TryTranslateAsync(_preferredAPI, text, sourceLang, targetLang);
            if (result.Success)
            {
                result.UsedAPI = _preferredAPI;
                return result;
            }

            Console.WriteLine($"[Translation] {_preferredAPI} 실패, Fallback 시작...");

            // 2차 시도: 다른 API들
            var fallbackAPIs = GetFallbackAPIs(_preferredAPI);
            foreach (var apiName in fallbackAPIs)
            {
                result = await TryTranslateAsync(apiName, text, sourceLang, targetLang);
                if (result.Success)
                {
                    result.UsedAPI = apiName;
                    Console.WriteLine($"[Translation] {apiName}으로 Fallback 성공");
                    return result;
                }
            }

            // 모든 API 실패
            return new TranslationResult
            {
                OriginalText = text,
                TranslatedText = text, // 원본 반환
                Success = false,
                ErrorMessage = "모든 번역 API 실패",
                UsedAPI = "NONE"
            };
        }

        /// <summary>
        /// 특정 API로 번역 시도
        /// </summary>
        private async Task<TranslationResult> TryTranslateAsync(
            string apiName, 
            string text, 
            string sourceLang, 
            string targetLang)
        {
            try
            {
                if (!_apiClients.ContainsKey(apiName))
                {
                    return new TranslationResult
                    {
                        Success = false,
                        ErrorMessage = $"{apiName} API가 로드되지 않았습니다."
                    };
                }

                var api = _apiClients[apiName];
                if (!api.IsAvailable())
                {
                    return new TranslationResult
                    {
                        Success = false,
                        ErrorMessage = $"{apiName} API를 사용할 수 없습니다."
                    };
                }

                return await api.TranslateAsync(text, sourceLang, targetLang);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Translation] {apiName} 오류: {ex.Message}");
                return new TranslationResult
                {
                    Success = false,
                    ErrorMessage = ex.Message
                };
            }
        }

        /// <summary>
        /// Fallback API 순서 결정
        /// </summary>
        private List<string> GetFallbackAPIs(string excludeAPI)
        {
            var allAPIs = new List<string> { "DEEPL", "GEMINI", "GOOGLE" };
            allAPIs.Remove(excludeAPI);
            return allAPIs;
        }

        /// <summary>
        /// 언어 자동 감지
        /// </summary>
        public async Task<string> DetectLanguageAsync(string text)
        {
            // 우선순위: DeepL → Gemini → Google
            foreach (var apiName in new[] { "DEEPL", "GEMINI", "GOOGLE" })
            {
                if (_apiClients.ContainsKey(apiName) && _apiClients[apiName].IsAvailable())
                {
                    try
                    {
                        return await _apiClients[apiName].DetectLanguageAsync(text);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[Translation] {apiName} 언어 감지 실패: {ex.Message}");
                    }
                }
            }

            return "AUTO"; // 기본값
        }

        /// <summary>
        /// 기본 번역 API 변경
        /// </summary>
        public async Task SetPreferredAPIAsync(string apiName)
        {
            if (_apiClients.ContainsKey(apiName))
            {
                _preferredAPI = apiName;
                await _settingsDAO.SetValueAsync("TranslationAPI", apiName);
                Console.WriteLine($"[Translation] 기본 API 변경: {apiName}");
            }
        }
    }

    #region Translation API Interfaces and Implementations

    /// <summary>
    /// 번역 API 인터페이스
    /// </summary>
    public interface ITranslationAPI
    {
        Task<TranslationResult> TranslateAsync(string text, string sourceLang, string targetLang);
        Task<string> DetectLanguageAsync(string text);
        bool IsAvailable();
    }

    /// <summary>
    /// DeepL API 구현
    /// </summary>
    public class DeepLTranslationAPI : ITranslationAPI
    {
        private readonly HttpClient _httpClient;
        private readonly string _apiKey;
        private const string API_URL = "https://api-free.deepl.com/v2/translate";

        public DeepLTranslationAPI(string apiKey)
        {
            _apiKey = apiKey;
            _httpClient = new HttpClient();
        }

        public async Task<TranslationResult> TranslateAsync(string text, string sourceLang, string targetLang)
        {
            try
            {
                var formData = new Dictionary<string, string>
                {
                    { "auth_key", _apiKey },
                    { "text", text },
                    { "target_lang", ConvertToDeepLLanguageCode(targetLang) }
                };

                if (sourceLang != "AUTO")
                {
                    formData["source_lang"] = ConvertToDeepLLanguageCode(sourceLang);
                }

                var content = new FormUrlEncodedContent(formData);
                var response = await _httpClient.PostAsync(API_URL, content);
                var json = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    return new TranslationResult
                    {
                        Success = false,
                        ErrorMessage = $"DeepL API 오류: {response.StatusCode}"
                    };
                }

                var result = JsonSerializer.Deserialize<DeepLResponse>(json);
                
                return new TranslationResult
                {
                    OriginalText = text,
                    TranslatedText = result.translations[0].text,
                    DetectedSourceLanguage = result.translations[0].detected_source_language,
                    Success = true
                };
            }
            catch (Exception ex)
            {
                return new TranslationResult
                {
                    Success = false,
                    ErrorMessage = $"DeepL 번역 실패: {ex.Message}"
                };
            }
        }

        public async Task<string> DetectLanguageAsync(string text)
        {
            var result = await TranslateAsync(text, "AUTO", "EN");
            return result.DetectedSourceLanguage ?? "AUTO";
        }

        public bool IsAvailable() => !string.IsNullOrEmpty(_apiKey);

        private string ConvertToDeepLLanguageCode(string code)
        {
            var mapping = new Dictionary<string, string>
            {
                { "KO", "KO" },
                { "EN", "EN" },
                { "JA", "JA" },
                { "ZH", "ZH" },
                { "ES", "ES" },
                { "FR", "FR" },
                { "DE", "DE" }
            };
            return mapping.ContainsKey(code.ToUpper()) ? mapping[code.ToUpper()] : code;
        }

        private class DeepLResponse
        {
            public Translation[] translations { get; set; }
        }

        private class Translation
        {
            public string detected_source_language { get; set; }
            public string text { get; set; }
        }
    }

    /// <summary>
    /// Gemini API 구현
    /// </summary>
    public class GeminiTranslationAPI : ITranslationAPI
    {
        private readonly HttpClient _httpClient;
        private readonly string _apiKey;
        private const string API_URL = "https://generativelanguage.googleapis.com/v1beta/models/gemini-pro:generateContent";

        public GeminiTranslationAPI(string apiKey)
        {
            _apiKey = apiKey;
            _httpClient = new HttpClient();
        }

        public async Task<TranslationResult> TranslateAsync(string text, string sourceLang, string targetLang)
        {
            try
            {
                string targetLanguageName = GetLanguageName(targetLang);
                string prompt = $"Translate the following text to {targetLanguageName}. Only output the translation, nothing else:\n\n{text}";

                var requestBody = new
                {
                    contents = new[]
                    {
                        new
                        {
                            parts = new[]
                            {
                                new { text = prompt }
                            }
                        }
                    }
                };

                var json = JsonSerializer.Serialize(requestBody);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await _httpClient.PostAsync($"{API_URL}?key={_apiKey}", content);
                var responseJson = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    return new TranslationResult
                    {
                        Success = false,
                        ErrorMessage = $"Gemini API 오류: {response.StatusCode}"
                    };
                }

                var result = JsonSerializer.Deserialize<GeminiResponse>(responseJson);
                string translatedText = result.candidates[0].content.parts[0].text.Trim();

                return new TranslationResult
                {
                    OriginalText = text,
                    TranslatedText = translatedText,
                    Success = true
                };
            }
            catch (Exception ex)
            {
                return new TranslationResult
                {
                    Success = false,
                    ErrorMessage = $"Gemini 번역 실패: {ex.Message}"
                };
            }
        }

        public async Task<string> DetectLanguageAsync(string text)
        {
            // Gemini로 언어 감지
            string prompt = $"What language is this text? Reply with only the ISO 639-1 code (e.g., EN, KO, JA):\n\n{text}";
            
            var requestBody = new
            {
                contents = new[]
                {
                    new { parts = new[] { new { text = prompt } } }
                }
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            try
            {
                var response = await _httpClient.PostAsync($"{API_URL}?key={_apiKey}", content);
                var responseJson = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<GeminiResponse>(responseJson);
                
                return result.candidates[0].content.parts[0].text.Trim().ToUpper();
            }
            catch
            {
                return "AUTO";
            }
        }

        public bool IsAvailable() => !string.IsNullOrEmpty(_apiKey);

        private string GetLanguageName(string code)
        {
            var mapping = new Dictionary<string, string>
            {
                { "KO", "Korean" },
                { "EN", "English" },
                { "JA", "Japanese" },
                { "ZH", "Chinese" },
                { "ES", "Spanish" },
                { "FR", "French" },
                { "DE", "German" }
            };
            return mapping.ContainsKey(code.ToUpper()) ? mapping[code.ToUpper()] : "English";
        }

        private class GeminiResponse
        {
            public Candidate[] candidates { get; set; }
        }

        private class Candidate
        {
            public Content content { get; set; }
        }

        private class Content
        {
            public Part[] parts { get; set; }
        }

        private class Part
        {
            public string text { get; set; }
        }
    }

    /// <summary>
    /// Google Translate API 구현 (무료, Fallback용)
    /// </summary>
    public class GoogleTranslateAPI : ITranslationAPI
    {
        private readonly HttpClient _httpClient;
        private const string API_URL = "https://translate.googleapis.com/translate_a/single";

        public GoogleTranslateAPI()
        {
            _httpClient = new HttpClient();
            _httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0");
        }

        public async Task<TranslationResult> TranslateAsync(string text, string sourceLang, string targetLang)
        {
            try
            {
                string source = sourceLang == "AUTO" ? "auto" : sourceLang.ToLower();
                string target = targetLang.ToLower();

                string url = $"{API_URL}?client=gtx&sl={source}&tl={target}&dt=t&q={Uri.EscapeDataString(text)}";
                
                var response = await _httpClient.GetAsync(url);
                var json = await response.Content.ReadAsStringAsync();

                // JSON 파싱 (간단한 구현)
                string translatedText = ExtractTranslation(json);

                return new TranslationResult
                {
                    OriginalText = text,
                    TranslatedText = translatedText,
                    Success = !string.IsNullOrEmpty(translatedText)
                };
            }
            catch (Exception ex)
            {
                return new TranslationResult
                {
                    Success = false,
                    ErrorMessage = $"Google Translate 실패: {ex.Message}"
                };
            }
        }

        public async Task<string> DetectLanguageAsync(string text)
        {
            var result = await TranslateAsync(text, "auto", "en");
            return result.DetectedSourceLanguage ?? "AUTO";
        }

        public bool IsAvailable() => true; // 무료 API

        private string ExtractTranslation(string json)
        {
            try
            {
                // Google Translate 응답 형식: [[["번역결과","원문",...]]]
                int start = json.IndexOf("\"") + 1;
                int end = json.IndexOf("\"", start);
                return json.Substring(start, end - start);
            }
            catch
            {
                return "";
            }
        }
    }

    #endregion

    #region Translation Result Model

    /// <summary>
    /// 번역 결과 데이터 클래스
    /// </summary>
    public class TranslationResult
    {
        public string OriginalText { get; set; }
        public string TranslatedText { get; set; }
        public string DetectedSourceLanguage { get; set; }
        public bool Success { get; set; }
        public string ErrorMessage { get; set; }
        public string UsedAPI { get; set; }
        public DateTime TranslationTime { get; set; } = DateTime.Now;
    }

    #endregion
}
