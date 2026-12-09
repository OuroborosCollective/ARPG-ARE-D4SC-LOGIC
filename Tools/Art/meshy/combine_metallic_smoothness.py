"""Combine a Meshy metallic map and roughness map into one URP MetallicSmoothness map (R = metallic, A = 1 - roughness).

usage: python combine_metallic_smoothness.py <metallic.png> <roughness.png> <out.png>   (needs numpy and Pillow)
"""
import sys
import numpy as np
from PIL import Image

metallic = np.asarray(Image.open(sys.argv[1]).convert("L"), dtype=np.uint8)
roughness = np.asarray(Image.open(sys.argv[2]).convert("L"), dtype=np.uint8)
rgba = np.zeros(metallic.shape + (4,), np.uint8)
rgba[..., 0] = rgba[..., 1] = rgba[..., 2] = metallic
rgba[..., 3] = 255 - roughness
Image.fromarray(rgba, "RGBA").save(sys.argv[3])
