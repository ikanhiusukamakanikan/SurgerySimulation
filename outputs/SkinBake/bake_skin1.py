"""Bake the existing Skin-1 PBR inputs without saving the source .blend.

Run with Blender --background --factory-startup --disable-autoexec
    Assets/Assets/3D/Blender/HumanModel.blend --python outputs/SkinBake/bake_skin1.py
"""
import bpy
import hashlib
import json
import math
import time
from pathlib import Path
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/Assets/3D/Texture/HumanTexture/Skin-1_Baked"
OUT.mkdir(parents=True, exist_ok=True)
SIZE = 2048
started = time.time()
source_path = Path(bpy.data.filepath)
source_hash = hashlib.sha256(source_path.read_bytes()).hexdigest()
source_material = bpy.data.materials.get("Skin-1")
assert source_material and source_material.use_nodes, "Skin-1 nodes not found"
source_group = source_material.node_tree.nodes["Skin_Base-color"]
source_bsdf = source_group.node_tree.nodes["Principled BSDF"]
assert not source_bsdf.inputs["Normal"].is_linked, "Reinspect linked normal before baking"
assert not source_bsdf.inputs["Roughness"].is_linked
assert not source_bsdf.inputs["Metallic"].is_linked
roughness = source_bsdf.inputs["Roughness"].default_value
metallic = source_bsdf.inputs["Metallic"].default_value

# Duplicate the material and its outer group. Expose the connected albedo input
# rather than baking the view-dependent comic/cross-section shader into albedo.
work_mat = source_material.copy()
work_mat.name = "Skin-1_SourcePBR_BakeOnly"
group_node = work_mat.node_tree.nodes["Skin_Base-color"]
group_node.node_tree = group_node.node_tree.copy()
group_tree = group_node.node_tree
bsdf = group_tree.nodes["Principled BSDF"]
base_source = bsdf.inputs["Base Color"].links[0].from_socket
group_tree.interface.new_socket(name="Bake Base Color", in_out='OUTPUT',
                                socket_type='NodeSocketColor')
group_output = next(n for n in group_tree.nodes if n.type == 'GROUP_OUTPUT' and n.is_active_output)
group_tree.links.new(base_source, group_output.inputs["Bake Base Color"])
output = next(n for n in work_mat.node_tree.nodes if n.type == 'OUTPUT_MATERIAL')
emission = work_mat.node_tree.nodes.new('ShaderNodeEmission')
work_mat.node_tree.links.new(group_node.outputs["Bake Base Color"], emission.inputs["Color"])
work_mat.node_tree.links.new(emission.outputs[0], output.inputs["Surface"])

# Evaluate modifier geometry, keep only faces assigned to the requested material,
# and generate a shared UV atlas on a new mesh. Source geometry is never saved.
depsgraph = bpy.context.evaluated_depsgraph_get()
print('SKIN_STAGE geometry', flush=True)
verts, faces, smooth = [], [], []
objects_report = []
for obj in list(bpy.data.objects):
    if obj.type != 'MESH':
        continue
    indices = {i for i, slot in enumerate(obj.material_slots) if slot.material == source_material}
    if not indices:
        continue
    evaluated = obj.evaluated_get(depsgraph)
    mesh = evaluated.to_mesh()
    selected = [p for p in mesh.polygons if p.material_index in indices]
    remap = {}
    for poly in selected:
        face = []
        for index in poly.vertices:
            if index not in remap:
                remap[index] = len(verts)
                verts.append(tuple(obj.matrix_world @ mesh.vertices[index].co))
            face.append(remap[index])
        faces.append(face)
        smooth.append(poly.use_smooth)
    objects_report.append({"object": obj.name, "faces": len(selected),
                           "source_uv_degenerate": all(
                               tuple(uv.uv) == (0.0, 0.0) for layer in mesh.uv_layers for uv in layer.data)})
    evaluated.to_mesh_clear()

assert faces, "No Skin-1 faces found"
print('SKIN_STAGE geometry_ready', len(objects_report), len(faces), flush=True)
bpy.data.batch_remove(ids=list(bpy.data.objects))
print('SKIN_STAGE scene_cleared', flush=True)

