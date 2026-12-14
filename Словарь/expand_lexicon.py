"""Расширяет игровые профили по частотному списку и снимку русского Викисловаря."""
import argparse
import csv
import json
import re
import tomllib
import unicodedata
from collections import Counter, defaultdict
from pathlib import Path
from urllib.parse import quote

from build_definitions import POS_LABELS, SOURCE_NAME, word_count
from build_dictionary import SOURCE_POS, WORD_SHAPE, exact_lexeme
from pymorphy3 import MorphAnalyzer


KIND = {"NOUN": "noun", "ADJF": "adj", "INFN": "verb"}
GRAMMAR = {
    "NOUN": re.compile(r"существительное", re.I),
    "ADJF": re.compile(r"прилагательное", re.I),
    "INFN": re.compile(r"глагол", re.I),
}
NON_LEMMA = re.compile(r"деепричаст|причастие|краткая форма|сравнительная степень|имя собственное|топоним", re.I)
WRONG_SENSE = re.compile(
    r"^(?:см\.|форма\b|вариант написания|альтернативное написание|[а-я]+\.\s*п\.|"
    r"кратк(?:ая|ие|ое) форма|дееприч\.|прич\.|от глагола|страдательное причастие|"
    r"будущ(?:ее|его) время|прошедш(?:ее|его) время|настоящ(?:ее|его) время)", re.I,
)

# Ordered by specificity. A generic role keeps common abstract words playable.
SEMANTICS = {
    "NOUN": [
        ("tower.doctor", r"лечени|врач|медицин|исцел|зажив|аптек|лекарств|больниц|оздоров"),
        ("harvester.wood", r"лиственное дерево|хвойное дерево|кустарник|древесин|лесозаг|пиломатериал|дерево семейства"),
        ("harvester.gold", r"драгоценн|золот(?:о|а|ым)|монет|месторождени|горнодобы|рудник|ювелир|денежн"),
        ("tower.venom", r"ядов|токсин|бактери|заражени|отрав|кислот|паразит"),
        ("tower.lifesteal", r"кровосос|кровопий|сосущ.{0,12}кров|кровопуск|высасыван"),
        ("tower.shield", r"преград|укрепл.{0,16}сооруж|оборон|брон|доспех|защит|ограж|запира"),
        ("tower.artillery", r"артиллери|взрыв|осадн.{0,12}машин|бомб|извержен|землетряс|обруш"),
        ("tower.frost", r"снег|ледян|льд[аоу]|мороз|замерза|замораж|стужа|низк.{0,6} температур"),
        ("tower.fire", r"огн[еяю]|плам|горени|горящ|сжиган|нагрев|горяч|дровя"),
        ("tower.shock", r"электр|магнитное пол|разряд молни|проводник ток"),
        ("tower.marksman", r"метатель|стрел[ьок]|прицел|дальномер|стрельб|птиц.{0,12}хищ"),
        ("tower.sticky", r"клей|липк|вязк|ловуш|захват|увяз|каучук|болот"),
        ("tower.scout", r"наблюден|освещен|светящ|разведк|сигнал|ориентир|оптическ|видимост"),
        ("tower.stone", r"горн.{0,4} пород|минерал|кам[енни]|плотн.{0,5}материал|сплав|кирпич|металл"),
        ("tower.strike", r"оружи|лезви|резани|удар|нападен|бойц|воин|атак|штурм|борьб"),
        ("tower.rapid", r"быстр|скорост|ускор|ветр|вращен|преследован|двигател"),
        ("harvester.fast_wood", r"растение|злак|гриб|насеком|кукуруз|трава|сельскохозяйственная культура"),
        ("harvester.mixed", r"инструмент|машина для|перевоз|груз|ремес|мастер|сельскохозяйств|сбор урож|изготовлен|рабочий"),
    ],
    "ADJF": [
        ("adjective.poison", r"ядов|вред|пагуб|токсич|зараз|отрав|кисл"),
        ("adjective.burning", r"горяч|нагрет|огн|гор[еяю]|воспламен|тепл|плам"),
        ("adjective.slow", r"медлен|тягуч|холод|ледя|вязк|липк|сон|неподвиж|снеж"),
        ("adjective.armor", r"брон|прочн|крепк|металл|камен|защит|водостой|устойчи"),
        ("adjective.harvest", r"добы[чв]|плод|денеж|урожай|труд|земледел|ресурс|выгод|производ|лесн"),
        ("adjective.range", r"дал[ьеё]|длин|точн|дальность|дистанц|зрени|оптич|видим|ярк"),
        ("adjective.speed", r"быстр|скорый|ускор|подвиж|скорост|л[её]гк|ловк"),
        ("adjective.strong", r"удар|остр|сильн|тяж[её]л|резк|мощ|опас|военн|бой"),
        ("adjective.health", r"леч|здоров|объ[её]м|огром|стойк|велик|крупн|жизн|восстан"),
    ],
    "INFN": [
        ("verb.heal", r"леч|излеч|вылеч|исцел|зажив|выздор|оздоров|восстанавлив|восстановить|помог|помочь"),
        ("verb.burn", r"огн|гореть|горени|жечь|нагрев|разогре|плам|воспламен|обугл"),
        ("verb.slow", r"замедл|тормоз|замораж|зам[её]рз|охлад|останов|кле[ия]|ск[оа]вы|неподвиж"),
        ("verb.blast", r"взры|детонир|разруш|разлом|сокруш|обруш|дроб|разбив"),
        ("verb.gun", r"стрел|пускать снаряд|швыр|метать|прицел|поражать выстрел"),
        ("verb.retreat", r"испуг|пугат|отступ|покидать|убег|отходить|движен.{0,10}назад|уходить|удаляться|выгон"),
        ("verb.damage", r"бить|удар|резать|рубить|пронз|колоть|напад|атак|резк.{0,8}вдав|царап"),
        ("verb.armor", r"защищ|защит|укрепл|покрыва|ограж|оборон|сохраня|задерж|устанавлива|держать"),
    ],
}
FALLBACK = {"NOUN": "tower.common", "ADJF": "adjective.common", "INFN": "verb.common"}
RULES = {pos: [(group, re.compile(pattern, re.I)) for group, pattern in rules] for pos, rules in SEMANTICS.items()}


