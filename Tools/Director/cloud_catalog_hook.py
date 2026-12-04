"""Register the catalog in the installed Director's existing stdio MCP adapter."""

import json
import os
import subprocess
import sys
from pathlib import Path


NAME = "asset_catalog"
TEXT = {"type": "string"}
PROPERTIES = {
    "action": {"type": "string", "enum": ["status", "refresh", "search", "details", "preview", "stage"]},
    "query": TEXT, "category": TEXT, "package": TEXT,
    "offset": {"type": "integer", "minimum": 0}, "limit": {"type": "integer", "minimum": 1, "maximum": 60},
    "assetId": TEXT, "version": TEXT, "updated": TEXT, "execute": {"type": "boolean"},
}
SELECTION = {"assetId", "version", "updated"}
OPTIONAL = {"search": {"query", "category", "package", "offset", "limit"}}
REQUIRED = {"details": SELECTION, "preview": SELECTION, "stage": SELECTION | {"execute"}}
TOOL = {
    "name": NAME,
    "description": ("Search the private Arelogic Unity Cloud catalog by query, category and package. "
                    "Use details or preview with the exact returned assetId, version and updated value. "
                    "Stage that selection and its pinned source dependencies with execute=true. "
                    "Refresh updates the private index. This tool is for authoring outside the game simulation."),
    "inputSchema": {"type": "object", "required": ["action"], "additionalProperties": False, "properties": PROPERTIES},
    "annotations": {"readOnlyHint": False, "destructiveHint": False, "idempotentHint": False, "openWorldHint": True},
}


def arguments_valid(args):
    if not isinstance(args, dict):
        return False
    action = args.get("action")
    if not isinstance(action, str) or action not in PROPERTIES["action"]["enum"]:
        return False
    required = REQUIRED.get(action, set())
    allowed = required | OPTIONAL.get(action, set()) | {"action"}
    if not required <= args.keys() <= allowed:
        return False
    return all(type(value) is {"string": str, "integer": int, "boolean": bool}[PROPERTIES[key]["type"]]
               and (not isinstance(value, str) or len(value) <= 500) for key, value in args.items())


def call(args):
    def blocked(error):
        return {"ok": False, "action": NAME, "status": "blocked", "error": error}

    if not arguments_valid(args):
        return blocked("INVALID_CLOUD_CATALOG_ARGUMENTS")
    root = Path(__file__).resolve().parents[1]
    config = root / "cloud-assets.json"
    if not config.is_file():
        return blocked("CLOUD_CATALOG_NOT_CONFIGURED")
    try:
        runtime = json.loads(config.read_bytes())["python"]
        completed = subprocess.run([runtime, str(root / "scripts" / "cloud_catalog.py"), str(config), str(os.getpid())],
                                   input=json.dumps(args), capture_output=True, text=True, check=True,
                                   timeout={"refresh": 900, "stage": 180}.get(args["action"], 45))
        if len(completed.stdout) > 1024 * 1024:
            return blocked("CLOUD_CATALOG_OUTPUT_LIMIT_EXCEEDED")
        result = json.loads(completed.stdout)
        if not isinstance(result, dict) or result.get("action") != NAME or type(result.get("ok")) is not bool:
            return blocked("INVALID_CLOUD_CATALOG_WORKER_RESPONSE")
        return result
    except subprocess.TimeoutExpired:
        return blocked("CLOUD_CATALOG_TIMEOUT")
    except (OSError, ValueError, KeyError, subprocess.CalledProcessError):
        return blocked("CLOUD_CATALOG_WORKER_UNAVAILABLE")


def register_in_source(source):
    """Prepare the two targeted edits without rewriting existing Director logic."""
    patches = (
        ("from director import ACTIONS, BoundaryError, dispatch, load_config\n",
         "from director import ACTIONS, BoundaryError, dispatch, load_config\n"
         "from cloud_catalog_hook import NAME as CLOUD_CATALOG, TOOL as CLOUD_TOOL, call as cloud_call\n"),
        ("response['result'] = {'tools': tools()}", "response['result'] = {'tools': [*tools(), CLOUD_TOOL]}"),
        ("            validate(name, args)\n"
         "            data = dispatch(name, load_config(config), **args)\n"
         "            payload = {'ok': True, 'action': name, 'data': data}",
         "            if name == CLOUD_CATALOG:\n"
         "                payload = cloud_call(args)\n"
         "            else:\n"
         "                validate(name, args)\n"
         "                data = dispatch(name, load_config(config), **args)\n"
         "                payload = {'ok': True, 'action': name, 'data': data}"),
    )
    if all(source.count(new) == 1 for _, new in patches):
        return source
    if any(source.count(old) != 1 or new in source for old, new in patches):
        raise ValueError("UNRECOGNIZED_DIRECTOR_STDIO_SOURCE")
    for old, new in patches:
        source = source.replace(old, new, 1)
    compile(source, "Director mcp_server.py", "exec")
    return source


if __name__ == "__main__":
    sys.stdout.write(register_in_source(sys.stdin.read()))