mesh = bpy.data.meshes.new("Skin-1_BakeUV")
mesh.from_pydata(verts, [], faces)
mesh.update()
for poly, is_smooth in zip(mesh.polygons, smooth):
    poly.use_smooth = is_smooth
obj = bpy.data.objects.new("Skin-1_UVSample", mesh)
bpy.context.scene.collection.objects.link(obj)
bpy.context.view_layer.objects.active = obj
obj.select_set(True)
mesh.materials.append(work_mat)
mesh.uv_layers.new(name="BakeUV")
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.015,
                         area_weight=0.0, correct_aspect=True, scale_to_bounds=True)
bpy.ops.object.mode_set(mode='OBJECT')
mesh.uv_layers.active.active_render = True
print('SKIN_STAGE uv_ready', len(mesh.polygons), flush=True)

scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 16
scene.cycles.use_denoising = False
scene.render.bake.use_selected_to_active = False
scene.render.bake.margin = 16
scene.render.bake.margin_type = 'EXTEND'
scene.render.bake.use_clear = True
scene.render.bake.normal_space = 'TANGENT'
scene.render.bake.normal_r = 'POS_X'
scene.render.bake.normal_g = 'POS_Y'
scene.render.bake.normal_b = 'POS_Z'
scene.view_settings.view_transform = 'Standard'
scene.view_settings.look = 'None'
scene.view_settings.exposure = 0
scene.view_settings.gamma = 1
scene.world = bpy.data.worlds.new("SkinBakeWorld")
scene.world.use_nodes = True
scene.world.node_tree.nodes['Background'].inputs['Color'].default_value = (1, 1, 1, 1)
scene.world.node_tree.nodes['Background'].inputs['Strength'].default_value = 1

target = work_mat.node_tree.nodes.new('ShaderNodeTexImage')
target.name = "BAKE_TARGET"
work_mat.node_tree.nodes.active = target
images = {}

def new_target(name, color_space, color):
    im = bpy.data.images.new("Skin-1_" + name, width=SIZE, height=SIZE,
                             alpha=False, float_buffer=False)
    im.generated_color = color
    im.colorspace_settings.name = color_space
    target.image = im
    work_mat.node_tree.nodes.active = target
    return im

def save_map(name, im):
    im.file_format = 'PNG'
    im.filepath_raw = str(OUT / ("Skin-1_" + name + ".png"))
    im.save()
    images[name] = im
    print("SKIN_BAKED", name, str(im.filepath_raw), flush=True)

def route_emission(value=None):
    color_input = emission.inputs['Color']
    for link in list(color_input.links):
        work_mat.node_tree.links.remove(link)
    if value is None:
        work_mat.node_tree.links.new(group_node.outputs['Bake Base Color'], color_input)
    else:
        color_input.default_value = (value, value, value, 1)
    work_mat.node_tree.links.new(emission.outputs[0], output.inputs['Surface'])

im = new_target("BaseColor", 'sRGB', (0, 0, 0, 1))
bpy.ops.object.bake(type='EMIT')
save_map("BaseColor", im)

for name, value in [("Roughness", roughness), ("Metallic", metallic),
                    ("Smoothness", 1 - roughness)]:
    route_emission(value)
    im = new_target(name, 'Non-Color', (value, value, value, 1))
    bpy.ops.object.bake(type='EMIT')
    save_map(name, im)

# No source bump/normal detail exists: bake the smooth surface tangent normals.
plain = work_mat.node_tree.nodes.new('ShaderNodeBsdfPrincipled')
plain.inputs['Base Color'].default_value = (0.58817, 0.307166, 0.190003, 1)
plain.inputs['Roughness'].default_value = roughness
work_mat.node_tree.links.new(plain.outputs[0], output.inputs['Surface'])
im = new_target("NormalGL", 'Non-Color', (0.5, 0.5, 1, 1))
bpy.ops.object.bake(type='NORMAL')
save_map("NormalGL", im)

scene.cycles.samples = 64
im = new_target("AO", 'Non-Color', (1, 1, 1, 1))
bpy.ops.object.bake(type='AO')
save_map("AO", im)

