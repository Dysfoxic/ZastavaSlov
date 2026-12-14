"""Собирает игровой словарь из смысловых профилей, цен букв и OpenCorpora."""

import argparse
import csv
import json
import re
import tomllib
from collections import Counter, defaultdict
from pathlib import Path

ALPHABET = "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ"
WORD_SHAPE = re.compile(r"[а-яё]{3,}")
EXCLUDED = frozenset({"Name", "Surn", "Patr", "Geox", "Orgn", "Trad", "Abbr", "Erro", "Dist"})
SOURCE_POS = {"tower": "NOUN", "harvester": "NOUN", "adjective": "ADJF", "verb": "INFN"}
ADJECTIVE_POS = {"ADJF", "ADJS"}
DECLINED_POS = {"NOUN", "ADJF", "PRTF"}
VERB_ROLES = {
    "INFN": "verb_spell", "VERB": "verb_spell", "GRND": "gerund_spell",
    "PRTF": "participle", "PRTS": "participle",
}
TYPE_LABELS = {
    "tower": "Башня",
    "harvester": "Харвестер",
    "adjective": "Прилагательное · мод",
    "participle": "Причастие · мод",
    "verb_spell": "Глагол · заклинание",
    "gerund_spell": "Деепричастие · заклинание",
}
EFFECT_LABELS = {
    "armor": "Броня +{value:g}",
    "health": "Максимальное ХП +{value:g}",
    "damage": "Урон +{value:g}",
    "range": "Дальность +{value:g} кл.",
    "attack_rate": "Скорострельность +{value:g}%",
    "splash": "Удар по области: {value:g}% урона, радиус {radius:g} кл., до {targets:g} дополнительных целей",
    "splash_strength": "Урон по дополнительным целям +{value:g} п. п.",
    "splash_radius": "Радиус удара по области +{value:g} кл.",
    "splash_targets": "Дополнительных целей +{value:g}",
    "healing_aura": "Аура лечения: {value:g} ХП/с, радиус {radius:g} кл.",
    "healing_radius": "Радиус лечения +{value:g} кл.",
    "healing_rate": "Лечение +{value:g} ХП/с",
    "fire_aura": "Аура огня: {value:g} урона раз в {interval:g} с, радиус {radius:g} кл.",
    "fire_rate": "Урон ауры за срабатывание +{value:g}",
    "fire_radius": "Радиус огненной ауры +{value:g} кл.",
    "critical": "Критический удар: шанс {value:g}%, урон ×{multiplier:g}",
    "slow_on_hit": "Замедление при попадании на {value:g}% на {duration:g} с",
    "slow_duration": "Длительность замедления +{value:g} с",
    "slow_strength": "Сила замедления +{value:g} п. п.",
    "lifesteal": "Восстанавливает ХП в размере {value:g}% нанесённого урона",
    "poison_on_hit": "Яд при попадании: {value:g} урона/с в течение {duration:g} с",
    "poison_rate": "Урон яда +{value:g}/с",
    "poison_duration": "Длительность яда +{value:g} с",
    "burn_on_hit": "Поджог при попадании: {value:g} урона/с в течение {duration:g} с",
    "harvest_rate": "Скорость добычи +{value:g}%",
    "gather_wood": "Добыча дерева: {value:g} за {interval:g} с",
    "gather_gold": "Добыча золота: {value:g} за {interval:g} с",
    "extra_cannon": "Дополнительная пушка: {value:g} урона раз в {interval:g} с, дальность {range_cells:g} кл.",
    "extra_strike": "Дополнительный удар: {value:g} урона раз в {interval:g} с, дальность {range_cells:g} кл.",
    "fear_pulse": "Импульс бегства: {duration:g} с в радиусе {radius:g} кл. раз в {interval:g} с",
    "blast_pulse": "Импульс по площади: {value:g} урона в радиусе {radius:g} кл. раз в {interval:g} с",
    "slow_pulse": "Импульс замедления: {value:g}% на {duration:g} с, радиус {radius:g} кл. раз в {interval:g} с",
    "armor_aura": "Аура брони +{value:g} в радиусе {radius:g} кл.",
    "heal_self": "Самолечение: {value:g} ХП/с",
    "retaliation": "Ответный удар: {value:g} урона, интервал между срабатываниями {interval:g} с",
    "death_burst": "Взрыв при уничтожении строения: {value:g} урона, радиус {radius:g} кл.",
    "panic_on_damage": "После попадания по строению враги в радиусе {radius:g} кл. бегут назад {duration:g} с",
    "retreat_spell": "Бегство назад по маршруту на {duration:g} с, радиус {radius:g} кл.",
    "blast_spell": "Взрыв: {value:g} урона врагам в радиусе {radius:g} кл. в любой точке карты",
    "strike_spell": "Разовый удар: {value:g} урона одному врагу",
    "burn_spell": "Поджог: {value:g} урона/с в течение {duration:g} с, радиус {radius:g} кл.",
    "heal_spell": "Восстановление {value:g} ХП строениям в радиусе {radius:g} кл.",
    "slow_spell": "Замедление на {value:g}% на {duration:g} с, радиус {radius:g} кл.",
    "guard_spell": "Броня +{value:g} на {duration:g} с союзным строениям в радиусе {radius:g} кл.",
    "burn_pulse": "Поджог: {value:g} урона/с на {duration:g} с в радиусе {radius:g} кл. раз в {interval:g} с",
    "heal_pulse": "Восстанавливает {value:g} ХП строениям в радиусе {radius:g} кл. раз в {interval:g} с",
    "guard_pulse": "Броня +{value:g} на {duration:g} с в радиусе {radius:g} кл. раз в {interval:g} с",
}

