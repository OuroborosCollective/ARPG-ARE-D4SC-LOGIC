"""Compare private camera captures produced by RegionalJourneyReview (Python 3 + Pillow)."""
import argparse
import hashlib
import io
import json
import math
import re
import tempfile
import xml.etree.ElementTree as ET
import zlib
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFont


CAPTURE_WIDTH, CAPTURE_HEIGHT = 960, 600
MAX_CHANNEL_DELTA_THRESHOLD = 10
LANDMARKS = "AschepassLandmarksFollowTheRealChapterJourney"
STORE = "AschepassStoreAndCryptFollowTheSavedInvestigation"
CASES = dict.fromkeys(("krypta", "aschengrenze", "aschestrasse", "muehle"), LANDMARKS)
CASES.update(dict.fromkeys(("speicher", "verborgene-krypta"), STORE))
PNG_FIELDS = {"Spielkamera": "gameCameraPngSha256", "Detail": "detailPngSha256", "Bestand": "baselinePngSha256"}
CONFIG = ("area", "placement", "unity", "device", "renderApi", "renderPipeline", "qualityLevel", "colorSpace",
          "scenePath", "sceneGuid", "simulationTick", "socialClockTick", "core", "width", "height",
          "detailCameraPosition", "detailCameraRotation", "detailCameraFov", "lighting", "lodBias", "x", "y", "z")


REQUIRED_MANIFEST_FIELDS = frozenset((*CONFIG, *PNG_FIELDS.values(), "sourceIdentity",
                                      "pixels", "changed", "repeated", "playModeFrame"))


def sha256(data):
    return hashlib.sha256(data).hexdigest()


def read_case(xml, area, marker):
    data = xml.read_bytes()
    name = "AreArpg.PlayMode.Tests.EntryJourneyRuntimeTests." + CASES[area]
    try:
        run = ET.fromstring(data)
    except (ET.ParseError, LookupError, ValueError) as exc:
        raise ValueError(f"Cannot parse NUnit XML {xml}: {exc}") from exc
    if run.tag != "test-run":
        raise ValueError(f"Expected NUnit test-run at the root of {xml}")
    cases = [case for case in run.iter("test-case") if case.get("fullname") == name]
    if len(cases) != 1 or cases[0].get("result") != "Passed":
        raise ValueError(f"Expected one passed {name} in {xml}")
    # A result can only be a direct child of the run or descend through suites.
    # Keep the document-wide uniqueness check above for misplaced duplicates.
    parents = {child: parent for parent in run.iter() for child in parent}
    ancestor = parents[cases[0]]
    while ancestor.tag == "test-suite":
        ancestor = parents[ancestor]
    if ancestor is not run:
        raise ValueError(f"Test case is outside the NUnit result hierarchy: {xml}")
    outputs = cases[0].findall("output")
    if len(outputs) != 1:
        raise ValueError(f"Expected one native output for {name} in {xml}")
    if len(outputs[0]):
        raise ValueError(f"Expected one plain-text native output for {name} in {xml}")
    # One journey test can capture several regions, but each region has one receipt.
    region_markers = [
        line for line in (outputs[0].text or "").splitlines()
        if line.split(maxsplit=2)[:2] == ["ASHEN_REGION_NOTE", area]
    ]
    if region_markers != [marker]:
        raise ValueError(f"Native test output does not bind this manifest unambiguously: {xml}")
    return {"xmlSha256": sha256(data), "case": name}


def peak_channel_delta(left, right):
    """Mirror the capture's maximum absolute RGB channel delta."""
    r, g, b = ImageChops.difference(left, right).split()
    return ImageChops.lighter(ImageChops.lighter(r, g), b)


def difference(left, right):
    mask = peak_channel_delta(left, right).point(lambda v: 255 if v > MAX_CHANNEL_DELTA_THRESHOLD else 0)
    return mask, mask.histogram()[255]


def is_finite_number(value):
    if type(value) not in (int, float):
        return False
    try:
        return math.isfinite(value)
    except OverflowError:
        return False


