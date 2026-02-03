-- =============================================
-- TransLearn Database Schema (UPDATED v1.1)
-- SQLite 3.x Compatible
-- Purpose: 실시간 번역 데이터 저장 및 Context-Anchored Learning
-- NEW: ScreenshotPath, AudioFilePath 추가
-- =============================================

-- =============================================
-- Table 1: RawTranslationData (UPDATED)
-- Purpose: 모든 번역 원본 데이터 + 컨텍스트 미디어 파일 경로
-- =============================================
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
    CreatedDate DATE DEFAULT (date('now')),
    -- NEW: Context Media Files
    ScreenshotPath TEXT,           -- 캡처 순간의 스크린샷 경로
    AudioFilePath TEXT             -- 오디오 소스의 파일 경로
);

-- RawTranslationData 인덱스
CREATE INDEX IF NOT EXISTS idx_raw_timestamp ON RawTranslationData(Timestamp);
CREATE INDEX IF NOT EXISTS idx_raw_mediatype ON RawTranslationData(MediaType);
CREATE INDEX IF NOT EXISTS idx_raw_app ON RawTranslationData(ApplicationName);
CREATE INDEX IF NOT EXISTS idx_raw_processed ON RawTranslationData(ProcessedForLearning);
CREATE INDEX IF NOT EXISTS idx_raw_date ON RawTranslationData(CreatedDate);

-- =============================================
-- Table 2: LearnVocabulary
-- =============================================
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

CREATE INDEX IF NOT EXISTS idx_vocab_frequency ON LearnVocabulary(Frequency DESC);
CREATE INDEX IF NOT EXISTS idx_vocab_difficulty ON LearnVocabulary(DifficultyLevel);
CREATE INDEX IF NOT EXISTS idx_vocab_mastery ON LearnVocabulary(MasteryLevel);

-- =============================================
-- Table 3: LearnSentences
-- =============================================
CREATE TABLE IF NOT EXISTS LearnSentences (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    OriginalSentence TEXT NOT NULL UNIQUE,
    TranslatedSentence TEXT NOT NULL,
    GrammarScore REAL,
    Complexity TEXT,
    ContainsVocabIds TEXT,
    UsageCount INTEGER DEFAULT 0,
    CreatedDate DATETIME DEFAULT CURRENT_TIMESTAMP,
    SourceRawId INTEGER,
    FOREIGN KEY (SourceRawId) REFERENCES RawTranslationData(Id)
);

CREATE INDEX IF NOT EXISTS idx_sentence_grammar ON LearnSentences(GrammarScore DESC);
CREATE INDEX IF NOT EXISTS idx_sentence_complexity ON LearnSentences(Complexity);

-- =============================================
-- Table 4: LearningProgress
-- =============================================
CREATE TABLE IF NOT EXISTS LearningProgress (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    VocabId INTEGER NOT NULL,
    QuizDate DATETIME DEFAULT CURRENT_TIMESTAMP,
    IsCorrect INTEGER NOT NULL,
    ResponseTime INTEGER,
    QuizType TEXT,
    FOREIGN KEY (VocabId) REFERENCES LearnVocabulary(Id)
);

CREATE INDEX IF NOT EXISTS idx_progress_vocab ON LearningProgress(VocabId);
CREATE INDEX IF NOT EXISTS idx_progress_date ON LearningProgress(QuizDate);

