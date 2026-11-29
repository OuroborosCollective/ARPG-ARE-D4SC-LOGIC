"""Convert a self-contained model inside the World Forge worker's filesystem sandbox."""
import json
from pathlib import Path
import struct
import sys
from urllib.parse import unquote, urlsplit

import bpy


def finished(result, action):
    if result != {'FINISHED'}:
        raise ValueError(f"{action} did not finish: {result}")


def glb_document(path):
    with path.open("rb") as stream:
        magic, version, length, json_length, kind = struct.unpack("<4sIII4s", stream.read(20))
        if (magic != b"glTF" or version != 2 or kind != b"JSON" or length != path.stat().st_size
                or json_length > length - 20):
            raise ValueError("Expected a complete GLB 2.0 document")
        return json.loads(stream.read(json_length))


def require_embedded_glb(document):
    for resource in document.get("buffers", []) + document.get("images", []):
        uri = resource.get("uri")
        if uri is not None and not uri.startswith("data:"):
            raise ValueError("GLB has an external resource. Embed all buffers and images before uploading.")


def load_source(source):
    if source.suffix.lower() == ".blend":
        finished(bpy.ops.wm.open_mainfile(filepath=str(source), load_ui=False, use_scripts=False), "Open .blend")
        for library in bpy.data.libraries:
            if not library.packed_file:
                raise ValueError(f"External Blender library '{library.name}' must be packed before uploading.")
    else:
        finished(bpy.ops.wm.read_factory_settings(use_empty=True), "Clear startup scene")
        if source.suffix.lower() == ".fbx":
            finished(bpy.ops.import_scene.fbx(filepath=str(source), use_image_search=False), "Import FBX")
        elif source.suffix.lower() == ".glb":
            require_embedded_glb(glb_document(source))
            # Bone-display objects belong to the editor; FBX would serialize them as model meshes.
            finished(bpy.ops.import_scene.gltf(filepath=str(source), disable_bone_shape=True), "Import GLB")
        else:
            raise ValueError("Expected .blend, .fbx or .glb input")


def check_scene():
    for number, image in enumerate(bpy.data.images):
        if image.source == 'VIEWER':
            continue
        if image.source == 'GENERATED':
            image.pack()
        if image.source not in ('FILE', 'GENERATED'):
            raise ValueError(f"Image '{image.name}' requires a static packed texture for exchange.")
        if not image.packed_file:
            raise ValueError(f"Missing embedded image '{image.name}'. Pack external image resources before uploading.")
        if not all(image.size):
            raise ValueError(f"Packed image '{image.name}' could not be decoded.")
        # FBX COPY deduplicates by destination basename, even for packed images.
        # Give each in-memory image its own path without reloading the datablock.
        suffix = Path(image.filepath).suffix.lower()
        if suffix not in bpy.path.extensions_image:
            suffix = "." + image.file_format.lower()
        image.filepath_raw = f"//texture-{number}{suffix}"
    instances = bpy.context.evaluated_depsgraph_get().object_instances
    if not any(i.object.type == 'MESH' and len(i.object.data.polygons) for i in instances):
        raise ValueError("The active scene contains no mesh with faces.")


def check_geometry(document):
    if not any(primitive.get("mode", 4) == 4 and "POSITION" in primitive.get("attributes", {})
               for mesh in document.get("meshes", []) for primitive in mesh["primitives"]):
        raise ValueError("Exporter produced no triangle mesh.")