def validate_lighting(lighting):
    # Match RegionLighting in RegionalJourneyReview.cs, including Unity Color and Quaternion shapes.
    groups = (
        (("ambientMode", "fogMode"), lambda value: isinstance(value, str) and value.strip()),
        (("fogEnabled", "sunEnabled"), lambda value: type(value) is bool),
        (("ambientIntensity", "fogDensity", "fogStart", "fogEnd", "sunIntensity"), is_finite_number),
    )
    vectors = {"ambientLight": "rgba", "fogColor": "rgba", "sunColor": "rgba", "sunRotation": "xyzw"}
    fields = set(vectors).union(*(names for names, _ in groups))
    if not isinstance(lighting, dict) or lighting.keys() != fields:
        raise ValueError("Missing or unexpected native lighting fields")
    for names, valid in groups:
        for name in names:
            if not valid(lighting[name]):
                raise ValueError(f"Invalid native lighting {name}")
    for name, axes in vectors.items():
        value = lighting[name]
        if not isinstance(value, dict) or value.keys() != set(axes) or not all(map(is_finite_number, value.values())):
            raise ValueError(f"Invalid native lighting {name}")
    # The producer records a Transform rotation or Quaternion.identity.
    if not any(lighting["sunRotation"].values()):
        raise ValueError("Invalid native lighting sunRotation: zero quaternion")


def unique_manifest_fields(pairs):
    fields = {}
    for key, value in pairs:
        if key in fields:
            raise ValueError(f"Duplicate manifest field: {key}")
        fields[key] = value
    return fields


