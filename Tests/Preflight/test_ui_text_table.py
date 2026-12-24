"""Static checks of the English menu table (owner decision 2026-12-17: menus, buttons, hints and options in English,
story later, proper names stay German), NOT Unity runtime tests."""
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RUNTIME = ROOT / "Assets/Scripts/Runtime"
TABLE = ROOT / "Assets/Resources/UiText.en.txt"
# Static label arrays that are translated where they are drawn (UiText.T(SkillLabels[i]) and so on).
ARRAYS = ("MenuTitles", "ArmorSlots", "TrinketSlots", "SkillLabels", "MenuLabels", "MasteryLabels", "NpcActionLabels")
PROPER_NAMES = ("Aschengrenze", "Aschenzoll", "Aschestraße", "Aschenchronik", "ASCHENCHRONIK", "Kinderkapelle", "Alte Mühle",
                "Mühlenpfad", "Ilyan", "Mara", "Dorn", "Orsel", "Serach", "Totenhain", "Aschenwacht")
GATHER_KEYS = ("Holzfällen", "Bergbau", "Hartfell pflücken", "übrig:",
               "hier ist alles abgeerntet – an der Glockenlaterne rasten", "nichts gefunden", "Hier ist nichts mehr zu holen.")
# Drawn through Core constants (HealingFlask labels and material names, the two rest labels) instead of literals.
LANTERN_KEYS = ("An der Glockenlaterne rasten", "An der Glockenlaterne rasten (E)", "Flasche verbessern",
                "Die Flasche ist ausgebaut.", "Flasche {0}/{1}", "Bernstein", "Raustein", "Raustein-Scherben",
                "Hartfell", "Hartfellleinen", "Hartfellleinen-Ummantelung")


def _table():
    entries, lines = {}, TABLE.read_text(encoding="utf-8").split("\n")
    for number, line in enumerate(lines, 1):
        if not line or line.startswith("#"):
            continue
        parts = line.split("\t")
        if len(parts) != 2 or not parts[0] or not parts[1]:
            raise AssertionError(f"UiText.en.txt line {number} is not 'German<TAB>English': {line!r}")
        if parts[0] in entries:
            raise AssertionError(f"UiText.en.txt line {number} repeats the key {parts[0]!r}")
        entries[parts[0]] = parts[1]
    return entries


def _wrapped_keys():
    keys = set()
    for path in sorted(RUNTIME.glob("*.cs")):
        text = path.read_text(encoding="utf-8")
        keys.update(re.findall(r'UiText\.T\("((?:[^"\\]|\\.)*)"\)', text))
        for name in ARRAYS:
            m = re.search(r"string\[\]\s+" + name + r"\s*=\s*\{([^}]*)\}", text)
            if m:
                keys.update(re.findall(r'"((?:[^"\\]|\\.)*)"', m.group(1)))
    return keys


class UiTextTableTests(unittest.TestCase):
    def test_dynamic_gather_labels_and_messages_have_english_entries(self):
        table = _table()
        self.assertEqual([], [key for key in GATHER_KEYS + LANTERN_KEYS if key not in table],
                         "dynamic Wildwood gather or lantern text falls back to German")

    def test_primary_herbalism_yield_has_a_translatable_display_name(self):
        # Review 2026-12-24 (CodeRabbit, #277): GatherYieldText shows UiText.T(MaterialName(kind)) in the Wildwood
        # result; the neutral name of the primary herb must be a table key, not the German enum spelling.
        crafting = (ROOT / "Assets/Scripts/Core/CraftingRules.cs").read_text(encoding="utf-8")
        herbalism = crafting.split("private static readonly Spot[][] Table", 1)[1].split("new[]", 2)[1].split("new[]", 1)[0]
        spots = re.findall(r"new Spot\(\(int\)MaterialKind\.(\w+),\s*\d+,\s*\d+,\s*(true|false)\)", herbalism)
        primary = [material for material, is_primary in spots if is_primary == "true"]
        self.assertEqual(["Ashenflieder"], primary, "the primary Herbalism spot changed; check its English name")
        flask = (ROOT / "Assets/Scripts/Core/HealingFlask.cs").read_text(encoding="utf-8")
        body = flask.split("public static string MaterialName(MaterialKind kind)", 1)[1].split("public static string ExcessReturnedLabel", 1)[0]
        names = dict(re.findall(r'case MaterialKind\.(\w+):\s*return "([^"]*)";', body))
        display = names.get(primary[0], primary[0])
        self.assertIn(display, _table(), f"the English gather result shows the untranslated name {display!r}")

    def test_every_wrapped_menu_text_has_an_english_line(self):
        table, keys = _table(), _wrapped_keys()
        self.assertGreater(len(keys), 300)
        missing = sorted(k for k in keys if k not in table)
        self.assertEqual([], missing, "German menu texts without an English line in UiText.en.txt")

    def test_every_label_array_is_found_and_translated_where_it_is_drawn(self):
        sources = "\n".join(p.read_text(encoding="utf-8") for p in sorted(RUNTIME.glob("*.cs")))
        for name in ARRAYS:
            self.assertRegex(sources, r"string\[\]\s+" + name + r"\s*=", name)
            self.assertIn("UiText.T(" + name + "[", sources, name + " is drawn untranslated")

    def test_proper_names_stay_german_in_english(self):
        for german, english in _table().items():
            for name in PROPER_NAMES:
                if name in german:
                    self.assertIn(name, english, f"{german!r} -> {english!r} must keep the name {name}")

    def test_english_keeps_line_breaks_and_rich_text_tags(self):
        for german, english in _table().items():
            # A German word hyphenated over two lines ("AUS-\\nWEICHEN") may be one short English word ("DODGE").
            breaks = lambda t: t.count("\\n") - t.count("-\\n")
            self.assertEqual(breaks(german), breaks(english), f"line breaks differ: {german!r}")
            self.assertEqual(re.findall(r"</?(?:b|size|color)\b[^>]*>", german), re.findall(r"</?(?:b|size|color)\b[^>]*>", english),
                             f"rich text tags differ: {german!r}")

    def test_chronicle_controls_and_hunger_choices_are_localized_at_draw_time(self):
        source = (RUNTIME / "HungerJourneyPresentation.cs").read_text(encoding="utf-8")
        page = source.split("private void DrawChroniclePage", 1)[1].split("private static string HungerChoiceLabel", 1)[0]
        for label in ("ASCHENCHRONIK - NUR BELEGTE ERLEBNISSE", "SPUREN", "AELTER", "NEUER", "Seite ",
                      "Noch keine selbst erlebte Tat und keine persoenlich gehoerte Aussage."):
            self.assertIn('UiText.T("' + label + '")', page)
        choices = source.split("private string HungerActionLabel", 1)[1].split("private bool PollHungerInput", 1)[0]
        self.assertNotRegex(choices, r'return\s+"[^"]+";')
        self.assertIn("UiText.T(HungerChoiceLabel(", source)

    def test_no_wrapped_text_is_frozen_in_a_constant_or_static_array(self):
        for path in sorted(RUNTIME.glob("*.cs")):
            for number, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
                if "UiText.T(" in line:
                    self.assertNotRegex(line, r"\bconst\b|static\s+readonly", f"{path.name}:{number} translates once at startup")


if __name__ == "__main__":
    unittest.main()
