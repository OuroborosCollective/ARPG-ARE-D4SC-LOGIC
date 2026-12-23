"""The Lexis bridge never rewrites German or loses existing English translations."""
import importlib.util
import io
import tempfile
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

    def test_unicode_line_separator_stays_inside_key(self):
        text = "\u2028Name\tName\n"
        self.assertEqual(text, lexis.merge_csv(text, lexis.export_rows(lexis.read_table(text))))

    def test_duplicate_header_and_wrong_width_rejected(self):
        with self.assertRaises(ValueError):
            lexis.read_csv_rows(io.StringIO("Key,en,de,Comment,en\nk,First,A,,Second\n"))
        with self.assertRaises(ValueError):
            lexis.read_csv_rows(io.StringIO("Key,en,de,Comment\nk,E,A\n"))
        self.assertEqual("E", lexis.read_csv_rows(io.StringIO("de,Key,Comment,en\nA,k,,E\n"))[0]["en"])

    def test_publish_is_exclusive_and_cleans_failed_write(self):
        with tempfile.TemporaryDirectory() as directory:
            dest = Path(directory) / "output"
            def fail(stream):
                stream.write("partial")
                raise OSError("simulated failure")
            with self.assertRaises(OSError):
                lexis.publish_text(dest, fail, "")
            self.assertEqual([], list(dest.parent.iterdir()))
            lexis.publish_text(dest, lambda stream: stream.write("complete"), "")
            with self.assertRaises(FileExistsError):
                lexis.publish_text(dest, lambda stream: stream.write("replacement"), "")
            self.assertEqual("complete", dest.read_text())
            self.assertEqual([dest], list(dest.parent.iterdir()))

    def test_duplicate_rows_are_rejected(self):
        row = {"Key": lexis.key("A"), "en": "B", "de": "A", "Comment": ""}
        with self.assertRaises(ValueError):
            lexis.merge_csv("", [row, row])


if __name__ == "__main__":
    unittest.main()
