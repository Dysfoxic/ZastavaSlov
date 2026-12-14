"""Выводит леммы НКРЯ с оценкой частоты по их морфологическим формам."""
import argparse
import csv
import json
import re
from collections import Counter
from pathlib import Path

from pymorphy3 import MorphAnalyzer


def rank(corpus):
    morph = MorphAnalyzer(lang="ru")
    dictionary = morph.dictionary
    shape = re.compile(r"[а-яё]{2,36}")
    expected = {"NOUN": "NOUN", "ADJF": "ADJF", "ADJS": "ADJF", "COMP": "ADJF",
                "VERB": "INFN", "INFN": "INFN", "GRND": "INFN", "PRTF": "INFN", "PRTS": "INFN"}
    excluded = {"Name", "Surn", "Patr", "Geox", "Orgn", "Trad", "Abbr", "Erro", "Dist"}
    frequencies = Counter()
    with corpus.open(encoding="utf-8-sig", newline="") as stream:
        rows = csv.reader(stream, delimiter="\t", quoting=csv.QUOTE_NONE)
        next(rows)
        for token, count in rows:
            if shape.fullmatch(token):
                frequencies[token] += int(count)
    ratings = Counter()
    for token, count in frequencies.items():
        readings = set()
        spellings = dictionary.words.similar_items(token, morph.char_substitutes)
        for spelling, paradigms in spellings:
            for paradigm, index in paradigms:
                tag = dictionary.build_tag_info(paradigm, index)
                pos = expected.get(tag.POS)
                if pos is None or not excluded.isdisjoint(tag.grammemes):
                    continue
                lemma = dictionary.build_normal_form(paradigm, index, spelling)
                if len(lemma) >= 3 and shape.fullmatch(lemma):
                    readings.add((lemma, pos))
        for key in readings:
            ratings[key] += count / len(readings)
    return [(word, pos, round(weight, 3)) for (word, pos), weight in
            sorted(ratings.items(), key=lambda item: (-item[1], item[0]))]


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("corpus", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    rows = rank(args.corpus)
    args.output.write_text(json.dumps(rows, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")
    print(f"{len(rows)} lemma readings")
