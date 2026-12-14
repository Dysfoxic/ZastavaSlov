"""Выбирает краткое толкование для пары «словарная форма + часть речи»."""

import argparse
import csv
import json
import re
import tomllib
from collections import Counter
from pathlib import Path
from urllib.parse import quote


ANALYSIS_POS = {
    "tower": "noun",
    "harvester": "noun",
    "adjective": "adj",
    "participle": "verb",
    "verb_spell": "verb",
    "gerund_spell": "verb",
}
POS_LABELS = {"noun": "Существительное", "adj": "Прилагательное", "verb": "Глагол"}
NON_DEFINITION_TAGS = {"form-of", "alt-of", "no-gloss", "empty-gloss"}
DISCOURAGED_TAGS = {"archaic", "obsolete", "dated", "dialectal", "regional", "figuratively"}
SOURCE_NAME = "Русский Викисловарь"
LICENSE_URL = "https://creativecommons.org/licenses/by-sa/4.0/"
WIKTIONARY_URL = "https://ru.wiktionary.org/wiki/"
REFERENCE_PREFIX = re.compile(
    r"^(?:см\.\s|форма(?:\s|$)|вариант\s+написания\b|(?:краткая|сравнительная)\s+форма\b|"
    r"(?:женск|мужск)\.\s+к\s|(?:наст|прош)\.\s+вр\.\s|"
    r"(?:им|вин|род|дат|твор|пр)\.\s*п\.|причастие\b.+\bот\s)", re.I,
)


def word_count(text):
    return len(re.findall(r"\b[\w]+(?:-[\w]+)*\b", text))


def needed_lexemes(game_words):
    return sorted({
        (analysis["lemma"], ANALYSIS_POS[analysis["type"]])
        for word in game_words["words"].values() for analysis in word["analyses"]
    })


def lexical_candidates(entries, pos):
    for entry in entries:
        if entry["pos"] != pos:
            continue
        for sense in entry["senses"]:
            tags = set(sense.get("tags", []))
            if tags & NON_DEFINITION_TAGS or sense.get("form_of") or sense.get("alt_of"):
                continue
            for gloss in sense.get("glosses", []):
                text = " ".join(gloss.split())
                if word_count(text) >= 1 and re.search("[а-яё]", text, re.I) and not REFERENCE_PREFIX.match(text):
                    discouraged = bool(tags & DISCOURAGED_TAGS) or text.startswith(("устар.", "обл.", "диал.", "перен."))
                    yield text, discouraged


def choose_definition(candidates, override, budget):
    if "text" in override:
        return override["text"], "adapted"
    if hint := override.get("contains"):
        matching = [candidate for candidate in candidates if hint.casefold() in candidate[0].casefold()]
        if not matching:
            raise ValueError(f"В источнике не найдено редакторское значение по фразе {hint!r}")
        candidates = matching
    acceptable = [candidate for candidate in candidates if word_count(candidate[0]) <= budget]
    if acceptable:
        text, _ = min(acceptable, key=lambda candidate: candidate[1])
        return text, "excerpt"
    return "", ""


def build_definitions(needed, cache, overrides):
    definitions = {}
    unfilled = []
    words_used_by_article = Counter()
    unused_overrides = set(overrides)
    for lemma, pos in needed:
        key = f"{lemma}:{pos}"
        override = overrides.get(key, {})
        unused_overrides.discard(key)
        article = override.get("article", lemma.lower())
        cached_path = cache / f"{article.upper()}.json"
        entries = json.loads(cached_path.read_text(encoding="utf-8")) if cached_path.exists() else []
        candidates = list(lexical_candidates(entries, override.get("source_pos", pos)))
        text, mode = choose_definition(candidates, override, 25 - words_used_by_article[article])
        if not text:
            unfilled.append({"lemma": lemma, "pos": pos, "candidates": [text for text, _ in candidates]})
            continue
        url = override.get("url", WIKTIONARY_URL + quote(article))
        record = {"text": text, "source_url": url, "mode": mode}
        if override.get("source_name"):
            record["source_name"] = override["source_name"]
            record["license_url"] = override["license_url"]
        if mode == "excerpt":
            words_used_by_article[article] += word_count(text)
        definitions.setdefault(lemma, {})[pos] = record
    if unused_overrides:
        raise ValueError(f"Лишние редакторские назначения: {sorted(unused_overrides)}")
    return {
        "schema_version": 1,
        "source": {"name": SOURCE_NAME, "license": "CC-BY-SA-4.0", "license_url": LICENSE_URL},
        "analysis_types": ANALYSIS_POS,
        "definitions": definitions,
    }, unfilled


def definition_for(analysis, data):
    """Возвращает толкование базовой формы для выбранного игрового разбора."""
    pos = data["analysis_types"][analysis["type"]]
    return data["definitions"].get(analysis["lemma"], {}).get(pos)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("words", type=Path)
    parser.add_argument("cache", type=Path)
    parser.add_argument("overrides", type=Path)
    parser.add_argument("output_json", type=Path)
    parser.add_argument("output_csv", type=Path)
    args = parser.parse_args()
    game_words = json.loads(args.words.read_text(encoding="utf-8"))
    needed = needed_lexemes(game_words)
    overrides = tomllib.loads(args.overrides.read_text(encoding="utf-8"))
    data, unfilled = build_definitions(needed, args.cache, overrides)
    covered_forms = sum(
        all(definition_for(analysis, data) for analysis in form["analyses"])
        for form in game_words["words"].values()
    )
    print(json.dumps({
        "needed": len(needed), "covered": len(needed) - len(unfilled),
        "forms_fully_covered": covered_forms, "unfilled": unfilled,
    }, ensure_ascii=False, indent=2))
    if unfilled:
        raise SystemExit(1)

    args.output_json.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    with args.output_csv.open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.writer(stream, delimiter=";")
        writer.writerow(["Начальная форма", "Часть речи", "Определение", "Источник", "Статья", "Тип текста"])
        for lemma, by_pos in data["definitions"].items():
            for pos, record in by_pos.items():
                writer.writerow([
                    lemma, POS_LABELS[pos], record["text"], record.get("source_name", SOURCE_NAME),
                    record["source_url"], "Адаптация" if record["mode"] == "adapted" else "Выдержка",
                ])


if __name__ == "__main__":
    main()