def articles(path):
    with path.open(encoding="utf-8") as stream:
        buffer = []
        for line in stream:
            if line == "  {\n":
                buffer = [line]
            elif buffer:
                buffer.append(line)
                if line.strip() in {"},", "}"} and line.startswith("  }"):
                    yield json.loads("".join(buffer).rstrip().rstrip(","))
                    buffer = []


def definitions_from_snapshot(path, wanted):
    definitions = defaultdict(list)
    for article in articles(path):
        lemma = unicodedata.normalize("NFC", re.sub("[\u0300\u0301]", "", article["word"]))
        if lemma not in wanted:
            continue
        grammar = article.get("grammar_info") or ""
        if NON_LEMMA.search(grammar[:85]):
            continue
        pos = next((pos for pos, pattern in GRAMMAR.items() if pattern.search(grammar[:55])), None)
        if pos not in wanted[lemma]:
            continue
        for value in article.get("definitions", []):
            text = value.split("◆", 1)[0]
            text = re.sub(r"\[[≈≠▲▼]?\s*\d+(?:[ ,–-]+\d+)*\]", "", text)
            text = " ".join(text.split()).strip(" ,;")
            if word_count(text) >= 1 and not WRONG_SENSE.match(text) and re.search("[а-яё]", text, re.I):
                discouraged = bool(re.match(r"^(?:устар\.|диал\.|истор\.|перен\.|жарг\.|то же, что)", text, re.I))
                definitions[lemma, pos].append((text, discouraged))
    return definitions


def pick_gloss(candidates):
    for text, _ in sorted(candidates, key=lambda sense: sense[1]):
        if word_count(text) <= 25:
            return text, "excerpt"
        # A first clause can be reused as a short definition if it is self-contained.
        first = re.split(r";| — (?=[А-ЯЁ])", text, 1)[0].strip(" ,;")
        if 4 <= word_count(first) <= 25 and first != text:
            return first, "adapted"
    return None


