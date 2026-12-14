"""Подготовить таблицы стартового баланса по результатам подсчёта."""

import argparse
import csv
import json
import math
from pathlib import Path


BAG_SIZE = 1000
CORPUS_WEIGHT = 0.65
PINNED_TILES = {"ё": 6, "й": 33, "щ": 13, "ы": 28, "ь": 29, "ю": 11, "я": 26}
PINNED_COSTS = {"ё": 3, "й": 1, "ы": 2, "ь": 2}
COST_BY_TILES = [(50, 1), (20, 2), (10, 3), (5, 4), (2, 5), (1, 6)]
HEADINGS = ["Буква", "НКРЯ с восстановлением Ё, %", "Игровые словоформы в НКРЯ, %",
            "Базовый вес, %", "Плиток на 1000", "Выдача, %", "Цена, очков"]


def blend_frequencies(stats):
    observed = stats["game_weighted"]["percent"]
    classes = [group["percent"] for group in stats["dictionary_classes"].values()]
    return {
        letter: CORPUS_WEIGHT * value
        + (1 - CORPUS_WEIGHT) * sum(group[letter] for group in classes) / len(classes)
        for letter, value in observed.items()
    }


def allocate_tiles(weights):
    unpinned = {letter: weight for letter, weight in weights.items() if letter not in PINNED_TILES}
    remaining = BAG_SIZE - sum(PINNED_TILES.values())
    scale = remaining / sum(unpinned.values())
    quotas = {letter: value * scale for letter, value in unpinned.items()}
    # Каждая буква присутствует в мешке. Остатки распределяем по величине дробной части.
    counts = {letter: max(1, math.floor(quota)) for letter, quota in quotas.items()}
    remainder = remaining - sum(counts.values())
    remainder_order = sorted(quotas, key=lambda letter: quotas[letter] - counts[letter], reverse=True)
    if not 0 <= remainder <= len(quotas):
        raise ValueError("Фиксированные веса и минимальная плитка не помещаются в мешок")
    for letter in remainder_order[:remainder]:
        counts[letter] += 1
    counts.update(PINNED_TILES)
    assert sum(counts.values()) == BAG_SIZE
    return counts


def rows_for(stats):
    baseline = blend_frequencies(stats)
    tiles = allocate_tiles(baseline)
    for letter, weight in baseline.items():
        count = tiles[letter]
        cost = PINNED_COSTS.get(letter, next(cost for threshold, cost in COST_BY_TILES if count >= threshold))
        yield [
            letter.upper(),
            f'{stats["restored"]["percent"][letter]:.3f}',
            f'{stats["game_weighted"]["percent"][letter]:.3f}',
            f"{weight:.3f}", str(count), f"{100 * count / BAG_SIZE:.1f}", str(cost),
        ]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("stats", type=Path)
    parser.add_argument("output", type=Path, help="каталог для таблицы CSV и её представления Markdown")
    args = parser.parse_args()
    stats = json.loads(args.stats.read_text(encoding="utf-8"))
    rows = list(rows_for(stats))

    with (args.output / "Буквы.csv").open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.writer(stream, delimiter=";")
        writer.writerow(HEADINGS)
        writer.writerows([[value.replace(".", ",") for value in row] for row in rows])

    header = "| " + " | ".join(HEADINGS) + " |"
    separator = "|:---|" + "---:|" * (len(HEADINGS) - 1)
    lines = [header, separator] + ["| " + " | ".join(row) + " |" for row in rows]
    (args.output / "letters-table.md").write_text("\n".join(lines) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