def rgb24_scanline_size(width, height, interlace, view):
    if interlace == 0:
        return height * (1 + 3 * width)
    if interlace != 1:
        raise ValueError(f"Invalid Unity PNG: {view} has an unknown interlace method")
    # Adam7 stores seven reduced images. Each nonempty row has its own filter byte.
    passes = ((0, 0, 8, 8), (4, 0, 8, 8), (0, 4, 4, 8), (2, 0, 4, 4),
              (0, 2, 2, 4), (1, 0, 2, 2), (0, 1, 1, 2))
    return sum(((height - y + dy - 1) // dy) * (1 + 3 * ((width - x + dx - 1) // dx))
               for x, y, dx, dy in passes if x < width and y < height)


def validate_png_chunks(png, view, width, height):
    # Pillow's verify() stops at the IEND header without reading its CRC.
    # Walk chunk boundaries so a second IEND cannot hide an earlier one.
    offset = 8  # PNG signature
    seen_idat = False
    seen_palette = False
    previous_kind = None
    image_data = zlib.decompressobj()
    remaining = rgb24_scanline_size(width, height, png[28], view)
    while offset + 12 <= len(png):
        length = int.from_bytes(png[offset:offset + 4], "big")
        kind = png[offset + 4:offset + 8]
        # Chunk types consist of four ASCII letters; the decoder can ignore other names.
        if not kind.isalpha():
            raise ValueError(f"Invalid Unity PNG: {view} has an invalid chunk type {kind!r}")
        # PNG marks critical chunks with a clear bit 5 in the first type byte.
        # A decoder cannot interpret the image when a critical chunk is unknown.
        if not kind[0] & 0x20 and kind not in (b"IHDR", b"PLTE", b"IDAT", b"IEND"):
            raise ValueError(f"Invalid Unity PNG: {view} contains an unknown critical chunk {kind!r}")
        # Pillow identifies APNG before IDAT; misplaced animation chunks may go unnoticed.
        if kind in (b"acTL", b"fcTL", b"fdAT"):
            raise ValueError(f"Invalid Unity PNG: {view} contains animation chunk {kind!r}")
        # Pillow accepts an oversized IHDR and ignores duplicates after IDAT.
        if kind == b"IHDR":
            if offset != 8 or length != 13:
                raise ValueError(f"Invalid Unity PNG: {view} has an invalid IHDR chunk")
            # The compression method is byte 10 of IHDR's payload; Pillow can ignore it.
            if png[offset + 18:offset + 19] != b"\x00":
                raise ValueError(f"Invalid Unity PNG: {view} has an unknown IHDR compression method")
        if kind == b"PLTE":
            # Truecolor permits one suggested palette of 1–256 RGB triplets before IDAT.
            if seen_palette or seen_idat or not 3 <= length <= 256 * 3 or length % 3:
                raise ValueError(f"Invalid Unity PNG: {view} has an invalid PLTE chunk")
            seen_palette = True
        if kind == b"IDAT":
            if seen_idat and previous_kind != b"IDAT":
                raise ValueError(f"Invalid Unity PNG: {view} contains nonconsecutive IDAT chunks")
            seen_idat = True
            if not image_data.eof:
                try:
                    remaining -= len(image_data.decompress(
                        memoryview(png)[offset + 8:offset + 8 + length], remaining + 1))
                except zlib.error as exc:
                    raise ValueError(f"Invalid Unity PNG: {view} has invalid Zlib image data") from exc
                if remaining < 0:
                    raise ValueError(f"Invalid Unity PNG: {view} has excess scanline data")
        if kind == b"tRNS":
            # Truecolor PNG can mark an RGB color as transparent without an alpha channel.
            raise ValueError(f"Invalid Unity PNG: {view} contains transparency (tRNS)")
        if kind == b"IEND":
            # IEND has no payload and has a fixed CRC.
            if png[offset:] == b"\x00\x00\x00\x00IEND\xae\x42\x60\x82":
                # Pillow can read the pixels without reaching the Zlib checksum.
                if not image_data.eof:
                    raise ValueError(f"Invalid Unity PNG: {view} has incomplete Zlib image data")
                if remaining:
                    raise ValueError(f"Invalid Unity PNG: {view} has incomplete scanline data")
                return
            break
        previous_kind = kind
        offset += 12 + length
    raise ValueError(f"Invalid Unity PNG: {view} has an invalid IEND chunk")


def read_capture_metadata(directory, area, identity, xml):
    if not re.fullmatch(r"[0-9a-f]{40}:[0-9a-f]{64}", identity):
        raise ValueError("Expected a full Git SHA and source-diff SHA256, separated by ':'")
    manifest = directory / f"{area}.json"
    data = manifest.read_bytes()
    try:
        note = json.loads(data, object_pairs_hook=unique_manifest_fields)
    except (ValueError, RecursionError) as exc:
        raise ValueError(f"Cannot parse capture manifest {manifest}: {exc}") from exc
    if not isinstance(note, dict):
        raise ValueError(f"Expected a JSON object in capture manifest: {manifest}")
    missing = REQUIRED_MANIFEST_FIELDS - note.keys()
    if missing:
        raise ValueError(f"Missing fields in capture manifest {manifest}: {', '.join(sorted(missing))}")
    if note["sourceIdentity"] != identity or note["area"] != area:
        raise ValueError(f"Capture does not match requested revision and area: {directory}")
    digest = sha256(data)
    receipt = read_case(xml, area, f"ASHEN_REGION_NOTE {area} {identity} {digest}")
    config = {key: note[key] for key in CONFIG}
    # FrameNote serializes these as integers; Python equality also accepts equivalent floats.
    for field in ("width", "height", "pixels", "changed"):
        if type(note[field]) is not int:
            raise ValueError(f"Expected a native integer for {field}")
    if ((config["width"], config["height"]) != (CAPTURE_WIDTH, CAPTURE_HEIGHT)
            or note["pixels"] != CAPTURE_WIDTH * CAPTURE_HEIGHT):
        raise ValueError("Capture dimensions differ from the native regional camera contract")
    for field in ("unity", "placement", "device", "renderApi", "renderPipeline", "qualityLevel", "colorSpace"):
        if not isinstance(config[field], str) or not config[field].strip():
            raise ValueError(f"Missing native capture condition: {field}")
    scene_path, scene_guid = config["scenePath"], config["sceneGuid"]
    if not isinstance(scene_path, str):
        raise ValueError("Invalid native scenePath")
    # The producer only looks up a GUID in the Editor and only for a scene with a path.
    if not isinstance(scene_guid, str) or (scene_guid and (
            not scene_path or not re.fullmatch(r"[0-9a-fA-F]{32}", scene_guid))):
        raise ValueError("Invalid native sceneGuid")
    for field, axes in (("detailCameraPosition", "xyz"), ("detailCameraRotation", "xyzw")):
        coords = config[field]
        if not isinstance(coords, dict) or coords.keys() != set(axes) or not all(map(is_finite_number, coords.values())):
            raise ValueError(f"Invalid native camera {field}")
    # Unity records a Transform rotation; a zero quaternion cannot represent one.
    if not any(config["detailCameraRotation"].values()):
        raise ValueError("Invalid native camera detailCameraRotation: zero quaternion")
    for axis in "xyz":
        if not is_finite_number(config[axis]):
            raise ValueError(f"Invalid native focus coordinate {axis}")
    fov = config["detailCameraFov"]
    if not is_finite_number(fov) or not 0 < fov < 180:
        raise ValueError("Invalid native camera detailCameraFov")
    core = config["core"]
    if not isinstance(core, str) or not re.fullmatch(r"[0-9a-fA-F]{16}", core):
        raise ValueError("Invalid native world identity")
    # RegionalJourneyReview formats both UInt64 clocks with the invariant culture.
    for field in ("simulationTick", "socialClockTick"):
        tick = config[field]
        if (not isinstance(tick, str) or not re.fullmatch(r"0|[1-9][0-9]{0,19}", tick)
                or int(tick) > 2**64 - 1):
            raise ValueError(f"Invalid native clock: {field}")
    validate_lighting(config["lighting"])
    if not is_finite_number(config["lodBias"]) or config["lodBias"] <= 0:
        raise ValueError("Invalid native lodBias readback")
    if type(note["playModeFrame"]) is not int or note["playModeFrame"] < 0:
        raise ValueError("Missing native frame readback")
    # Match ChapterFrame's isolation check; the unpublished repeat frame cannot be recalculated.
    count = note["changed"]
    if count > note["pixels"]:
        raise ValueError(f"Changed pixel count exceeds frame size in {directory}")
    repeated = note["repeated"]
    if type(repeated) is not int or repeated < 0 or count <= 2 * repeated:
        raise ValueError(f"Invalid native repeat pixel count in {directory}")
    if count <= 100:
        raise ValueError(f"Native detail isolation changed too few pixels in {directory}")
    for field in PNG_FIELDS.values():
        value = note[field]
        if not isinstance(value, str) or not re.fullmatch(r"[0-9a-f]{64}", value):
            raise ValueError(f"Invalid PNG digest for {field} in {manifest}")
    receipt.update(sourceIdentity=identity, manifestSha256=digest, playModeFrame=note["playModeFrame"],
                   images={k: note[v] for k, v in PNG_FIELDS.items()},
                   detailOnOffChangedPixels=note["changed"], sameViewRepeatChangedPixels=note["repeated"])
    capture_fields = {field: note[field] for field in REQUIRED_MANIFEST_FIELDS}
    return config, receipt, capture_fields


def load_detail_image(directory, area, config, receipt):
    images = {}
    for view, digest in receipt["images"].items():
        path = directory / f"{area}-{view}.png"
        png = path.read_bytes()
        if sha256(png) != digest:
            raise ValueError(f"{area}-{view}.png digest mismatch")
        # Check the fixed native dimensions before Pillow interprets the header.
        # The first PNG chunk (IHDR) contains width, height, bit depth and color type.
        if (png[:8] != b"\x89PNG\r\n\x1a\n" or png[12:16] != b"IHDR"
                or int.from_bytes(png[16:20], "big") != config["width"]
                or int.from_bytes(png[20:24], "big") != config["height"]
                or png[24:26] != bytes((8, 2))):
            raise ValueError(f"Unexpected Unity RGB24 PNG: {view}")
        try:
            image = Image.open(io.BytesIO(png))
        except (OSError, SyntaxError) as exc:
            raise ValueError(f"Cannot open Unity PNG: {path}") from exc
        with image:
            if (image.get_format_mimetype() != "image/png" or image.mode != "RGB"
                    or image.size != (config["width"], config["height"])):
                raise ValueError(f"Unexpected Unity RGB24 PNG: {view}")
            # Decoding pixels alone does not check the PNG image-data chunk CRCs.
            try:
                image.verify()
            except (SyntaxError, OSError) as exc:
                raise ValueError(f"Invalid Unity PNG: {view}") from exc
            validate_png_chunks(png, view, image.width, image.height)
        # Pillow requires reopening the image after verify() before reading its pixels.
        try:
            with io.BytesIO(png) as stream, Image.open(stream) as image:
                image.load()
            # Leaving Pillow's context releases the file, keeping the decoded pixels.
            if view != "Spielkamera":
                images[view] = image
        except OSError as exc:
            raise ValueError(f"Cannot decode Unity PNG: {path}: {exc}") from exc
    # The native count check does not display a mask.
    histogram = peak_channel_delta(images["Detail"], images["Bestand"]).histogram()
    count = sum(histogram[MAX_CHANNEL_DELTA_THRESHOLD + 1:])
    if count != receipt["detailOnOffChangedPixels"]:
        raise ValueError(f"Native detail-on/off pixel count disagrees in {directory}")
    return images["Detail"]


def compare(before, after, area, before_source, after_source, before_xml, after_xml, output, roi=None):
    if not output.parent.is_dir():
        raise ValueError(f"Output parent must be an existing directory: {output.parent}")
    if output.is_symlink() or output.exists():
        raise ValueError(f"Choose a new output directory: {output}")
    full_frame = (0, 0, CAPTURE_WIDTH, CAPTURE_HEIGHT)
    x, y, w, h = roi or full_frame
    if x < 0 or y < 0 or w < 1 or h < 1 or x + w > CAPTURE_WIDTH or y + h > CAPTURE_HEIGHT:
        raise ValueError("ROI outside the captured image")
    a, first, before_note = read_capture_metadata(before, area, before_source, before_xml)
    b, second, after_note = read_capture_metadata(after, area, after_source, after_xml)
    mismatch = [field for field in CONFIG if a[field] != b[field]]
    if mismatch:
        raise ValueError("Capture conditions differ: " + ", ".join(mismatch))
    # Bind the exact manifest bytes to NUnit, but ignore formatting and extra fields for duplicate detection.
    if before_note == after_note:
        raise ValueError("Both arguments refer to the same capture")
    left = load_detail_image(before, area, a, first)
    right = load_detail_image(after, area, b, second)
    if (x, y, w, h) != full_frame:
        box = (x, y, x + w, y + h)
        left, right = left.crop(box), right.crop(box)
    mask, changed = difference(left, right)
    sources = (before_source, after_source)
    source_labels = tuple(source[:12] for source in sources)
    if source_labels[0] == source_labels[1]:
        # Distinguish captures made from different working trees at the same commit.
        source_labels = tuple(f"{source[:12]}:{source[41:53]}" for source in sources)
        if source_labels[0] == source_labels[1] and before_source != after_source:
            source_labels = sources
    labels = (f"Before {source_labels[0]}", f"After {source_labels[1]}",
              f"Pixels with RGB delta > {MAX_CHANNEL_DELTA_THRESHOLD}")
    font = ImageFont.load_default()
    panel_width = max(w, 180, max(font.getbbox(label)[2] for label in labels) + 4)
    sheet = Image.new("RGB", (panel_width * 3, h + 30))
    draw = ImageDraw.Draw(sheet)
    for i, (image, label) in enumerate(zip((left, right, mask), labels)):
        sheet.paste(image, (panel_width * i, 30))
        draw.text((panel_width * i + 2, 7), label, fill="white", font=font)
    if output.is_symlink() or output.exists():
        raise ValueError(f"Choose a new output directory: {output}")
    with tempfile.TemporaryDirectory(dir=output.parent) as tmp:
        result = Path(tmp) / "comparison"
        # This directory retains its mode after moving out of the private staging directory.
        result.mkdir(mode=0o700)
        picture = result / "comparison.png"
        sheet.save(picture)
        report = {"schema": "ashen.region-camera-diff.v1", "visualReview": "PENDING", "captureConfig": a,
                  "before": first, "after": second, "view": "Detail", "roiTopLeftXYWH": [x, y, w, h],
                  "changedPixels": changed, "comparedPixels": w * h, "maxChannelDeltaThreshold": MAX_CHANNEL_DELTA_THRESHOLD,
                  "sheetSha256": sha256(picture.read_bytes())}
        (result / "comparison.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
        result.rename(output)
    return report


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("area", choices=CASES)
    parser.add_argument("before", type=Path)
    parser.add_argument("after", type=Path)
    for which in ("before", "after"):
        parser.add_argument(f"--{which}-source", required=True, metavar="GIT_SHA:DIFF_SHA256")
        parser.add_argument(f"--{which}-xml", type=Path, required=True)
    parser.add_argument("--roi", type=int, nargs=4, metavar=("X", "Y", "WIDTH", "HEIGHT"))
    parser.add_argument("--output", type=Path, required=True, help="new directory for the private images and report")
    try:
        result = compare(**vars(parser.parse_args()))
    except (KeyError, TypeError, ValueError, OSError) as exc:
        parser.exit(1, f"Region comparison failed: {exc}\n")
    print(f"{result['changedPixels']}/{result['comparedPixels']} pixels changed. Visual review pending.")


if __name__ == "__main__":
    main()