def apply_ash_materials():
    """Derive base color in the isolated loaded scene, retaining UVs, alpha and separate PBR inputs."""
    import tempfile
    import numpy as np

    materials = {slot.material for obj in bpy.context.scene.objects if obj.type == "MESH"
                 for slot in obj.material_slots if slot.material is not None}
    if not materials:
        raise ValueError("Ash material variant needs an existing mesh material.")
    derivatives = {}
    weights = np.asarray([0.78, 0.73, 0.70], dtype=np.float32)
    for material in sorted(materials, key=lambda item: item.name):
        if not material.use_nodes:
            # Non-node shading uses these material properties even when an inactive node tree exists.
            color = tuple(material.diffuse_color)
            metallic = material.metallic
            roughness = material.roughness
            material.use_nodes = True
            tree = material.node_tree
            tree.nodes.clear()
            surface = tree.nodes.new("ShaderNodeBsdfPrincipled")
            output = tree.nodes.new("ShaderNodeOutputMaterial")
            tree.links.new(surface.outputs["BSDF"], output.inputs["Surface"])
            surface.inputs["Base Color"].default_value = color
            surface.inputs["Alpha"].default_value = color[3]
            surface.inputs["Metallic"].default_value = metallic
            surface.inputs["Roughness"].default_value = roughness
        nodes = material.node_tree.nodes
        shaders = [node for node in nodes if node.type == "BSDF_PRINCIPLED"]
        if len(shaders) != 1:
            raise ValueError(f"Expected one Principled shader for {material.name}")
        base = shaders[0].inputs["Base Color"]
        if base.is_linked:
            link = base.links[0]
            texture = link.from_node
            if (texture.type != "TEX_IMAGE" or link.from_socket.name != "Color"
                    or texture.image is None or texture.image.source not in {"FILE", "GENERATED"}):
                raise ValueError(f"Unsupported base-color graph for {material.name}")
            source = texture.image
            if source not in derivatives:
                if source.size[0] * source.size[1] > 4096 * 4096:
                    raise ValueError("Base-color image exceeds the supported 4096² pixel budget.")
                rgba = np.empty(len(source.pixels), dtype=np.float32)
                source.pixels.foreach_get(rgba)
                rgba = rgba.reshape((-1, 4))
                rgba[:, :3] *= weights
                derived = bpy.data.images.new(source.name + "_Ash", width=source.size[0], height=source.size[1], alpha=True)
                derived.colorspace_settings.name = source.colorspace_settings.name
                derived.alpha_mode = source.alpha_mode
                derived.pixels.foreach_set(rgba.ravel())
                # Pack encoded PNG bytes, preserving the original file and image datablock.
                with tempfile.TemporaryDirectory() as temp:
                    derived.filepath_raw = str(Path(temp) / "ash.png")
                    derived.file_format = "PNG"
                    derived.save()
                    derived.pack()
                derivatives[source] = derived
            tinted = nodes.new("ShaderNodeTexImage")
            tinted.image = derivatives[source]
            tinted.extension = texture.extension
            tinted.interpolation = texture.interpolation
            tinted.projection = texture.projection
            tinted.projection_blend = texture.projection_blend
            if texture.inputs["Vector"].is_linked:
                material.node_tree.links.new(texture.inputs["Vector"].links[0].from_socket, tinted.inputs["Vector"])
            material.node_tree.links.new(tinted.outputs["Color"], base)
        else:
            rgba = list(base.default_value)
            base.default_value = [float(rgba[i] * weights[i]) for i in range(3)] + [rgba[3]]
        roughness = shaders[0].inputs["Roughness"]
        if not roughness.is_linked:
            roughness.default_value = max(roughness.default_value, 0.72)


def export_models(source, output, variant=None):
    arguments = sys.argv[:sys.argv.index("--")]
    if "--disable-autoexec" not in arguments or bpy.context.preferences.filepaths.use_scripts_auto_execute:
        raise ValueError("Worker must start Blender with --disable-autoexec.")
    output.mkdir(parents=True, exist_ok=True)
    if any(output.iterdir()):
        raise ValueError("Expected an empty output directory.")
    load_source(source)
    if variant is not None:
        if variant != "ash-pbr.v1":
            raise ValueError("Unsupported material recipe.")
        apply_ash_materials()
    check_scene()
    fbx = output / "model.fbx"
    finished(bpy.ops.export_scene.fbx(filepath=str(fbx), path_mode='COPY', embed_textures=True,
                                      add_leaf_bones=False, bake_anim=True), "Export FBX")
    if fbx.stat().st_size == 0:
        raise ValueError("FBX export produced an empty file.")
    glb = output / "model.glb"
    gltf = output / "model.gltf"
    options = dict(use_active_scene=True, export_cameras=True, export_lights=True,
                   export_animations=True)
    finished(bpy.ops.export_scene.gltf(filepath=str(glb), export_format='GLB', **options), "Export GLB")
    binary_document = glb_document(glb)
    require_embedded_glb(binary_document)
    check_geometry(binary_document)
    finished(bpy.ops.export_scene.gltf(filepath=str(gltf), export_format='GLTF_SEPARATE',
                                       export_texture_dir="textures", **options), "Export glTF")
    document = json.loads(gltf.read_text(encoding="utf-8"))
    check_geometry(document)
    for resource in document["buffers"] + document.get("images", []):
        if "bufferView" in resource and "uri" not in resource:
            continue  # Embedded image bytes share an already validated glTF buffer.
        if not isinstance(resource.get("uri"), str):
            raise ValueError("glTF resource has neither a local URI nor an embedded buffer view.")
        uri = urlsplit(resource["uri"])
        relative = Path(unquote(uri.path))
        file = (output / relative).resolve()
        if (uri.scheme or uri.netloc or uri.query or uri.fragment or relative.is_absolute() or not file.is_relative_to(output)
                or not file.is_file() or file.stat().st_size == 0):
            raise ValueError("glTF references a missing or non-portable resource.")


if __name__ == "__main__":
    source_arg, output_arg, *variants = sys.argv[sys.argv.index("--") + 1:]
    if len(variants) > 1:
        raise ValueError("Expected at most one material recipe.")
    export_models(Path(source_arg).resolve(strict=True), Path(output_arg).resolve(), variants[0] if variants else None)
