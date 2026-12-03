"""Offline contract fixtures. The installed Director is verified separately with real Cloud assets."""

import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from cloud_catalog import Catalog, CatalogError, SCHEMA, asset_key, record, safe_relative, search_rows, write_json
from cloud_catalog_hook import arguments_valid, register_in_source


VERSION = "8ce36286-a4cb-455a-a15b-1e4abb10722d"
PROJECT = "423ea717-d7ee-4a56-a2ce-5c208e37e9e9"
ORG = "3cf0f1f8-a992-4d4d-becd-28ce2696fdc4"
WOOD = {
    "assetId": "0" * 23 + "1", "assetVersion": VERSION, "name": "WoodPlank Gate",
    "primaryType": "3D Model", "tags": ["medieval"], "updated": "2026-12-03T11:00:00Z",
    "systemMetadata": {"assetStorePackage": "assetstore/products/123", "assetStorePackageVersion": "31"},
    "files": [{"filePath": "Assets/SomePack/Models/WoodPlank.fbx"}],
    "previewFileUrl": "fixture://not-returned", "metadata": {"Triangle count": 128},
}


class CatalogTests(unittest.TestCase):
    def test_index_preserves_provenance_without_exposing_preview_credentials(self):
        value = record(WOOD)
        self.assertEqual(value["packageFolder"], "SomePack")
        self.assertEqual(value["packageId"], "assetstore/products/123")
        self.assertEqual(value["packageVersion"], "31")
        self.assertEqual(value["quality"], {"triangleCount": 128})
        self.assertTrue(value["previewAvailable"])
        self.assertNotIn("fixture://", json.dumps(value))
        self.assertEqual(record({**WOOD, "metadata": {}})["quality"], {})

    def test_duplicate_names_keep_distinct_ids_and_rank_stably(self):
        first = record(WOOD)
        second = record({**WOOD, "assetId": "0" * 23 + "2"})
        rows = [second, first]
        count, hit = search_rows(rows, "Holz Tor", "buildings", "SomePack", 0, 1)
        self.assertEqual((count, hit), (2, [first]))
        self.assertEqual(search_rows(rows, "Holz Tor", "buildings", "SomePack", 1, 1), (2, [second]))
        self.assertEqual(search_rows(rows, "Leder", "buildings", "", 0, 20), (0, []))

    def test_catalog_cache_reopens_on_new_instance_and_validates_scope(self):
        with TemporaryDirectory() as working:
            path = Path(working) / "cloud-assets.json"
            config = {"schema": SCHEMA, "projectId": PROJECT, "organizationId": ORG, "organizationNumber": "1234567"}
            write_json(path, config)
            catalog = Catalog(path)
            write_json(catalog.snapshot, {**config, "assets": [record(WOOD)], "entries": 1, "refreshedAt": "2026-12-03"})
            observed = Catalog(path).search({"query": "plank"})
            self.assertEqual(observed["total"], 1)
            self.assertEqual(observed["refreshedAt"], "2026-12-03")
            with self.assertRaisesRegex(CatalogError, "EXPLICIT_ASSET_STAGE_REQUIRED"):
                catalog.stage({"assetId": WOOD["assetId"], "version": VERSION})
            with self.assertRaisesRegex(CatalogError, "CATALOG_ASSET_CHANGED_RESELECT"):
                catalog.selected({"assetId": WOOD["assetId"], "version": VERSION, "updated": "old"})
            write_json(catalog.snapshot, {**config, "projectId": ORG})
            with self.assertRaisesRegex(CatalogError, "CLOUD_CATALOG_SNAPSHOT_SCOPE_MISMATCH"):
                catalog.read()

    def test_rejects_noncanonical_asset_id_stamp_and_paths(self):
        self.assertEqual(asset_key(WOOD["assetId"], VERSION), (WOOD["assetId"], VERSION))
        self.assertEqual(safe_relative("Assets/SomePack/Model.fbx").name, "Model.fbx")
        for invalid in ("../Model.fbx", "/Model.fbx", "C:/Model.fbx", "Assets/../Model.fbx", "folder\\Model.fbx"):
            with self.subTest(path=invalid), self.assertRaisesRegex(CatalogError, "INVALID_CLOUD_FILE_PATH"):
                safe_relative(invalid)
        self.assertFalse(arguments_valid({"action": "stage", "assetId": WOOD["assetId"], "version": VERSION}))
        self.assertFalse(arguments_valid({"action": "search", "limit": True}))
        self.assertFalse(arguments_valid({"action": "search", "projectId": PROJECT}))
        self.assertTrue(arguments_valid({"action": "stage", "assetId": WOOD["assetId"], "version": VERSION,
                                         "updated": WOOD["updated"], "execute": True}))

    def test_registration_is_idempotent_and_refuses_unrecognized_source(self):
        source = (
            "from director import ACTIONS, BoundaryError, dispatch, load_config\n"
            "def handle(name, args, config, response):\n"
            "    if name == 'tools/list':\n"
            "        response['result'] = {'tools': tools()}\n"
            "    else:\n"
            "        try:\n"
            "            validate(name, args)\n"
            "            data = dispatch(name, load_config(config), **args)\n"
            "            payload = {'ok': True, 'action': name, 'data': data}\n"
            "        except BoundaryError:\n"
            "            pass\n"
        )
        registered = register_in_source(source)
        self.assertIn("[*tools(), CLOUD_TOOL]", registered)
        self.assertIn("data = dispatch(name, load_config(config), **args)", registered)
        self.assertEqual(register_in_source(registered), registered)
        with self.assertRaisesRegex(ValueError, "UNRECOGNIZED_DIRECTOR_STDIO_SOURCE"):
            register_in_source(source.replace("tools()}", "alternate()}"))


if __name__ == "__main__":
    unittest.main()
