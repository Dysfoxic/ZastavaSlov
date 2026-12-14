"""Сохраняет только нужные словарные толкования в рабочий кэш."""

import argparse
import json
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from urllib.error import HTTPError, URLError
from urllib.parse import quote
from urllib.request import Request, urlopen


def load_entry(lemma, directory):
    cache_path = directory / (lemma + ".json")
    if cache_path.exists():
        return "cached"
    url = f"https://api.wiktapi.dev/v1/ru/word/{quote(lemma.lower())}/definitions?lang=ru"
    request = Request(url, headers={"User-Agent": "ZastavaSlovDictionary/0.8", "Accept": "application/json"})
    for attempt in range(3):
        try:
            with urlopen(request, timeout=12) as response:
                body = json.load(response)
            definitions = [
                {"pos": entry["pos"], "senses": [
                    {key: sense[key] for key in ("glosses", "tags", "form_of", "alt_of") if key in sense}
                    for sense in entry["senses"]
                ]}
                for entry in body["definitions"] if entry["lang_code"] == "ru"
            ]
            cache_path.write_text(json.dumps(definitions, ensure_ascii=False), encoding="utf-8")
            return "loaded"
        except HTTPError as exc:
            if exc.code == 404:
                cache_path.write_text("[]", encoding="utf-8")
                return "missing"
            if exc.code == 429:
                retry_after = exc.headers.get("Retry-After", "10")
                time.sleep(min(60, int(retry_after)) if retry_after.isdigit() else 10)
            elif exc.code >= 500:
                time.sleep(2**attempt)
            else:
                return f"error:{exc.code}"
        except (URLError, TimeoutError):
            time.sleep(2**attempt)
    return "error:network"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("words", type=Path)
    parser.add_argument("cache", type=Path)
    args = parser.parse_args()
    words = json.loads(args.words.read_text(encoding="utf-8"))["words"]
    lemmas = sorted({analysis["lemma"] for item in words.values() for analysis in item["analyses"]})
    args.cache.mkdir(parents=True, exist_ok=True)
    with ThreadPoolExecutor(max_workers=4) as executor:
        results = executor.map(lambda lemma: load_entry(lemma, args.cache), lemmas)
        errors = []
        for index, (lemma, result) in enumerate(zip(lemmas, results), start=1):
            if result.startswith("error:"):
                errors.append((lemma, result))
            if index % 50 == 0:
                print(f"{index}/{len(lemmas)}", flush=True)
    print(f"Entries: {len(lemmas) - len(errors)}/{len(lemmas)}; errors: {errors}")
    if errors:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
