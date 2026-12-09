#!/usr/bin/env python3
"""Install Serach's recorded sentences (Charon, owner choice 2026-12-09) into the game and write their index.

usage: serach_voice_index.py --manifest serach-vo-manifest.json --wav-dir <folder of delivered WAVs> --out-dir <project>/Assets/Resources/ARE/Voice/Serach

Every delivered WAV must be named after a manifest sentence (VO_DE_SERACH_<scene>_<nnn>_v<take>.wav) and be mono,
16 bit, 24 kHz like the casting run, and hold audible sound. Deliveries may come in parts: takes already installed in
the output folder stay, and of several takes of one sentence (installed or delivered) the highest wins. The manifest's
texts must still match their checksums and hold no tab or line break. The chosen WAVs are copied unchanged (Unity
compresses them to Vorbis on import) and serach-voice-index.txt lists "<clip>\t<sentence>" in manifest order; the game
speaks a page only when every sentence on it is listed. Anything refused writes nothing. The output folder is private
game content and never committed, and never the delivery folder itself.
"""
import argparse, array, hashlib, json, os, re, shutil, sys, wave

INDEX_NAME = "serach-voice-index.txt"
NAME = re.compile(r"^(VO_DE_SERACH_[A-Z]+\d+_\d{3})_v(\d{2})\.wav$")
FORMAT = (1, 2, 24000)  # channels, bytes per sample, sample rate
AUDIBLE_PEAK = 328  # 1 % of full scale: below that a recording counts as silent


def check_recording(path, name):
    """Mono, 16 bit, 24 kHz, not empty and audible; otherwise the whole run is refused."""
    with wave.open(path, "rb") as w:
        found = (w.getnchannels(), w.getsampwidth(), w.getframerate())
        if found != FORMAT or w.getnframes() == 0:
            sys.exit("%s: expected mono 16 bit 24 kHz with sound, found %s" % (name, found))
        samples = array.array("h", w.readframes(w.getnframes()))
    if sys.byteorder == "big":
        samples.byteswap()
    if max((abs(v) for v in samples), default=0) < AUDIBLE_PEAK:
        sys.exit("%s: the recording is silent" % name)


def collect(folder, by_stem, takes, source):
    """Add every sentence take of a folder; the highest take of a sentence wins."""
    for name in sorted(os.listdir(folder)):
        if not name.lower().endswith(".wav"):
            continue
        match = NAME.match(name)
        if not match or match.group(1) not in by_stem:
            sys.exit("Not a sentence of the manifest: " + os.path.join(folder, name))
        check_recording(os.path.join(folder, name), name)
        stem, take = match.group(1), int(match.group(2))
        if stem not in takes or take > takes[stem][0]:
            takes[stem] = (take, name, source)


def build(manifest_path, wav_dir, out_dir):
    if os.path.realpath(wav_dir) == os.path.realpath(out_dir):
        sys.exit("The output folder must not be the delivery folder")
    lines = json.load(open(manifest_path, encoding="utf-8"))["lines"]
    by_stem = {}
    for line in lines:
        if hashlib.sha256(line["text"].encode("utf-8")).hexdigest() != line["text_sha256"]:
            sys.exit("Manifest text no longer matches its checksum: " + line["asset_id"])
        if any(c in line["text"] for c in "\t\r\n"):
            sys.exit("Manifest text holds a tab or line break: " + line["asset_id"])
        stem = os.path.basename(line["output_path"]).rsplit("_v", 1)[0]
        by_stem[stem] = line
    takes = {}
    if os.path.isdir(out_dir):
        collect(out_dir, by_stem, takes, out_dir)  # earlier partial deliveries stay installed
    collect(wav_dir, by_stem, takes, wav_dir)
    os.makedirs(out_dir, exist_ok=True)
    for old in os.listdir(out_dir):  # only a higher take of the same sentence replaces an installed one
        if NAME.match(old) and takes[NAME.match(old).group(1)][1] != old:
            os.remove(os.path.join(out_dir, old))
            if os.path.exists(os.path.join(out_dir, old + ".meta")):
                os.remove(os.path.join(out_dir, old + ".meta"))
    rows = []
    for line in lines:
        stem = os.path.basename(line["output_path"]).rsplit("_v", 1)[0]
        if stem in takes:
            _, name, source = takes[stem]
            if source != out_dir:
                shutil.copyfile(os.path.join(source, name), os.path.join(out_dir, name))
            rows.append(name[:-4] + "\t" + line["text"])
    with open(os.path.join(out_dir, INDEX_NAME), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(rows) + ("\n" if rows else ""))
    pages = {}
    for line in lines:
        stem = os.path.basename(line["output_path"]).rsplit("_v", 1)[0]
        pages.setdefault(line["source_line_id"], []).append(stem in takes)
    return {"present": len(takes), "missing": len(by_stem) - len(takes),
            "complete_pages": [p for p, v in pages.items() if all(v)],
            "partial_pages": [p for p, v in pages.items() if any(v) and not all(v)]}


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--manifest", required=True)
    parser.add_argument("--wav-dir", required=True)
    parser.add_argument("--out-dir", required=True)
    args = parser.parse_args()
    report = build(args.manifest, args.wav_dir, args.out_dir)
    print(json.dumps({k: (v if isinstance(v, int) else len(v)) for k, v in report.items()}))
    print("partial pages (stay silent):", ", ".join(report["partial_pages"]) or "none")


if __name__ == "__main__":
    main()
