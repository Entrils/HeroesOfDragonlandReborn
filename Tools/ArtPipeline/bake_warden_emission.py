"""Rebuild both UV0 emission maps with blender -b -P Tools/ArtPipeline/bake_warden_emission.py."""

from pathlib import Path

import bpy


ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "Assets/Art"


def warden_surface(material, point):
    x, y, z = point
    if material == "Warden_SealedMineral":
        return "eyes" if z > 3 else "fractures"
    # Only the carved dragon on the chest plaque uses freestone in this volume.
    if material == "Warden_WornFreestone" and abs(x) < .13 and .445 < y < .50 and 2.46 < z < 2.76:
        return "relief"
    return "dark"


def reliquary_surface(material, point):
    x, y, z = point
    if material == "Reliquary_SealedMineral":
        return "inlays"
    if material == "Reliquary_CarvedFreestone" and abs(x) < .18 and .535 < y < .59 and .32 < z < .74:
        return "relief"
    return "dark"


def bake(objects, classify, levels, output):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 1
    image = bpy.data.images.new(output.stem, width=2048, height=2048, alpha=False)
    image.colorspace_settings.name = "sRGB"
    slots = {}
    for label, strength in levels.items():
        material = bpy.data.materials.new(label)
        material.use_nodes = True
        tree = material.node_tree
        surface = tree.nodes.new("ShaderNodeEmission")
        surface.inputs["Strength"].default_value = strength
        if label == "relief":
            # Both carvings face +Y. Keep the broad stone face dimmer than its cut bevel.
            geometry = tree.nodes.new("ShaderNodeNewGeometry")
            normal = tree.nodes.new("ShaderNodeSeparateXYZ")
            tree.links.new(geometry.outputs["Normal"], normal.inputs[0])
            bevel = tree.nodes.new("ShaderNodeMapRange")
            bevel.inputs["From Min"].default_value = .4
            bevel.inputs["To Min"].default_value = .48
            bevel.inputs["To Max"].default_value = strength
            tree.links.new(normal.outputs["Y"], bevel.inputs["Value"])
            tree.links.new(bevel.outputs["Result"], surface.inputs["Strength"])
        tree.links.new(surface.outputs[0], tree.nodes["Material Output"].inputs["Surface"])
        target = tree.nodes.new("ShaderNodeTexImage")
        target.image = image
        tree.nodes.active = target
        slots[label] = material

    used = set()
    for obj in objects:
        mesh = obj.data
        names = [slot.name for slot in obj.material_slots]
        labels = [classify(names[p.material_index], obj.matrix_world @ p.center) for p in mesh.polygons]
        used.update(labels)
        mesh.materials.clear()
        for material in slots.values():
            mesh.materials.append(material)
        indices = {name: i for i, name in enumerate(slots)}
        mesh.polygons.foreach_set("material_index", [indices[label] for label in labels])
    if used != set(levels):
        raise ValueError(f"{output.name} is missing surfaces {set(levels) - used}")

    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.bake(type="EMIT", uv_layer="UV0", margin=4, margin_type="EXTEND",
                        use_clear=True, use_selected_to_active=False)
    image.filepath_raw = str(output)
    image.file_format = "PNG"
    image.save()


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(ART / "Characters/Models/SK_StoneWarden.fbx"), use_anim=False)
    bake([bpy.data.objects["StoneWarden_Surface"]], warden_surface,
         {"dark": 0, "eyes": 1, "fractures": .58, "relief": .12},
         ART / "Textures/Characters/StoneWarden/T_StoneWarden_Emission.png")

    # Body and lid share the exported UVs. The master retains the inlay material assignments.
    master = ROOT / "ArtSource/Environment/SM_WardenReliquary/SM_WardenReliquary.blend"
    bpy.ops.wm.open_mainfile(filepath=str(master))
    bake([bpy.data.objects["WardenReliquary_Body"], bpy.data.objects["WardenReliquary_Lid"]],
         reliquary_surface, {"dark": 0, "inlays": .58, "relief": .12},
         ART / "Textures/Environment/WardenReliquary/T_WardenReliquary_Emission.png")


if __name__ == "__main__":
    main()
