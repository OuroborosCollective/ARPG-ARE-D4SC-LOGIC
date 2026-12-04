#!/usr/bin/env python3
"""Read the actual Unity WFH1 resource vertices and measure neighbours against the walked route."""
import argparse
import hashlib
import json
import math
import struct
from pathlib import Path

# Bearings refer to playable paths, in degrees clockwise from world +Z. One matching
# object of each requested kind must exist at the site; the compilation report supplies
# only triangle allocation, never the expected angle or measured vertex coordinates.
ROUTE = {
    'freight': [('village', 270)],
    'fjord_harbour': [('village', 270), ('toll', 90)],
    'fjord_village': [('fjord_keep', 0), ('toll', 90)],
    'fjord_road': [('fjord_keep', 0), ('village', 180)],
    'fjord_bailey': [('village', 180)],
}


def measure(payload, start, count):
    if start < 0 or count <= 0 or (start + count) * 48 + 8 > len(payload):
        raise ValueError('Landmark triangle interval is outside the resource')
    abscissa = ordinate = 0.0
    low, high = math.inf, -math.inf
    region = memoryview(payload)[8 + start * 48 : 8 + (start + count) * 48]
    for x, y, z in struct.iter_unpack('<fff4x', region):
        if not all(map(math.isfinite, (x, y, z))):
            raise ValueError('Non-finite Unity geometry')
        abscissa += x
        ordinate += z
        low, high = min(low, y), max(high, y)
    return math.degrees(math.atan2(abscissa, ordinate)) % 360, high - low, math.hypot(abscissa, ordinate) / (count * 3)


# Independently recompiled from the existing deterministic forest sources. The digest ties
# the allocation below to the specific shipped byte stream, so a changed historical resource
# cannot be mistaken for the measured baseline.
FOREST = {
    'sha256': 'a1d36644ecb3ef31fda81e3ca0339eb7e03e7e37a1dd7df709cf14e12d1a82bf',
    'objects': [
        {'kind': 'toll', 'firstTriangle': 22242, 'triangleCount': 2084},
        {'kind': 'bear_den', 'firstTriangle': 24326, 'triangleCount': 1068},
        {'kind': 'mill', 'firstTriangle': 25394, 'triangleCount': 4580},
    ],
}


def verify(project, manifest, include_forest):
    rows = {r['id']: r for r in json.loads(manifest.read_text())}
    routes = dict(ROUTE)
    if include_forest:
        rows['west_forest'] = FOREST
        routes['west_forest'] = [('bear_den', 270), ('toll', 0), ('mill', 180)]
    proof = []
    for site, markers in routes.items():
        row = rows[site]
        payload = (project / 'Assets/Resources/Weltferne' / (site + '.bytes')).read_bytes()
        digest = hashlib.sha256(payload).hexdigest()
        magic, triangles = struct.unpack_from('<4sI', payload)
        if magic != b'WFH1' or len(payload) != 8 + triangles * 48 or digest != row['sha256']:
            raise ValueError(f'Native resource and compilation report disagree for {site}')
        for kind, expected in markers:
            landmark, = [item for item in row['objects'] if item['kind'] == kind]
            heading, relief, distance = measure(payload, landmark['firstTriangle'], landmark['triangleCount'])
            difference = abs((heading - expected + 180) % 360 - 180)
            if difference > 5 or relief < (15 if kind == 'fjord_keep' else 4) or distance < 45:
                raise ValueError(f'{site}/{kind} measured {heading:.2f}°, {relief:.2f} m relief at {distance:.2f} m')
            proof.append({
                'site': site, 'landmark': kind, 'desiredDegrees': expected, 'measuredDegrees': round(heading, 3),
                'heightMetres': round(relief, 2), 'radialDistanceMetres': round(distance, 2), 'resourceSha256': digest,
            })
    return proof


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('project', type=Path)
    parser.add_argument('compilation_manifest', type=Path)
    parser.add_argument('--evidence', type=Path)
    parser.add_argument('--include-forest', action='store_true')
    options = parser.parse_args()
    evidence = verify(options.project, options.compilation_manifest, options.include_forest)
    report = json.dumps(evidence, ensure_ascii=False, indent=2) + '\n'
    if options.evidence:
        options.evidence.write_text(report)
    for row in evidence:
        print(f"{row['site']} {row['landmark']} {row['measuredDegrees']:.3f}° (expected {row['desiredDegrees']}°)")