-- =============================================
-- Table 5: ApplicationFilters
-- =============================================
CREATE TABLE IF NOT EXISTS ApplicationFilters (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ApplicationName TEXT NOT NULL UNIQUE,
    DisplayName TEXT,
    IsEnabled INTEGER DEFAULT 1,
    CaptureMode TEXT DEFAULT 'BOTH',
    Priority INTEGER DEFAULT 5,
    SourceLanguage TEXT,
    LastCaptured DATETIME,
    CreatedDate DATETIME DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_app_enabled ON ApplicationFilters(IsEnabled);
CREATE INDEX IF NOT EXISTS idx_app_priority ON ApplicationFilters(Priority DESC);

-- =============================================
-- Table 6: UserSettings
-- =============================================
CREATE TABLE IF NOT EXISTS UserSettings (
    Key TEXT PRIMARY KEY,
    Value TEXT NOT NULL,
    DataType TEXT DEFAULT 'STRING',
    Category TEXT,
    Description TEXT,
    UpdatedDate DATETIME DEFAULT CURRENT_TIMESTAMP
);

-- 기본 설정
INSERT OR IGNORE INTO UserSettings (Key, Value, DataType, Category, Description) VALUES
('DefaultSourceLanguage', 'AUTO', 'STRING', 'TRANSLATION', '기본 원문 언어'),
('DefaultTargetLanguage', 'KO', 'STRING', 'TRANSLATION', '기본 번역 대상 언어'),
('TranslationAPI', 'DEEPL', 'STRING', 'TRANSLATION', '사용할 번역 API'),
('DeepLApiKey', '', 'STRING', 'TRANSLATION', 'DeepL API 키'),
('GeminiApiKey', '', 'STRING', 'TRANSLATION', 'Gemini API 키'),
('AzureSTTKey', '', 'STRING', 'AUDIO', 'Azure STT API 키'),
('AzureSTTRegion', 'eastus', 'STRING', 'AUDIO', 'Azure STT 리전'),
('OverlayFontSize', '16', 'INTEGER', 'UI', '오버레이 폰트 크기'),
('OverlayOpacity', '0.9', 'STRING', 'UI', '오버레이 투명도'),
('EnableLearningMode', 'true', 'BOOLEAN', 'LEARNING', '학습 모드 활성화'),
('MinFrequencyForLearning', '3', 'INTEGER', 'LEARNING', '최소 출현 빈도'),
('OCRConfidenceThreshold', '0.7', 'STRING', 'OCR', 'OCR 최소 신뢰도'),
('STTConfidenceThreshold', '0.6', 'STRING', 'AUDIO', 'STT 최소 신뢰도'),
('OCRCaptureInterval', '1000', 'INTEGER', 'OCR', 'OCR 캡처 간격 (ms)'),
('AudioBufferDuration', '2000', 'INTEGER', 'AUDIO', '오디오 버퍼 시간 (ms)'),
('MediaStoragePath', '', 'STRING', 'GENERAL', '미디어 파일 저장 경로');

-- =============================================
-- Views
-- =============================================
CREATE VIEW IF NOT EXISTS vw_RecentTranslations AS
SELECT 
    Id, Timestamp, SourceText, TranslatedText, MediaType,
    ApplicationName, WindowTitle, ConfidenceScore,
    ScreenshotPath, AudioFilePath
FROM RawTranslationData
WHERE CreatedDate >= date('now', '-7 days')
ORDER BY Timestamp DESC;

CREATE VIEW IF NOT EXISTS vw_RecommendedVocabulary AS
SELECT 
    lv.Id, lv.OriginalWord, lv.TranslatedWord, lv.PartOfSpeech,
    lv.Frequency, lv.DifficultyLevel, lv.MasteryLevel,
    ls.OriginalSentence AS ContextSentence
FROM LearnVocabulary lv
LEFT JOIN LearnSentences ls ON lv.ContextSentenceId = ls.Id
WHERE lv.Frequency >= 3 AND lv.MasteryLevel < 3
ORDER BY lv.Frequency DESC, lv.MasteryLevel ASC
LIMIT 50;

-- =============================================
-- Triggers
-- =============================================
CREATE TRIGGER IF NOT EXISTS trg_UpdateVocabLastSeen
AFTER INSERT ON LearningProgress
BEGIN
    UPDATE LearnVocabulary
    SET LastSeen = CURRENT_TIMESTAMP
    WHERE Id = NEW.VocabId;
END;

CREATE TRIGGER IF NOT EXISTS trg_UpdateMasteryLevel
AFTER INSERT ON LearningProgress
BEGIN
    UPDATE LearnVocabulary
    SET MasteryLevel = (
        SELECT CAST((SUM(CASE WHEN IsCorrect = 1 THEN 1 ELSE 0 END) * 5.0 / COUNT(*)) AS INTEGER)
        FROM LearningProgress
        WHERE VocabId = NEW.VocabId
    )
    WHERE Id = NEW.VocabId;
END;

-- =============================================
-- Schema Version
-- =============================================
CREATE TABLE IF NOT EXISTS SchemaVersion (
    Version TEXT PRIMARY KEY,
    AppliedDate DATETIME DEFAULT CURRENT_TIMESTAMP,
    Description TEXT
);

INSERT OR IGNORE INTO SchemaVersion (Version, Description) VALUES 
('1.0.0', 'Initial schema'),
('1.1.0', 'Added ScreenshotPath and AudioFilePath');
