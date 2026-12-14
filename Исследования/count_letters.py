"""Подсчитать буквы по таблице НКРЯ и словарным формам OpenCorpora."""

import argparse
import csv
import json
import re
import unicodedata
from collections import Counter, defaultdict
from pathlib import Path

from pymorphy3 import MorphAnalyzer


ALPHABET = "абвгдеёжзийклмнопрстуфхцчшщъыьэюя"
BASE_WORD = re.compile(r"[а-яё]+")
EXCLUDED = frozenset({"Name", "Surn", "Patr", "Geox", "Orgn", "Trad", "Abbr", "Erro", "Dist"})
WORD_CLASSES = {
    "noun": frozenset({"NOUN"}),
    "adjective": frozenset({"ADJF", "ADJS", "COMP", "PRTF", "PRTS"}),
    "verb": frozenset({"INFN", "VERB", "GRND"}),
}


def load_corpus(path):
    frequencies = Counter()
    with path.open(encoding="utf-8-sig", newline="") as stream:
        rows = csv.reader(stream, delimiter="\t", quoting=csv.QUOTE_NONE)
        next(rows)
        for form, count in rows:
            form = unicodedata.normalize("NFC", form.lower())
            if BASE_WORD.fullmatch(form):
                frequencies[form] += int(count)
    return frequencies


def collect_dictionary(frequencies):
    forms_by_class = defaultdict(set)
    possible_spellings = defaultdict(set)
    corpus_spellings = {form for form in frequencies if "е" in form and "ё" not in form}
    dictionary = MorphAnalyzer(lang="ru").dictionary
    classes_by_tag = {
        tag: next((key for key, parts in WORD_CLASSES.items() if tag.POS in parts), None)
        for tag in dictionary.gramtab if EXCLUDED.isdisjoint(tag.grammemes)
    }
    for form, (paradigm, index) in dictionary.words.iteritems():
        if not BASE_WORD.fullmatch(form):
            continue
        unaccented = form.replace("ё", "е")
        if unaccented in corpus_spellings:
            possible_spellings[unaccented].add(form)
        if len(form) >= 2:
            word_class = classes_by_tag.get(dictionary.build_tag_info(paradigm, index))
            if word_class:
                forms_by_class[word_class].add(form)
    return forms_by_class, possible_spellings


def count_letters(frequencies):
    counts = Counter()
    for form, frequency in frequencies.items():
        for letter in form:
            counts[letter] += frequency
    return counts


def estimate_restoration(frequencies, possible_spellings):
    restored_frequencies = Counter()
    unambiguous_occurrences = 0
    ambiguous_extra_yo = 0
    for form, frequency in frequencies.items():
        variants = possible_spellings.get(form) if "е" in form and "ё" not in form else None
        if variants and len(variants) == 1:
            exact = next(iter(variants))
            if "ё" in exact:
                unambiguous_occurrences += frequency
                form = exact
        elif variants:
            ambiguous_extra_yo += max(variant.count("ё") for variant in variants) * frequency
        restored_frequencies[form] += frequency
    return restored_frequencies, unambiguous_occurrences, ambiguous_extra_yo


def measurement(frequencies):
    letters = count_letters(frequencies)
    total = sum(letters.values())
    return {
        "forms": len(frequencies),
        "tokens": sum(frequencies.values()),
        "letters": total,
        "counts": {letter: letters[letter] for letter in ALPHABET},
        "percent": {letter: 100 * letters[letter] / total for letter in ALPHABET},
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("corpus", type=Path, help="main_1grams.tsv")
    parser.add_argument("output", type=Path, help="файл результатов JSON")
    args = parser.parse_args()

    frequencies = load_corpus(args.corpus)
    forms_by_class, spellings = collect_dictionary(frequencies)
    restored, restored_tokens, ambiguous_extra_yo = estimate_restoration(frequencies, spellings)
    eligible_forms = set().union(*forms_by_class.values())
    eligible_tokens = Counter({form: n for form, n in restored.items() if form in eligible_forms})
    result = {
        "raw": measurement(frequencies),
        "restored": measurement(restored),
        "restored_token_count": restored_tokens,
        "max_additional_yo_in_ambiguous_forms": ambiguous_extra_yo,
        "game_weighted": measurement(eligible_tokens),
        "dictionary_all": measurement(dict.fromkeys(eligible_forms, 1)),
        "dictionary_classes": {
            key: measurement(dict.fromkeys(forms, 1))
            for key, forms in forms_by_class.items()
        },
    }
    args.output.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