# Unity URP reads metallic from red and smoothness from alpha. Pack the two
# values already baked above; this creates no new surface detail.
import numpy as np
met = np.empty(SIZE * SIZE * 4, dtype=np.float32)
smo = np.empty_like(met)
images['Metallic'].pixels.foreach_get(met)
images['Smoothness'].pixels.foreach_get(smo)
met = met.reshape((-1, 4))
met[:, 1:3] = 0
met[:, 3] = smo.reshape((-1, 4))[:, 0]
packed = bpy.data.images.new("Skin-1_MetallicSmoothness", width=SIZE, height=SIZE, alpha=True)
packed.colorspace_settings.name = 'Non-Color'
packed.pixels.foreach_set(met.ravel())
save_map("MetallicSmoothness", packed)

# New demonstration material and UV mesh only; never assign to existing assets.
final = bpy.data.materials.new("Skin-1_Baked_UVSample")
final.use_nodes = True
nodes, links = final.node_tree.nodes, final.node_tree.links
pbr = nodes.get('Principled BSDF')
pbr.inputs['Metallic'].default_value = metallic
pbr.inputs['Specular IOR Level'].default_value = source_bsdf.inputs['Specular IOR Level'].default_value
for name, socket in [('BaseColor', 'Base Color'), ('Roughness', 'Roughness')]:
    tex = nodes.new('ShaderNodeTexImage')
    tex.image = images[name]
    links.new(tex.outputs['Color'], pbr.inputs[socket])
tex = nodes.new('ShaderNodeTexImage')
tex.image = images['NormalGL']
normal = nodes.new('ShaderNodeNormalMap')
normal.uv_map = 'BakeUV'
links.new(tex.outputs['Color'], normal.inputs['Color'])
links.new(normal.outputs[0], pbr.inputs['Normal'])
mesh.materials.clear()
mesh.materials.append(final)
bpy.ops.wm.obj_export(filepath=str(OUT / "Skin-1_UVSample.obj"), export_selected_objects=True,
                      export_materials=False, forward_axis='NEGATIVE_Z', up_axis='Y',
                      export_uv=True, export_normals=True)

# A small self-contained source for inspecting the new atlas; put the blend in
# the research output rather than Unity Assets (avoids automatic blend import).
for im in images.values():
    im.filepath = str(Path(im.filepath_raw))
    im.use_fake_user = True
for text in list(bpy.data.texts):
    bpy.data.texts.remove(text)
bpy.ops.outliner.orphans_purge(do_local_ids=True, do_linked_ids=True, do_recursive=True)
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / "outputs/SkinBake/Skin-1_BakePreview.blend"),
                           compress=True, check_existing=False)

report = {
    "source_blend": str(source_path.relative_to(ROOT)).replace('\\', '/'),
    "source_blend_sha256": source_hash, "blender_version": bpy.app.version_string,
    "material": "Skin-1", "resolution": [SIZE, SIZE], "samples_ao": 64,
    "samples_other": 16, "margin_pixels": 16,
    "roughness_linear": roughness, "metallic_linear": metallic,
    "smoothness_linear": 1 - roughness,
    "source_objects": objects_report, "baked_faces": len(faces),
    "source_has_pore_or_normal_detail": False,
    "base_color_method": "Connected Principled Base Color exposed through a copied node group; EMIT bake without lighting",
    "excluded_view_dependent_effects": ["comic shader", "cross section clipping", "lit shadow and rim controls"],
    "normal_method": "Tangent-space +Y, same surface, no high-poly or source bump detail",
    "ao_context": "Only evaluated Skin-1 faces; other anatomy/materials excluded",
    "uv_method": "Smart UV Project on a new combined mesh, original UVs unchanged",
    "original_model_compatible": False,
    "compatibility_reason": "Original Skin-1 UVs are all (0,0); this atlas requires the accompanying UVSample mesh",
    "maps": [{"file": Path(im.filepath).name,
               "color_space": im.colorspace_settings.name,
               "sha256": hashlib.sha256(Path(im.filepath).read_bytes()).hexdigest()}
              for im in images.values()],
    "elapsed_seconds": round(time.time() - started, 2)
}
(OUT / "bake_manifest.json").write_text(json.dumps(report, indent=2), encoding='utf-8')
assert hashlib.sha256(source_path.read_bytes()).hexdigest() == source_hash
print("SKIN_BAKE_COMPLETE", report['elapsed_seconds'], flush=True)
