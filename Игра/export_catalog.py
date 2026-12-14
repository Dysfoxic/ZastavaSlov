"""Собирает компактный каталог, который Unity читает без Python."""

import csv
import json
import struct
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "Словарь"))
from build_dictionary import field_effects


READING_KINDS = ("tower", "harvester", "adjective", "participle", "verb_spell", "gerund_spell")


def number(stream, value):
    while value >= 128:
        stream.append((value & 127) | 128)
        value >>= 7
    stream.append(value)


def numbers(stream, values):
    number(stream, len(values))
    for value in values:
        number(stream, value)


def export(project):
    source = project / "Данные"
    words = json.loads((source / "words.json").read_text(encoding="utf-8"))
    glossary = json.loads((source / "definitions.json").read_text(encoding="utf-8"))
    effect_list, effect_indices = [], {}
    definitions, definition_indices = [], {}
    grammar_list, grammar_indices = [], {}
    directory = project / "Assets" / "Resources"

    def intern(key, value, items, indices):
        if key not in indices:
            indices[key] = len(items)
            items.append(value)
        return indices[key]

    def effects(items):
        output = []
        for item in items:
            values = {
                {"range_cells": "distance", "uses_hit_effects": "usesHitEffects"}.get(key, key): value
                for key, value in item["parameters"].items() if key != "range_limit"
            }
            effect = dict(id=item["id"], label=item["label"], **values)
            key = json.dumps(effect, sort_keys=True, ensure_ascii=False)
            output.append(intern(key, effect, effect_list, effect_indices))
        return output

    rows = words["words"]
    with (directory / "Lexicon.bytes").open("wb") as stream:
        stream.write(b"ZSL1" + struct.pack("<I", len(rows)))
        for form, item in rows.items():
            reading_bytes = bytearray()
            number(reading_bytes, item["price"])
            numbers(reading_bytes, effects(field_effects(item)))
            number(reading_bytes, len(item["analyses"]))
            for analysis in item["analyses"]:
                lemma, kind = analysis["lemma"], analysis["type"]
                pos = glossary["analysis_types"][kind]
                definition = glossary["definitions"][lemma][pos]
                definition_id = intern((lemma, pos), {
                    "lemma": lemma, "text": definition["text"], "url": definition["source_url"],
                    "source": definition.get("source_name", glossary["source"]["name"]),
                    "adapted": definition["mode"] == "adapted",
                }, definitions, definition_indices)
                base = analysis.get("base", {})
                for value in (READING_KINDS.index(kind), definition_id, analysis.get("agreement_bonus_percent", 0),
                              base.get("attack_damage", 0), base.get("max_hp", 0)):
                    number(reading_bytes, value)
                numbers(reading_bytes, effects(analysis["effects"]))
                numbers(reading_bytes, [intern(tag, tag, grammar_list, grammar_indices) for tag in analysis["grammar"]])
            encoded = form.encode("utf-8")
            header = bytearray()
            number(header, len(encoded))
            header.extend(encoded)
            number(header, len(reading_bytes))
            stream.write(header)
            stream.write(reading_bytes)

    with (project.parent / "Баланс" / "Буквы.csv").open(encoding="utf-8-sig", newline="") as stream:
        letters = [{"letter": row["Буква"], "weight": int(row["Плиток на 1000"]),
                    "price": int(row["Цена, очков"])} for row in csv.DictReader(stream, delimiter=";")]
    assert len(letters) == 33 and sum(tile["weight"] for tile in letters) == 1000
    data = dict(effects=effect_list, definitions=definitions, grammar=grammar_list, letters=letters,
                definitionLicense=glossary["source"]["license_url"], lemmaCount=words["summary"]["lemmas"])
    target = directory / "Catalog.json"
    target.write_text(json.dumps(data, ensure_ascii=False, separators=(",", ":")) + "\n", encoding="utf-8")
    print(f"{len(rows)} forms / {len(definitions)} definitions / {len(effect_list)} effects")


if __name__ == "__main__":
    import argparse

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", nargs="?", type=Path, default=Path(__file__).resolve().parent)
    export(parser.parse_args().project)
