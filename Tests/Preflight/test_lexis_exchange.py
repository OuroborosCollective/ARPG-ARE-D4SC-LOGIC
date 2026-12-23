"""The Lexis bridge never rewrites German or loses existing English translations."""
import importlib.util
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("lexis_exchange", ROOT / "Tools/Localization/lexis_exchange.py")
lexis = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(lexis)


class LexisExchangeTests(unittest.TestCase):
    def test_roundtrip_preserves_comments_whitespace_and_translation(self):
        text = "# header\nName\tName\nA\\nB\tX\\nY\n Fragment \t Part \n"
        rows = lexis.export_rows(lexis.read_table(text))
        self.assertEqual(text, lexis.merge_csv(text, rows))

    def test_new_reviewed_rows_added_blank_rows_do_not_erase(self):
        old = "Eintrag\tEntry\n"
        rows = lexis.export_rows(lexis.read_table(old), [{"de": "Neue Zeile", "sources": [["source.cs", 7]]}])
        rows[0]["en"] = ""
        rows[1]["en"] = "New line"
        self.assertEqual({"Eintrag": "Entry", "Neue Zeile": "New line"},
                         lexis.read_table(lexis.merge_csv(old, rows)))

    def test_source_and_placeholder_drift_rejected(self):
        with self.assertRaises(ValueError):
            lexis.merge_csv("A\tB\n", [{"Key": lexis.key("A"), "en": "B", "de": "changed", "Comment": ""}])
        with self.assertRaises(ValueError):
            lexis.verify_pair("Wert {0}", "Value")
        with self.assertRaises(ValueError):
            lexis.verify_pair("<b>Text</b>", "Text")
        with self.assertRaises(ValueError):
            lexis.verify_pair("A\nB", "X")

    def test_escaped_format_braces_are_not_arguments(self):
        with self.assertRaises(ValueError):
            lexis.verify_pair("{0} Wärme", "{{0}} Warmth")
        lexis.verify_pair("{{0}} Wert {1:0.##}", "{{0}} Value {1:0.##}")
        with self.assertRaises(ValueError):
            lexis.verify_pair("{0:0.##}", "{0:0}")

    def test_comment_prefix_is_not_a_valid_german_key(self):
        with self.assertRaises(ValueError):
            lexis.export_rows({}, [{"de": "#Titel"}])
        with self.assertRaises(ValueError):
            lexis.merge_csv("", [{"Key": lexis.key("#Titel"), "en": "Title", "de": "#Titel", "Comment": ""}])
        self.assertEqual({"Titel": "#Title"}, lexis.read_table(lexis.merge_csv("", [{"Key": lexis.key("Titel"), "en": "#Title", "de": "Titel", "Comment": ""}])))

    def test_duplicate_rows_are_rejected(self):
        row = {"Key": lexis.key("A"), "en": "B", "de": "A", "Comment": ""}
        with self.assertRaises(ValueError):
            lexis.merge_csv("", [row, row])


if __name__ == "__main__":
    unittest.main()
