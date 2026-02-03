#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
analyzer.py - TransLearn NLP Analysis Module
Purpose: spaCy 기반 지능형 단어 추출 및 난이도 분석
Author: TransLearn Team
Version: 1.0
"""

import json
import sys
import spacy
from typing import List, Dict, Any

# spaCy 모델 로드 (설치 필요: python -m spacy download en_core_web_sm)
try:
    nlp = spacy.load("en_core_web_sm")
except OSError:
    print(json.dumps({"error": "spaCy model not found. Run: python -m spacy download en_core_web_sm"}))
    sys.exit(1)

# 학습 제외 품사
EXCLUDED_POS = {"PUNCT", "SYM", "SPACE", "X"}

# 학습 제외 단어 (불용어 + 일반 단어)
STOPWORDS = nlp.Defaults.stop_words

# 난이도 레벨 매핑 (단어 길이 기반 간단한 휴리스틱)
def estimate_difficulty(word: str, pos: str) -> str:
    """
    단어 난이도 추정 (CEFR 레벨: A1, A2, B1, B2, C1, C2)
    실제로는 외부 단어 빈도 DB를 사용해야 하지만, 여기서는 간단한 휴리스틱 사용
    """
    length = len(word)
    
    # 매우 간단한 단어 (the, is, a, I 등)
    if length <= 3 and word.lower() in {"the", "is", "a", "an", "to", "of", "in", "for", "and", "or", "but", "i", "you", "he", "she", "it", "we", "they"}:
        return "A1"
    
    # 짧은 단어
    if length <= 4:
        return "A1"
    elif length <= 6:
        return "A2"
    elif length <= 8:
        return "B1"
    elif length <= 10:
        return "B2"
    elif length <= 12:
        return "C1"
    else:
        return "C2"


def is_proper_noun(token) -> bool:
    """고유 명사 확인"""
    return token.pos_ == "PROPN"


def is_valid_word(token) -> bool:
    """학습 가능한 단어인지 검증"""
    # 1. 불용어 제외
    if token.text.lower() in STOPWORDS:
        return False
    
    # 2. 제외 품사
    if token.pos_ in EXCLUDED_POS:
        return False
    
    # 3. 고유 명사 제외
    if is_proper_noun(token):
        return False
    
    # 4. 숫자만 포함된 단어 제외
    if token.text.isdigit():
        return False
    
    # 5. 너무 짧은 단어 제외 (1글자)
    if len(token.text) <= 1:
        return False
    
    # 6. 특수문자만 포함된 단어 제외
    if not any(c.isalpha() for c in token.text):
        return False
    
    return True


def analyze_text(text: str) -> List[Dict[str, Any]]:
    """
    텍스트 분석하여 학습 가능한 단어 추출
    
    Args:
        text: 분석할 텍스트
    
    Returns:
        List of dictionaries with keys: word, pos, difficulty
    """
    doc = nlp(text)
    extracted_words = []
    seen_lemmas = set()  # 중복 제거용
    
    for token in doc:
        if not is_valid_word(token):
            continue
        
        # 원형(Lemma) 추출
        lemma = token.lemma_.lower()
        
        # 중복 제거
        if lemma in seen_lemmas:
            continue
        
        seen_lemmas.add(lemma)
        
        # 단어 정보 추출
        word_info = {
            "word": lemma,
            "pos": token.pos_,
            "difficulty": estimate_difficulty(lemma, token.pos_)
        }
        
        extracted_words.append(word_info)
    
    return extracted_words


def main():
    """
    메인 함수 - 커맨드 라인에서 JSON 입력 받아 처리
    
    Usage:
        python analyzer.py '{"text": "I love programming and machine learning."}'
    
    Output (JSON):
        {
            "success": true,
            "words": [
                {"word": "love", "pos": "VERB", "difficulty": "A2"},
                {"word": "programming", "pos": "NOUN", "difficulty": "B2"},
                ...
            ]
        }
    """
    try:
        # 커맨드 라인에서 JSON 입력 받기
        if len(sys.argv) < 2:
            result = {
                "success": False,
                "error": "No input provided. Usage: python analyzer.py '{\"text\": \"your text here\"}'"
            }
            print(json.dumps(result, ensure_ascii=False))
            sys.exit(1)
        
        # JSON 파싱
        input_json = sys.argv[1]
        input_data = json.loads(input_json)
        
        if "text" not in input_data:
            result = {
                "success": False,
                "error": "Missing 'text' field in input JSON"
            }
            print(json.dumps(result, ensure_ascii=False))
            sys.exit(1)
        
        text = input_data["text"]
        
        # 텍스트 분석
        words = analyze_text(text)
        
        # 결과 출력 (JSON)
        result = {
            "success": True,
            "words": words,
            "total_count": len(words)
        }
        
        print(json.dumps(result, ensure_ascii=False))
    
    except json.JSONDecodeError as e:
        result = {
            "success": False,
            "error": f"Invalid JSON: {str(e)}"
        }
        print(json.dumps(result, ensure_ascii=False))
        sys.exit(1)
    
    except Exception as e:
        result = {
            "success": False,
            "error": str(e)
        }
        print(json.dumps(result, ensure_ascii=False))
        sys.exit(1)


if __name__ == "__main__":
    main()
