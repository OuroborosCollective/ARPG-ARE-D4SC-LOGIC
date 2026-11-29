"""Read Unity assembly-definition dependencies from an immutable local Git revision."""
import argparse
import hashlib
import json
import re
import subprocess


def cyclic_components(adjacency):
    """Tarjan's SCCs restricted to cycles, with reproducible component and member order."""
    indices, low, pending, active, components = {}, {}, [], set(), []

    def visit(node):
        indices[node] = low[node] = len(indices)
        pending.append(node)
        active.add(node)
        for neighbor in adjacency[node]:
            if neighbor not in indices:
                visit(neighbor)
                low[node] = min(low[node], low[neighbor])
            elif neighbor in active:
                low[node] = min(low[node], indices[neighbor])
        if low[node] != indices[node]:
            return
        component = []
        while True:
            member = pending.pop()
            active.remove(member)
            component.append(member)
            if member == node:
                break
        if len(component) > 1 or node in adjacency[node]:
            components.append(sorted(component))

    for node in sorted(adjacency):
        if node not in indices:
            visit(node)
    return sorted(components)


def build(revision):
    def git(*args):
        return subprocess.check_output(["git", *args])
    if not re.fullmatch("[0-9a-f]{40}", revision):
        raise ValueError("Expected a full lowercase commit SHA")
    if git("rev-parse", "--verify", revision + "^{commit}").decode().strip() != revision:
        raise ValueError("Source revision is not a commit")
    objects = {}
    for record in git("ls-tree", "-rz", revision, "--", "Assets", "Packages").split(b"\0"):
        if record:
            header, filename = record.split(b"\t", 1)
            name = filename.decode("utf-8")
            if name.endswith((".asmdef", ".asmdef.meta")):
                mode, kind, oid = header.decode("ascii").split()
                if kind != "blob" or mode not in ("100644", "100755"):
                    raise ValueError("Invalid assembly input: " + name)
                objects[name] = oid
    paths = sorted(p for p in objects if p.endswith(".asmdef"))
    if len(paths) > 512:
        raise ValueError("Assembly count exceeds inspection limit")

    def read(path):
        oid = objects[path]
        if int(git("cat-file", "-s", oid)) > 131072:
            raise ValueError("Assembly input exceeds inspection limit: " + path)
        return git("cat-file", "blob", oid).decode("utf-8-sig")

    nodes, by_guid, references = {}, {}, {}
    for path in paths:
        definition = json.loads(read(path))
        name = definition["name"]
        refs = definition.get("references", [])
        if not isinstance(name, str) or not name or name in nodes:
            raise ValueError("Missing or duplicate assembly name: " + path)
        if not isinstance(refs, list) or len(refs) > 512 or not all(isinstance(x, str) and x for x in refs):
            raise ValueError("Invalid assembly references: " + path)
        meta = path + ".meta"
        if meta not in objects:
            raise ValueError("Missing Unity metadata: " + path)
        match = re.search(r"^guid: ([0-9a-f]{32})[ \t]*\r?$", read(meta), re.M)
        if not match or match[1] in by_guid:
            raise ValueError("Invalid or duplicate assembly GUID: " + path)
        by_guid[match[1]] = name
        nodes[name] = dict(path=path, blob=objects[path], guid=match[1], metaBlob=objects[meta])
        references[name] = refs
    adjacency, unresolved = {}, []
    for name, refs in sorted(references.items()):
        resolved = set()
        for ref in sorted(set(refs)):
            target = by_guid.get(ref[5:]) if ref.startswith("GUID:") else ref
            if target in nodes:
                resolved.add(target)
            else:
                unresolved.append(dict(assembly=name, reference=ref))
        adjacency[name] = sorted(resolved)
    graph = dict(contract="ashen.assembly-graph.v1", sourceRevision=revision, proof="STATIC",
                 assemblies=nodes, dependencies=adjacency, unresolved=unresolved,
                 cycles=cyclic_components(adjacency))
    graph["digest"] = hashlib.sha256(canonical(graph)).hexdigest()
    return graph


def canonical(obj):
    return json.dumps(obj, sort_keys=True, separators=(",", ":"), ensure_ascii=False).encode("utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source_revision")
    args = parser.parse_args()
    try:
        print(canonical(build(args.source_revision)).decode("utf-8"))
    except (ValueError, KeyError, subprocess.CalledProcessError) as error:
        parser.exit(2, str(error) + "\n")
