"""Build field meshes from the Dusk FBXs and the two Borderwood and Scout studies.
Run from the project root using Blender in background mode. Sources are opened read-only.
"""
import math
import sys
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/Art/Borderwood"


def select(objects):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.hide_set(False)
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]


def save(name, objects, rigged=False):
    OUT.mkdir(parents=True, exist_ok=True)
    select(objects)
    bpy.ops.export_scene.fbx(filepath=str(OUT / (name + ".fbx")), use_selection=True,
        add_leaf_bones=False, bake_anim=False, use_mesh_modifiers=True,
        axis_forward="-Z", axis_up="Y", apply_scale_options="FBX_SCALE_UNITS",
        bake_space_transform=not rigged, path_mode="STRIP")


def simplify(obj, ratio):
    if ratio >= 1 or obj.data.shape_keys or len(obj.data.polygons) < 48:
        return
    select([obj])
    mod = obj.modifiers.new("Field detail", "DECIMATE")
    mod.ratio = ratio
    bpy.ops.object.modifier_apply(modifier=mod.name)


def field_coat(locks, body):
    # Each Dusk strip has seven vertices and five triangles. Collapsing its
    # short edges destroys the taper, UVs and root-to-tip colour interpolation.
    mesh = locks.data
    strip_count, remainder = divmod(len(mesh.vertices), 7)
    if remainder or len(mesh.loops) != strip_count * 15:
        raise ValueError(f"Unexpected Dusk coat topology on {body.name}")
    indices = np.empty(len(mesh.loops), dtype=np.int32)
    mesh.loops.foreach_get("vertex_index", indices)
    if not np.all(indices.reshape(-1, 15) // 7 == np.arange(strip_count)[:, None]):
        raise ValueError("Dusk strips must have independent vertices")

    # Distribute intact locks across the whole coat. The artist's root
    # positions are already randomly sampled on the hide.
    bm = bmesh.new()
    bm.from_mesh(mesh)
    discard = [v for v in bm.verts if (v.index // 7) % 5 not in (0, 3)]
    bmesh.ops.delete(bm, geom=discard, context="VERTS")
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()

    # Shade both sides of each ribbon as part of the underlying fur volume.
    # Sample the original skin before its field reduction, in lock-local space.
    transform = locks.matrix_world.inverted() @ body.matrix_world
    positions = [transform @ v.co for v in body.data.vertices]
    body.data.calc_loop_triangles()
    faces = [t for t in body.data.loop_triangles if t.material_index == 0]
    tree = BVHTree.FromPolygons(positions, [t.vertices[:] for t in faces], all_triangles=True)
    # Blend each lock with the texel at its own root. The model-pack atlas and
    # the Dusk groom have different regional markings, especially on the cheeks.
    species = body.name.removesuffix("_Surface")
    image = bpy.data.images.load(str(ROOT / f"Assets/Art/Textures/Characters/{species}/T_{species}_BaseColor.png"))
    width, height = image.size
    pixels = np.empty(width * height * 4, dtype=np.float32)
    image.pixels.foreach_get(pixels)
    pixels = pixels.reshape(height, width, 4)
    uv = body.data.uv_layers.active.data
    normals, roots = [], []
    for i in range(0, len(mesh.vertices), 7):
        root = (mesh.vertices[i].co + mesh.vertices[i + 1].co) * .5
        point, normal, face, _ = tree.find_nearest(root)
        triangle = faces[face]
        texel = barycentric_transform(point, *(positions[j] for j in triangle.vertices),
                                      *(uv[j].uv.to_3d() for j in triangle.loops))
        roots.append(pixels[int(texel.y * height) % height, int(texel.x * width) % width, :3])
        normals.extend([normal] * 7)
    mesh.normals_split_custom_set_from_vertices(normals)
    if not mesh.color_attributes.get("FibreTone") or not mesh.uv_layers:
        raise ValueError("Missing Dusk fibre colours or UVs")
    tone = mesh.color_attributes["FibreTone"]
    colors = np.empty(len(tone.data) * 4, dtype=np.float32)
    tone.data.foreach_get("color", colors)
    corners = np.empty(len(mesh.loops), dtype=np.int32)
    mesh.loops.foreach_get("vertex_index", corners)
    rgb = colors.reshape(-1, 4)[:, :3]
    # The byte PNG buffer exposes sRGB values, while Blender's colour attribute is linear.
    srgb = np.asarray(roots)
    linear = np.where(srgb <= .04045, srgb / 12.92, ((srgb + .055) / 1.055) ** 2.4)
    rgb[:] = rgb * .55 + linear[corners // 7] * .68
    tone.data.foreach_set("color", colors)
    print(body.name, len(normals) // 7, "intact locks", flush=True)


def actors(beasts_only=False):
    for path in sorted((ROOT / "ArtSource").rglob("*Dusk*.fbx")):
        beast = path.stem.startswith(("SK_BrownBear_Dusk", "SK_TimberWolf_Dusk"))
        if beasts_only and not beast:
            continue
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=str(path), use_anim=False)
        objects = list(bpy.context.scene.objects)
        if beast:
            field_coat(bpy.data.objects["Dusk_Locks"], next(o for o in objects if o.name.endswith("_Surface")))
        for obj in objects:
            if obj.type == "MESH" and not (beast and obj.name in {"Dusk_Locks", "Dusk_FacialDetail"}):
                simplify(obj, .21)
        save(path.stem, objects, True)


def scouts():
    folder = ROOT / "ArtSource/Characters/SK_BorderScout"
    for variant in ["Ashwing", "March"]:
        bpy.ops.wm.open_mainfile(filepath=str(folder / f"SK_BorderScout_{variant}.blend"))
        rig = next(o for o in bpy.data.collections["EXPORT"].all_objects if o.type == "ARMATURE")
        rig.animation_data_clear()
        for bone in rig.pose.bones:
            bone.matrix_basis = Matrix.Identity(4)
        groups = {}
        for collection in bpy.data.collections:
            if not collection.name.startswith("Pattern"):
                continue
            pieces = [o for o in collection.objects if o.type == "MESH" and o.name.startswith(variant)]
            if pieces:
                groups[collection.name.split()[-1]] = pieces
        meshes = []
        for label, pieces in groups.items():
            for o in pieces:
                # The outfit layer shares the playable Scout's body and hand morphs.
                if o.data.shape_keys:
                    o.shape_key_clear()
                for mod in list(o.modifiers):
                    o.modifiers.remove(mod)
            select(pieces)
            if len(pieces)>1:
                bpy.ops.object.join()
            obj = bpy.context.object
            if variant == "March" and label in {"Hair", "Brows"}:
                # The groom is built from disconnected fibre tubes. Keep a representative
                # sample across the scalp and beard rather than collapsing every strand.
                bm = bmesh.new()
                bm.from_mesh(obj.data)
                seen, discard = set(), []
                index = 0
                for v in bm.verts:
                    if v in seen:
                        continue
                    stack, strand = [v], []
                    seen.add(v)
                    while stack:
                        point = stack.pop()
                        strand.append(point)
                        for edge in point.link_edges:
                            other = edge.other_vert(point)
                            if other not in seen:
                                seen.add(other)
                                stack.append(other)
                    if index % 5 and len(strand) < 1500:
                        discard.extend(strand)
                    index += 1
                bmesh.ops.delete(bm,geom=discard,context="VERTS")
                bm.to_mesh(obj.data)
                bm.free()
            simplify(obj, .085)
            obj.name = variant + "_" + label
            deform = obj.modifiers.new("Scout rig","ARMATURE")
            deform.object = rig
            meshes.append(obj)
        if not meshes:
            raise RuntimeError(f"No {variant} outfit")
        # FBX cannot carry the Blender procedural graphs. Use each authored viewport swatch.
        for mat in {m for obj in meshes for m in obj.data.materials if m and m.use_nodes}:
            for node in mat.node_tree.nodes:
                if node.type == "BSDF_PRINCIPLED":
                    base = node.inputs["Base Color"]
                    for link in list(base.links):
                        mat.node_tree.links.remove(link)
                    base.default_value = mat.diffuse_color
        save("SK_Scout_" + variant, [rig, *meshes], True)


def prop(name, objects, ratio=.4, center=True):
    # Work on disposable evaluated copies. Compact each authoring group into one draw mesh.
    deps = bpy.context.evaluated_depsgraph_get()
    copies = []
    for src in objects:
        ev = src.evaluated_get(deps)
        mesh = bpy.data.meshes.new_from_object(ev, depsgraph=deps)
        mesh.transform(ev.matrix_world)
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        copies.append(obj)
    select(copies)
    if len(copies)>1:
        bpy.ops.object.join()
    obj = bpy.context.object
    if center:
        points = [v.co for v in obj.data.vertices]
        offset = Vector(((max(v.x for v in points)+min(v.x for v in points))*.5,
                         (max(v.y for v in points)+min(v.y for v in points))*.5, min(v.z for v in points)))
        obj.data.transform(Matrix.Translation(-offset))
    simplify(obj,ratio)
    if not obj.data.uv_layers or name in {"EclipseGatehouse", "Watchtower", "CartTrack"}:
        uv = obj.data.uv_layers.active or obj.data.uv_layers.new(name="Stone and soil")
        x0,x1 = min(v.co.x for v in obj.data.vertices), max(v.co.x for v in obj.data.vertices)
        y0,y1 = min(v.co.y for v in obj.data.vertices), max(v.co.y for v in obj.data.vertices)
        for face in obj.data.polygons:
            axis = max(range(3), key=lambda i: abs(face.normal[i]))
            for i in face.loop_indices:
                v = obj.data.vertices[obj.data.loops[i].vertex_index].co
                uv.data[i].uv = (((v.x-x0)/(x1-x0),(v.y-y0)/(y1-y0)) if name=="CartTrack"
                                 else (v[(axis+1)%3] * .5, v[(axis+2)%3] * .5))
    save("SM_" + name,[obj])


def environment():
    folder = ROOT / "ArtSource/Environment/BorderwoodRoad"
    bpy.ops.wm.open_mainfile(filepath=str(folder / "BorderwoodRoad.blend"))
    for name,prefix in [("Fern","Lady fern"),("Leaves","Fallen beech")]:
        obj = next(o for o in bpy.context.scene.objects if o.type=="MESH" and o.name.startswith(prefix))
        prop(name,[obj],.26)
    road = next(o for o in bpy.context.scene.objects if o.name.startswith("Twin ruts"))
    bm = bmesh.new()
    bm.from_mesh(road.data)
    # A six-metre section with two continuous wheel tracks for the gate approaches.
    remove = [v for v in bm.verts if not (-9 < v.co.y < -3 and abs(v.co.x)<2.7)]
    bmesh.ops.delete(bm,geom=remove,context="VERTS")
    bm.to_mesh(road.data)
    bm.free()
    prop("CartTrack",[road],.45)
    bpy.ops.wm.open_mainfile(filepath=str(folder / "BorderwoodKeep.blend"))
    prop("Oak",[next(o for o in bpy.context.scene.objects if o.name.startswith("Border oak"))],.26)
    keep = next(c for c in bpy.data.collections if c.name.startswith("10 "))
    objs = list(keep.objects)
    front = [o for o in objs if o.name.startswith(("Gatehouse","West gate","Gate standards","West pennant"))
             or (o.name.startswith("Watchtower") and "8.94" in o.name)]
    prop("EclipseGatehouse",front,.48)
    prop("Watchtower",[o for o in objs if "(-3.82, 18)" in o.name],.42)
    prop("CurtainIvy",[next(o for o in objs if o.name.startswith("Curtain ivy"))],.55)


def bake_track():
    scans = ROOT / "ArtSource/Environment/BorderwoodRoad/Scans"
    y,x = np.mgrid[0:1024,0:1024].astype(np.float32)
    x = (x+.5)/1024 * 5.38 - 2.69
    y = (y+.5)/1024 * 5.98 - 8.99
    lane = 1.29*np.sin((y+13.3)*.355)-.18
    dist = np.abs(x-lane)
    litter = np.clip((dist-.95)/.96,0,1)
    litter = (litter*litter*(3-2*litter))[:,:,None]
    def sample(stem,suffix,u,v):
        source = bpy.data.images.load(str(next(scans.rglob(stem+"_"+suffix+"_2k.jpg"))),check_existing=False)
        if suffix=="nor_gl":
            source.colorspace_settings.name="Non-Color"
        w,h = source.size
        pixels=np.empty(w*h*4,dtype=np.float32)
        source.pixels.foreach_get(pixels)
        result=pixels.reshape(h,w,4)[(v*h).astype(int)%h,(u*w).astype(int)%w].copy()
        bpy.data.images.remove(source)
        return result
    for suffix,label in [("diff","BaseColor"),("nor_gl","Normal")]:
        mud=sample("brown_mud",suffix,(x-.28*lane)*.39,y*.36)
        floor=sample("forest_floor",suffix,x*.416+y*.113,y*.416-x*.113)
        mix=mud*(1-litter)+floor*litter
        if suffix=="diff":
            mix[:,:,:3] *= (1-.32*np.exp(-((dist-.77)/.22)**2))[:,:,None]
            # Vary the verge with the leaf litter, fading the tile into the underlying biome.
            grain = floor[:,:,1] - floor[:,:,1].mean()
            edge = 2.45 - np.abs(x) + .13*np.sin(3*y) + .09*np.cos(6*y+x) + 1.8*grain
            ends = np.minimum(y+8.99, -3.01-y)
            mix[:,:,3] = np.clip(edge/.78,0,1)*np.clip(ends/.34,0,1)
        result=bpy.data.images.new(label,1024,1024,alpha=suffix=="diff")
        if suffix=="nor_gl":
            result.colorspace_settings.name="Non-Color"
        result.pixels.foreach_set(mix.ravel())
        result.filepath_raw=str(OUT/("T_CartTrack_"+label+".png"))
        result.file_format="PNG"
        result.save()


if __name__ == "__main__":
    beasts_only = "--beasts-only" in sys.argv
    actors(beasts_only)
    if not beasts_only:
        scouts()
        environment()
        bake_track()