FIELD_SPELLS = {
    "retreat_spell": "fear_pulse", "blast_spell": "blast_pulse", "strike_spell": "extra_strike",
    "burn_spell": "burn_pulse", "heal_spell": "heal_pulse", "slow_spell": "slow_pulse", "guard_spell": "guard_pulse",
}
FIELD_EFFECT_SCALE = 0.5


def load_prices(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        rows = csv.DictReader(stream, delimiter=";")
        prices = {row["Буква"]: int(row["Цена, очков"]) for row in rows}
    if set(prices) != set(ALPHABET) or min(prices.values()) < 1:
        raise ValueError("Таблица цен должна содержать все 33 буквы с положительными ценами")
    return prices


def word_price(word, prices):
    return sum(prices[letter] for letter in word.upper())


def exact_lexeme(analyzer, lemma, expected_pos, lexical_abbreviation=None):
    forms = defaultdict(set)
    if lexical_abbreviation is not None and expected_pos != "NOUN":
        raise ValueError(f"Заимствованная из сокращения лемма {lemma!r} должна быть существительным")
    manual = lexical_abbreviation.get("forms") if lexical_abbreviation is not None else None
    if manual is not None:
        if lemma not in manual or any(not WORD_SHAPE.fullmatch(form) or
                not all(tag.startswith("NOUN,") and tag.endswith(",nomn") for tag in tags)
                for form, tags in manual.items()):
            raise ValueError(f"Некорректные редакторские словоформы для {lemma!r}")
        return {form: set(tags) for form, tags in manual.items()}
    excluded = EXCLUDED if lexical_abbreviation is None else EXCLUDED - {"Abbr"}
    roots = [
        parse for parse in analyzer.parse(lemma)
        if parse.is_known and parse.word == lemma and parse.normal_form == lemma
        and str(parse.tag.POS) == expected_pos and excluded.isdisjoint(parse.tag.grammemes)
    ]
    if not roots:
        raise ValueError(f"В OpenCorpora нет начальной формы {lemma!r} с частью речи {expected_pos}")
    for root in roots:
        for variant in root.lexeme:
            tag = variant.tag
            if not WORD_SHAPE.fullmatch(variant.word) or not excluded.isdisjoint(tag.grammemes):
                continue
            if tag.POS == "COMP" or (tag.POS in DECLINED_POS and tag.case != "nomn"):
                continue
            if tag.POS is not None:
                forms[variant.word].add(str(variant.tag))
    return forms


def effect(effect_id, **parameters):
    label = EFFECT_LABELS[effect_id].format(**parameters)
    return {
        "id": effect_id,
        "parameters": parameters,
        "label": re.sub(r"(?<=\d)\.(?=\d)", ",", label),
    }


def authored_effect(data):
    return effect(data["id"], **{key: value for key, value in data.items() if key != "id"})


def field_effects(entry):
    # Разборы построек идут до модов и заклинаний.
    for bonus in entry["analyses"][0]["effects"]:
        effect_id = bonus["id"]
        parameters = dict(bonus["parameters"])
        if effect_id in FIELD_SPELLS:
            effect_id = FIELD_SPELLS[effect_id]
            parameters.pop("target")
            parameters.pop("range_limit", None)
            parameters["interval"] = 6
            if effect_id == "extra_strike":
                parameters["range_cells"] = 2.45
        strength = "value" if "value" in parameters else "duration"
        parameters[strength] = round(parameters[strength] * FIELD_EFFECT_SCALE, 4)
        yield effect(effect_id, **parameters)


def clamp(value, lower, upper):
    return max(lower, min(upper, value))


def tower_slots(price):
    return 1 + sum(price >= threshold for threshold in (5, 9, 13))


def spell_effect(style, score):
    target_area = {"target": "area", "radius": 2, "range_limit": "battlefield"}
    by_style = {
        "retreat": lambda: effect("retreat_spell", duration=round(1 + score * 0.2, 1), **target_area),
        "blast": lambda: effect("blast_spell", value=score * 3, **target_area),
        "strike": lambda: effect("strike_spell", value=8 + score * 2, target="enemy"),
        "burn": lambda: effect("burn_spell", value=2 + score // 3, duration=3, **target_area),
        "heal": lambda: effect("heal_spell", value=6 + score * 2, **target_area),
        "slow": lambda: effect("slow_spell", value=clamp(12 + score * 2, 15, 55), duration=3, **target_area),
        "guard": lambda: effect("guard_spell", value=1 + score // 5, duration=4, **target_area),
    }
    return by_style[style]()


def participle_effect(style, score, passive):
    if passive:
        passive_styles = {
            "fear_pulse": "panic_on_damage",
            "blast_pulse": "death_burst",
            "extra_cannon": "retaliation",
            "extra_strike": "retaliation",
            "healing_aura": "heal_self",
        }
        style = passive_styles.get(style, style)
    by_style = {
        "extra_cannon": lambda: effect(style, value=4 + score // 2, interval=1.5, range_cells=3, uses_hit_effects=True),
        "extra_strike": lambda: effect(style, value=4 + score // 2, interval=1.5, range_cells=1, uses_hit_effects=True),
        "fear_pulse": lambda: effect(style, duration=round(0.8 + score * 0.06, 1), radius=2, interval=5),
        "blast_pulse": lambda: effect(style, value=3 + score, radius=2, interval=4),
        "fire_aura": lambda: effect(style, value=1 + score // 5, radius=2, interval=1),
        "healing_aura": lambda: effect(style, value=1 + score // 6, radius=2),
        "slow_pulse": lambda: effect(style, value=clamp(10 + score * 2, 15, 50), radius=2, duration=2, interval=4),
        "armor_aura": lambda: effect(style, value=1 + score // 9, radius=2),
        "heal_self": lambda: effect(style, value=1 + score // 5),
        "retaliation": lambda: effect(style, value=4 + score // 2, interval=2, uses_hit_effects=True),
        "death_burst": lambda: effect(style, value=score * 2, radius=2),
        "panic_on_damage": lambda: effect(style, radius=2, duration=round(0.8 + score * 0.06, 1), interval=5),
    }
    return by_style[style]()


def roles_for_form(source, grammars):
    by_role = defaultdict(set)
    for grammar in sorted(grammars):
        tags = re.split("[, ]+", grammar)
        pos = tags[0]
        if source == "verb" and pos in VERB_ROLES:
            role = VERB_ROLES[pos]
            passive = role == "participle" and "pssv" in tags
            by_role[(role, passive)].add(grammar)
        elif source == "adjective" and pos in ADJECTIVE_POS:
            by_role[(source, False)].add(grammar)
        elif source in {"tower", "harvester"} and pos == "NOUN":
            by_role[(source, False)].add(grammar)
    return by_role


def make_analysis(lemma, group, role, passive, grammars, profile, score, baseline_price):
    analysis = {
        "lemma": lemma.upper(), "type": role, "type_label": TYPE_LABELS[role],
        "profile": group, "grammar": sorted(grammars),
    }
    steps = int((score - baseline_price) / 2)
    if role == "tower":
        analysis["base"] = {"attack_damage": 20, "max_hp": 100}
        analysis["unlocked_bonuses"] = tower_slots(score)
        unlocked = profile["effects"][:analysis["unlocked_bonuses"]]
        analysis["effects"] = [authored_effect(item) for item in unlocked]
    elif role == "harvester":
        interval = round(profile["seconds"] * clamp(1 - 0.03 * steps, 0.75, 1.25), 2)
        analysis["effects"] = [
            effect("gather_" + resource, value=profile[resource], interval=interval)
            for resource in ("wood", "gold") if resource in profile
        ]
    elif role == "adjective":
        properties = dict(profile["effect"])
        properties["value"] = round(properties["value"] * clamp(1 + 0.05 * steps, 0.75, 1.25), 2)
        analysis["effects"] = [authored_effect(properties)]
        analysis["agreement_bonus_percent"] = 25
        analysis["mod_slots"] = 1
    elif role == "participle":
        analysis["effects"] = [participle_effect(profile["participle"], score, passive)]
        analysis["mod_slots"] = 1
    else:
        analysis["effects"] = [spell_effect(profile["spell"], score)]
        analysis["charges"] = 1
    return analysis


def build_dictionary(source, prices):
    from pymorphy3 import MorphAnalyzer

    analyzer = MorphAnalyzer(lang="ru")
    forms = {}
    levels = {}
    seen_sources = set()
    abbreviations = source.get("lexical_abbreviations", {})
    for source_type, pos in SOURCE_POS.items():
        for group, profile in source[source_type].items():
            if source_type == "tower" and len(profile["effects"]) != 4:
                raise ValueError(f"Для профиля {group} требуется четыре бонуса башни")
            for lemma in profile["words"].split():
                if not WORD_SHAPE.fullmatch(lemma):
                    raise ValueError(f"Недопустимая начальная форма {lemma!r}")
                source_key = (pos, lemma)
                if source_key in seen_sources:
                    raise ValueError(f"Повтор профиля для {lemma!r} ({pos})")
                seen_sources.add(source_key)
                baseline = word_price(lemma, prices)
                lexeme = exact_lexeme(analyzer, lemma, pos, abbreviations.get(lemma) if pos == "NOUN" else None)
                if not lexeme:
                    raise ValueError(f"У {lemma!r} нет допустимых словоформ")
                if pos == "NOUN":
                    levels[lemma.upper()] = {"price": baseline, "building_type": source_type}
                for form, interpretations in lexeme.items():
                    score = word_price(form, prices)
                    entry = forms.setdefault(form.upper(), {"price": score, "analyses": []})
                    for (role, passive), grammars in roles_for_form(source_type, interpretations).items():
                        analysis = make_analysis(lemma, group, role, passive, grammars, profile, score, baseline)
                        entry["analyses"].append(analysis)
    forms = {word: entry for word, entry in sorted(forms.items()) if entry["analyses"]}
    analysis_counts = Counter(a["type"] for entry in forms.values() for a in entry["analyses"])
    return {
        "schema_version": 1,
        "data_version": "1.0",
        "field_effect_scale": FIELD_EFFECT_SCALE,
        "source": {
            "name": "OpenCorpora", "package": "pymorphy3-dicts-ru",
            "package_version": "2.4.417150.4580142", "revision": 417150, "license": "CC-BY-SA-3.0",
        },
        "summary": {
            "catalogue_analyses": len(seen_sources), "forms": len(forms), "level_words": len(levels),
            "lemmas": len({lemma for _, lemma in seen_sources}),
            "analyses_by_type": dict(analysis_counts),
        },
        "letter_prices": prices,
        "level_words": dict(sorted(levels.items())),
        "words": forms,
    }


def write_csv(dictionary, path):
    headings = ["Слово", "Начальная форма", "Тип", "Цена", "Эффекты", "Эффект в ряду построек", "Грамматика"]
    with path.open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.writer(stream, delimiter=";")
        writer.writerow(headings)
        for word, entry in dictionary["words"].items():
            map_effects = " · ".join(item["label"] for item in field_effects(entry))
            for analysis in entry["analyses"]:
                base = analysis.get("base")
                labels = [item["label"] for item in analysis["effects"]]
                if base:
                    labels.insert(0, f'База: {base["attack_damage"]} урона, {base["max_hp"]} ХП')
                if agreement := analysis.get("agreement_bonus_percent"):
                    labels.append(f"Согласование: +{agreement}% к моду")
                writer.writerow([
                    word, analysis["lemma"], analysis["type_label"], entry["price"],
                    " · ".join(labels), map_effects, " | ".join(analysis["grammar"]),
                ])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("catalogue", type=Path)
    parser.add_argument("letter_prices", type=Path)
    parser.add_argument("json_output", type=Path)
    parser.add_argument("csv_output", type=Path)
    args = parser.parse_args()
    with args.catalogue.open("rb") as stream:
        source = tomllib.load(stream)
    dictionary = build_dictionary(source, load_prices(args.letter_prices))
    args.json_output.write_text(
        json.dumps(dictionary, ensure_ascii=False, separators=(",", ":")) + "\n", encoding="utf-8"
    )
    write_csv(dictionary, args.csv_output)
    print(json.dumps(dictionary["summary"], ensure_ascii=False))


if __name__ == "__main__":
    main()
