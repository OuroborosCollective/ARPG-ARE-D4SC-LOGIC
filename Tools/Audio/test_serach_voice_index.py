"""Tests for serach_voice_index.py (run: python3 -m unittest Tools/Audio/test_serach_voice_index.py)."""
import hashlib, json, os, sys, tempfile, unittest, wave
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import serach_voice_index as svi  # noqa: E402


def line(asset, source, index, text):
    return {"asset_id": asset, "source_line_id": source, "sentence_index": index, "text": text,
            "text_sha256": hashlib.sha256(text.encode("utf-8")).hexdigest(), "output_path": "Serach/VO_DE_SERACH_" + asset + "_v01.wav"}


def write_wav(path, rate=24000, channels=1, width=2, frames=2400, silent=False):
    """A short 440 Hz tone (or silence) in the given format."""
    import math, struct
    peak = 0 if silent else 8000
    samples = [int(peak * math.sin(2 * math.pi * 440 * i / rate)) for i in range(frames)]
    data = b"".join(struct.pack("<h", v) * channels for v in samples) if width == 2 else bytes(frames * channels * width)
    with wave.open(path, "wb") as w:
        w.setnchannels(channels); w.setsampwidth(width); w.setframerate(rate); w.writeframes(data)


class SerachVoiceIndexTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory(); d = self.tmp.name
        self.manifest = os.path.join(d, "manifest.json"); self.wav = os.path.join(d, "wav"); self.out = os.path.join(d, "out")
        os.mkdir(self.wav)
        lines = [line("MEET01_001", "serach.meet.greeting", 1, "Halt."), line("MEET01_002", "serach.meet.greeting", 2, "Nicht wegen des Zauns."),
                 line("LORE01_001", "serach.lore.topics", 1, "Eine Flamme zeigt den Weg."), line("LORE01_002", "serach.lore.topics", 2, "Sie entscheidet nicht.")]
        json.dump({"lines": lines}, open(self.manifest, "w", encoding="utf-8"), ensure_ascii=False)

    def tearDown(self):
        self.tmp.cleanup()

    def test_copies_present_files_and_writes_the_index_in_manifest_order(self):
        for n in ["VO_DE_SERACH_MEET01_002_v01.wav", "VO_DE_SERACH_MEET01_001_v01.wav", "VO_DE_SERACH_LORE01_001_v01.wav"]:
            write_wav(os.path.join(self.wav, n))
        report = svi.build(self.manifest, self.wav, self.out)
        index = open(os.path.join(self.out, svi.INDEX_NAME), encoding="utf-8").read().splitlines()
        self.assertEqual(["VO_DE_SERACH_MEET01_001_v01\tHalt.", "VO_DE_SERACH_MEET01_002_v01\tNicht wegen des Zauns.",
                          "VO_DE_SERACH_LORE01_001_v01\tEine Flamme zeigt den Weg."], index)
        self.assertTrue(os.path.isfile(os.path.join(self.out, "VO_DE_SERACH_MEET01_001_v01.wav")))
        self.assertEqual(3, report["present"]); self.assertEqual(1, report["missing"])
        self.assertEqual(["serach.meet.greeting"], report["complete_pages"], "A page counts only with all its sentences")
        self.assertEqual(["serach.lore.topics"], report["partial_pages"])

    def test_refuses_unknown_names_and_wrong_formats(self):
        write_wav(os.path.join(self.wav, "VO_DE_SERACH_OTHER_001_v01.wav"))
        with self.assertRaises(SystemExit):
            svi.build(self.manifest, self.wav, self.out)
        os.remove(os.path.join(self.wav, "VO_DE_SERACH_OTHER_001_v01.wav"))
        write_wav(os.path.join(self.wav, "VO_DE_SERACH_MEET01_001_v01.wav"), rate=44100)
        with self.assertRaises(SystemExit):
            svi.build(self.manifest, self.wav, self.out)
        write_wav(os.path.join(self.wav, "VO_DE_SERACH_MEET01_001_v01.wav"), channels=2)
        with self.assertRaises(SystemExit):
            svi.build(self.manifest, self.wav, self.out)
        self.assertFalse(os.path.exists(os.path.join(self.out, svi.INDEX_NAME)), "Nothing is written when a file is refused")

    def test_refuses_a_manifest_whose_text_no_longer_matches_its_checksum(self):
        data = json.load(open(self.manifest, encoding="utf-8")); data["lines"][0]["text"] = "Halt!"
        json.dump(data, open(self.manifest, "w", encoding="utf-8"), ensure_ascii=False)
        write_wav(os.path.join(self.wav, "VO_DE_SERACH_MEET01_001_v01.wav"))
        with self.assertRaises(SystemExit):
            svi.build(self.manifest, self.wav, self.out)

    def test_a_take_v02_replaces_v01_of_the_same_sentence(self):
        write_wav(os.path.join(self.wav, "VO_DE_SERACH_MEET01_001_v01.wav")); write_wav(os.path.join(self.wav, "VO_DE_SERACH_MEET01_001_v02.wav"))
        svi.build(self.manifest, self.wav, self.out)
        index = open(os.path.join(self.out, svi.INDEX_NAME), encoding="utf-8").read().splitlines()
        self.assertEqual(["VO_DE_SERACH_MEET01_001_v02\tHalt."], index)
        self.assertFalse(os.path.exists(os.path.join(self.out, "VO_DE_SERACH_MEET01_001_v01.wav")))

    def test_a_partial_delivery_keeps_the_sentences_already_installed(self):
        # Deliveries arrive in parts (the remaining sentences follow later): an installed take stays and stays listed.
        write_wav(os.path.join(self.wav, "VO_DE_SERACH_MEET01_001_v01.wav"))
        svi.build(self.manifest, self.wav, self.out)
        os.remove(os.path.join(self.wav, "VO_DE_SERACH_MEET01_001_v01.wav"))
        write_wav(os.path.join(self.wav, "VO_DE_SERACH_MEET01_002_v01.wav"))
        report = svi.build(self.manifest, self.wav, self.out)
        index = open(os.path.join(self.out, svi.INDEX_NAME), encoding="utf-8").read().splitlines()
        self.assertEqual(["VO_DE_SERACH_MEET01_001_v01\tHalt.", "VO_DE_SERACH_MEET01_002_v01\tNicht wegen des Zauns."], index)
        self.assertTrue(os.path.isfile(os.path.join(self.out, "VO_DE_SERACH_MEET01_001_v01.wav")))
        self.assertEqual(["serach.meet.greeting"], report["complete_pages"])

    def test_a_stale_older_take_never_replaces_a_newer_installed_one(self):
        write_wav(os.path.join(self.wav, "VO_DE_SERACH_MEET01_001_v02.wav"))
        svi.build(self.manifest, self.wav, self.out)
        os.remove(os.path.join(self.wav, "VO_DE_SERACH_MEET01_001_v02.wav"))
        write_wav(os.path.join(self.wav, "VO_DE_SERACH_MEET01_001_v01.wav"))
        svi.build(self.manifest, self.wav, self.out)
        index = open(os.path.join(self.out, svi.INDEX_NAME), encoding="utf-8").read().splitlines()
        self.assertEqual(["VO_DE_SERACH_MEET01_001_v02\tHalt."], index)
        self.assertTrue(os.path.isfile(os.path.join(self.out, "VO_DE_SERACH_MEET01_001_v02.wav")))
        self.assertFalse(os.path.exists(os.path.join(self.out, "VO_DE_SERACH_MEET01_001_v01.wav")))

    def test_a_newer_take_in_a_later_delivery_replaces_the_installed_one_and_its_meta(self):
        write_wav(os.path.join(self.wav, "VO_DE_SERACH_MEET01_001_v01.wav"))
        svi.build(self.manifest, self.wav, self.out)
        open(os.path.join(self.out, "VO_DE_SERACH_MEET01_001_v01.wav.meta"), "w").close()
        os.remove(os.path.join(self.wav, "VO_DE_SERACH_MEET01_001_v01.wav"))
        write_wav(os.path.join(self.wav, "VO_DE_SERACH_MEET01_001_v02.wav"))
        svi.build(self.manifest, self.wav, self.out)
        self.assertEqual(["VO_DE_SERACH_MEET01_001_v02\tHalt."], open(os.path.join(self.out, svi.INDEX_NAME), encoding="utf-8").read().splitlines())
        self.assertFalse(os.path.exists(os.path.join(self.out, "VO_DE_SERACH_MEET01_001_v01.wav")))
        self.assertFalse(os.path.exists(os.path.join(self.out, "VO_DE_SERACH_MEET01_001_v01.wav.meta")))

    def test_refuses_the_delivery_folder_as_output(self):
        write_wav(os.path.join(self.wav, "VO_DE_SERACH_MEET01_001_v01.wav"))
        with self.assertRaises(SystemExit):
            svi.build(self.manifest, self.wav, os.path.join(self.wav, "."))
        self.assertFalse(os.path.exists(os.path.join(self.wav, svi.INDEX_NAME)))

    def test_refuses_a_silent_recording(self):
        write_wav(os.path.join(self.wav, "VO_DE_SERACH_MEET01_001_v01.wav"), silent=True)
        with self.assertRaises(SystemExit):
            svi.build(self.manifest, self.wav, self.out)
        self.assertFalse(os.path.exists(os.path.join(self.out, svi.INDEX_NAME)))

    def test_refuses_a_text_that_would_break_the_index_lines(self):
        for bad in ["Halt.\tNein.", "Halt.\nNein.", "Halt.\rNein."]:
            data = json.load(open(self.manifest, encoding="utf-8"))
            data["lines"][0]["text"] = bad; data["lines"][0]["text_sha256"] = hashlib.sha256(bad.encode("utf-8")).hexdigest()
            json.dump(data, open(self.manifest, "w", encoding="utf-8"), ensure_ascii=False)
            write_wav(os.path.join(self.wav, "VO_DE_SERACH_MEET01_001_v01.wav"))
            with self.assertRaises(SystemExit, msg=repr(bad)):
                svi.build(self.manifest, self.wav, self.out)
        self.assertFalse(os.path.exists(os.path.join(self.out, svi.INDEX_NAME)))


if __name__ == "__main__":
    unittest.main()
