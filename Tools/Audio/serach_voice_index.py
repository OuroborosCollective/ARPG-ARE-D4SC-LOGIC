#!/usr/bin/env python3
"""Install Serach's recorded sentences (Charon, owner choice 2026-12-09) into the game and write their index.

usage: serach_voice_index.py --manifest serach-vo-manifest.json --wav-dir <folder of delivered WAVs> --out-dir <project>/Assets/Resources/ARE/Voice/Serach

Every delivered WAV must be named after a manifest sentence (VO_DE_SERACH_<scene>_<nnn>_v<take>.wav) and be mono,
16 bit, 24 kHz like the casting run. Of several takes of one sentence the highest wins. The manifest's texts must still
match their checksums. The chosen WAVs are copied unchanged (Unity compresses them to Vorbis on import) and
serach-voice-index.txt lists "<clip>\t<sentence>" in manifest order; the game speaks a page only when every sentence on
it is listed. Anything refused writes nothing. The output folder is private game content and never committed.
"""
import argparse, hashlib, json, os, re, shutil, sys, wave

INDEX_NAME = "serach-voice-index.txt"
NAME = re.compile(r"^(VO_DE_SERACH_[A-Z]+\d+_\d{3})_v(\d{2})\.wav$")
FORMAT = (1, 2, 24000)  # channels, bytes per sample, sample rate


def build(manifest_path, wav_dir, out_dir):
    lines = json.load(open(manifest_path, encoding="utf-8"))["lines"]
    by_stem = {}
    for line in lines:
        if hashlib.sha256(line["text"].encode("utf-8")).hexdigest() != line["text_sha256"]:
            sys.exit("Manifest text no longer matches its checksum: " + line["asset_id"])
        stem = os.path.basename(line["output_path"]).rsplit("_v", 1)[0]
        by_stem[stem] = line
    takes = {}
    for name in sorted(os.listdir(wav_dir)):
        if not name.lower().endswith(".wav"):
            continue
        match = NAME.match(name)
        if not match or match.group(1) not in by_stem:
            sys.exit("Not a sentence of the manifest: " + name)
        with wave.open(os.path.join(wav_dir, name), "rb") as w:
            found = (w.getnchannels(), w.getsampwidth(), w.getframerate())
            if found != FORMAT or w.getnframes() == 0:
                sys.exit("%s: expected mono 16 bit 24 kHz with sound, found %s" % (name, found))
        stem, take = match.group(1), int(match.group(2))
        if stem not in takes or take > takes[stem][0]:
            takes[stem] = (take, name)
    os.makedirs(out_dir, exist_ok=True)
    for old in os.listdir(out_dir):  # a newer take replaces an older one; the folder only holds this delivery
        if NAME.match(old) and (NAME.match(old).group(1) not in takes or takes[NAME.match(old).group(1)][1] != old):
            os.remove(os.path.join(out_dir, old))
            if os.path.exists(os.path.join(out_dir, old + ".meta")):
                os.remove(os.path.join(out_dir, old + ".meta"))
    rows = []
    for line in lines:
        stem = os.path.basename(line["output_path"]).rsplit("_v", 1)[0]
        if stem in takes:
            name = takes[stem][1]
            shutil.copyfile(os.path.join(wav_dir, name), os.path.join(out_dir, name))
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