def expand(args):
    original = args.catalogue.read_text(encoding="utf-8")
    catalogue = tomllib.loads(original)
    morph = MorphAnalyzer(lang="ru")
    excluded = set()
    for kind, expected_pos in SOURCE_POS.items():
        for profile in catalogue[kind].values():
            for lemma in profile["words"].split():
                abbreviations = catalogue.get("lexical_abbreviations", {}) if expected_pos == "NOUN" else {}
                if not WORD_SHAPE.fullmatch(lemma) or not exact_lexeme(morph, lemma, expected_pos, abbreviations.get(lemma)):
                    excluded.add((lemma, expected_pos))
    for key, profiles in catalogue.items():
        if key not in SOURCE_POS:
            continue
        for name in profiles:
            matcher = rf"(\[{re.escape(key + '.' + name)}\]\nwords = \"\"\"\n)(.*?)(\n\"\"\")"
            original = re.sub(matcher, lambda match: match[1] + "\n".join(
                " ".join(word for word in line.split() if (word, SOURCE_POS[key]) not in excluded)
                for line in match[2].splitlines()) + match[3], original, count=1, flags=re.S)
    for lemma, _ in excluded:
        original = re.sub(rf'^"{re.escape(lemma)}" = \[.*?\]\n', "", original, flags=re.M)
    catalogue = tomllib.loads(original)
    glossary = json.loads(args.definitions.read_text(encoding="utf-8"))
    for lemma, pos in excluded:
        senses = glossary["definitions"][lemma.upper()]
        del senses[KIND[pos]]
        if not senses:
            del glossary["definitions"][lemma.upper()]
    selected = {word.lower() for word in glossary["definitions"]}
    starting = len(selected)
    ranking = sorted(json.loads(args.rank.read_text(encoding="utf-8")),
                     key=lambda row: -row[2] * (1.25 if len(row[0]) <= 5 else 1))
    wanted = defaultdict(set)
    for lemma, pos, _ in ranking:
        if lemma not in selected:
            wanted[lemma].add(pos)
    definitions = definitions_from_snapshot(args.snapshot, wanted)
    additions = defaultdict(list)
    breakdown = Counter()
    skipped = Counter()
    for rank, (lemma, pos, weight) in enumerate(ranking, start=1):
        if lemma in selected or not WORD_SHAPE.fullmatch(lemma):
            continue
        result = pick_gloss(definitions.get((lemma, pos), ()))
        if result is None:
            skipped["without_gloss"] += 1
            continue
        try:
            if lemma not in exact_lexeme(morph, lemma, pos):
                skipped["without_lexeme"] += 1
                continue
        except ValueError:
            skipped["without_lexeme"] += 1
            continue
        text, mode = result
        group = next((group for group, pattern in RULES[pos] if pattern.search(lemma + " " + text)), FALLBACK[pos])
        additions[group].append(lemma)
        glossary["definitions"][lemma.upper()] = {KIND[pos]: {
            "text": text, "source_url": "https://ru.wiktionary.org/wiki/" + quote(lemma), "mode": mode,
        }}
        selected.add(lemma)
        breakdown[pos] += 1
        if len(selected) == args.count:
            break
    if len(selected) != args.count:
        raise RuntimeError(f"Готовы {len(selected)} лемм из {args.count}, пропуски {skipped}")
    for key, words in sorted(additions.items()):
        lines = [" ".join(words[index:index + 12]) for index in range(0, len(words), 12)]
        kind, profile = key.split(".")
        if profile not in catalogue[kind]:
            additional = {
                "tower.common": 'effects = [\n  { id = "damage", value = 2 },\n  { id = "health", value = 10 },\n  { id = "range", value = 0.5 },\n  { id = "attack_rate", value = 8 },\n]',
                "adjective.common": 'effect = { id = "health", value = 6 }',
                "verb.common": 'spell = "guard"\nparticiple = "armor_aura"',
            }
            original += f'\n[{key}]\nwords = """\n' + "\n".join(lines) + '\n"""\n' + additional[key] + "\n"
            continue
        pattern = rf"(\[{re.escape(key)}\]\nwords = \"\"\"\n.*?)(\n\"\"\")"
        original, count = re.subn(pattern, lambda match: match[1] + "\n" + "\n".join(lines) + match[2], original, count=1, flags=re.S)
        if count != 1:
            raise ValueError(f"Профиль {key} отсутствует в {args.catalogue}")

    args.output.mkdir(parents=True, exist_ok=True)
    (args.output / "catalogue.toml").write_text(original, encoding="utf-8")
    glossary["definitions"] = dict(sorted(glossary["definitions"].items()))
    (args.output / "definitions.json").write_text(json.dumps(glossary, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    with (args.output / "Толкования.csv").open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.writer(stream, delimiter=";")
        writer.writerow(["Начальная форма", "Часть речи", "Определение", "Источник", "Статья", "Тип текста"])
        for lemma, senses in glossary["definitions"].items():
            for pos, item in senses.items():
                writer.writerow([lemma, POS_LABELS[pos], item["text"], item.get("source_name", SOURCE_NAME),
                                 item["source_url"], "Адаптация" if item["mode"] == "adapted" else "Выдержка"])
    print(f"{starting} + {len(selected) - starting} = {len(selected)}; new roles={dict(breakdown)}; last rank={rank}; skipped={dict(skipped)}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("catalogue", "definitions", "rank", "snapshot", "output"):
        parser.add_argument(name, type=Path)
    parser.add_argument("--count", type=int, default=20_000)
    expand(parser.parse_args())
