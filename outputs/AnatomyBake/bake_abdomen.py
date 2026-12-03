"""Bake existing abdominal materials on separate UV copies, never save source.

Blender --background --factory-startup --disable-autoexec HumanModel.blend
    --python outputs/AnatomyBake/bake_abdomen.py
"""
import bpy
import hashlib
import json
import math
import time
import sys
from pathlib import Path
from mathutils import Vector
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
WORK = Path(__file__).resolve().parent
OUT = ROOT / 'Assets/Assets/3D/Texture/HumanTexture/Blender_Baked_Abdomen'
SIZE = 2048
AO_SAMPLES = 128
JOBS = [
    ('Liver', 'Hati', ['Liver']),
    ('Spleen', 'Limpa', ['Spleen']),
    ('Kidneys', 'Ginjal', ['Kidney.l', 'Kidney.r']),
    ('Stomach', 'Lambung', ['Stomach']),
    ('SmallIntestine', 'Usus halus', ['Jejunum', 'Duodenum']),
    ('LargeIntestine', 'Usus besar', ['Ascending colon', 'Transverse colon', 'Descending colon', 'Sigmoid colon']),
    ('Omentum', 'Omentum', ['Greater omentum', 'Lesser omentum']),
    ('AbdominalSkin', 'Kulit perut', ['Epigastric region.l', 'Epigastric region.r',
                                  'Umbilical region.l', 'Umbilical region.r',
                                  'Hypogastric region.l', 'Hypogastric region.r']),
    ('Gallbladder', 'Kantung empedu', ['Gallbladder']),
    ('Pancreas', 'Pankreas', ['Pancreas']),
]
ALL_KEYS = [j[0] for j in JOBS]
REPAIR = '--only' in sys.argv
if REPAIR:
    requested = sys.argv[sys.argv.index('--only')+1].split(',')
    assert set(requested) <= set(ALL_KEYS)
    JOBS = [job for job in JOBS if job[0] in requested]
sys.path.insert(0, str(WORK))
from uv_checks import check_triangles
OUT.mkdir(parents=True, exist_ok=True)
(WORK / 'UVValidation').mkdir(exist_ok=True)
(WORK / 'Previews').mkdir(exist_ok=True)
source_path = Path(bpy.data.filepath)
source_hash = hashlib.sha256(source_path.read_bytes()).hexdigest()
started = time.time()

def primary_bsdf(tree, path=()):
    direct = [n for n in tree.nodes if n.type == 'BSDF_PRINCIPLED']
    if direct:
        assert len(direct) == 1, (tree.name, 'ambiguous Principled nodes')
        return path, direct[0]
    for n in tree.nodes:
        if n.type == 'GROUP':
            found = primary_bsdf(n.node_tree, path + (n.name,))
            if found:
                return found
    return None

def scalar_or_list(socket):
    v = socket.default_value
    return v if isinstance(v, (float, int)) else list(v)

class BakeMaterial:
    def __init__(self, source):
        result = primary_bsdf(source.node_tree)
        assert result, 'No PBR input in ' + source.name
        path, source_pbr = result
        self.report = {'material': source.name, 'pbr_group_path': list(path),
                       'inputs': {s: {'value': scalar_or_list(source_pbr.inputs[s]),
                                      'linked': source_pbr.inputs[s].is_linked}
                                  for s in ['Base Color', 'Roughness', 'Metallic', 'Normal',
                                            'Subsurface Weight', 'Specular IOR Level', 'Alpha']}}
        self.material = source.copy()
        self.material.name = source.name + '__BakeOnly'
        tree = self.material.node_tree
        self.stack = []
        for name in path:
            group = tree.nodes[name]
            group.node_tree = group.node_tree.copy()
            self.stack.append((tree, group))
            tree = group.node_tree
        self.inner = tree
        self.pbr = tree.nodes[source_pbr.name]
        # Explicitly enable the isolated PBR closure. No source datablock is saved.
        if 'Weight' in self.pbr.inputs:
            self.pbr.inputs['Weight'].default_value = 1
        self.channels = {}
        for name in ['Base Color', 'Roughness', 'Metallic']:
            self.channels[name] = self.expose_input(self.pbr.inputs[name], name)
        self.channels['PBR'] = self.expose(self.pbr.outputs[0], 'PBR', 'NodeSocketShader')
        self.has_bump = False
        normal = self.pbr.inputs['Normal']
        if normal.is_linked and normal.links[0].from_node.type == 'BUMP':
            bump = normal.links[0].from_node
            self.channels['BumpHeight'] = self.expose_input(bump.inputs['Height'], 'BumpHeight')
            self.has_bump = True
            self.report['bump'] = {'strength': bump.inputs['Strength'].default_value,
                                    'distance': bump.inputs['Distance'].default_value,
                                    'height_linked': bump.inputs['Height'].is_linked}
        tree = self.material.node_tree
        self.output = tree.nodes.new('ShaderNodeOutputMaterial')
        self.output.is_active_output = True
        self.emission = tree.nodes.new('ShaderNodeEmission')
        self.ao_shader = tree.nodes.new('ShaderNodeBsdfDiffuse')
        self.ao_shader.inputs['Color'].default_value = (1, 1, 1, 1)
        self.target = tree.nodes.new('ShaderNodeTexImage')
        self.target.name = 'BAKE_TARGET'

    def expose_input(self, socket, name):
        kind = 'NodeSocketColor' if socket.type == 'RGBA' else 'NodeSocketFloat'
        if socket.is_linked:
            source = socket.links[0].from_socket
        else:
            node = self.inner.nodes.new('ShaderNodeRGB' if kind == 'NodeSocketColor' else 'ShaderNodeValue')
            node.outputs[0].default_value = scalar_or_list(socket)
            source = node.outputs[0]
        return self.expose(source, name, kind)

    def expose(self, source, name, kind):
        name = '_Bake_' + name.replace(' ', '_')
        tree = self.inner
        for parent, group in reversed(self.stack):
            tree.interface.new_socket(name=name, in_out='OUTPUT', socket_type=kind)
            group_out = next((n for n in tree.nodes if n.type == 'GROUP_OUTPUT' and n.is_active_output), None)
            if group_out is None:
                group_out = tree.nodes.new('NodeGroupOutput')
                group_out.is_active_output = True
            tree.links.new(source, group_out.inputs[name])
            source = group.outputs[name]
            tree = parent
        return source

    def route(self, channel, image):
        tree = self.material.node_tree
        if channel == 'AO':
            surface = self.ao_shader.outputs[0]
        elif channel == 'NormalGL':
            surface = self.channels['PBR']
        else:
            color = self.emission.inputs['Color']
            for link in list(color.links):
                tree.links.remove(link)
            if channel == 'BumpHeight' and not self.has_bump:
                color.default_value = (0, 0, 0, 1)
            else:
                tree.links.new(self.channels[channel], color)
            surface = self.emission.outputs[0]
        tree.links.new(surface, self.output.inputs['Surface'])
        self.target.image = image
        tree.nodes.active = self.target

originals = list(bpy.data.objects)
depsgraph = bpy.context.evaluated_depsgraph_get()
all_jobs = []
work_materials = {}
for key, label, names in JOBS:
    copies, sources = [], []
    for name in names:
        source = bpy.data.objects.get(name)
        assert source and source.type in {'MESH', 'CURVE', 'SURFACE'}, 'Missing anatomy: ' + name
        evaluated = source.evaluated_get(depsgraph)
        evaluated_mesh = evaluated.to_mesh(preserve_all_data_layers=True, depsgraph=depsgraph)
        assert evaluated_mesh and evaluated_mesh.polygons, 'Empty evaluated mesh: ' + name
        mesh = evaluated_mesh.copy()
        evaluated.to_mesh_clear()
        world = source.matrix_world.copy()
        if source.type == 'MESH':
            copy = source.copy()
            copy.data = mesh
        else:
            copy = bpy.data.objects.new(name + '__EvaluatedMesh', mesh)
            copy.color = source.color
            for prop, value in source.items():
                if prop != '_RNA_UI':
                    copy[prop] = value
        copy.animation_data_clear()
        copy.modifiers.clear()
        copy.constraints.clear()
        copy.parent = None
        copy.matrix_world = world
        copy.name = key + '__' + name
        copy.hide_render = False
        copy.hide_viewport = False
        copy['anatomy_bake_source'] = name
        uv_info = [{'name': l.name, 'nonzero_loops': sum(tuple(d.uv) != (0, 0) for d in l.data)}
                   for l in mesh.uv_layers]
        materials = [m.name if m else None for m in mesh.materials]
        for i, mat in enumerate(list(mesh.materials)):
            assert mat, 'Empty material slot: ' + name
            if mat.name not in work_materials:
                work_materials[mat.name] = BakeMaterial(mat)
            mesh.materials[i] = work_materials[mat.name].material
        for uv in list(mesh.uv_layers):
            mesh.uv_layers.remove(uv)
        mesh.uv_layers.new(name='BakeUV')
        mesh.uv_layers.active.active_render = True
        copies.append(copy)
        sources.append({'object': name, 'type': source.type, 'evaluated_vertices': len(mesh.vertices),
                        'evaluated_faces': len(mesh.polygons), 'materials': materials,
                        'source_uv': uv_info})
    all_jobs.append({'key': key, 'label': label, 'objects': copies, 'sources': sources})
    print('ANATOMY_GEOMETRY', key, sum(len(o.data.polygons) for o in copies), flush=True)

# Start a clean scene to exclude the source compositor, Freestyle, clipping and
# annotations from preview renders. Retain local object coordinates for bump.
scene = bpy.data.scenes.new('Abdominal Bake Preview')
bpy.context.window.scene = scene
bpy.data.batch_remove(ids=originals)
for old_scene in list(bpy.data.scenes):
    if old_scene != scene:
        bpy.data.scenes.remove(old_scene)
bpy.data.batch_remove(ids=[c for c in bpy.data.collections if c.users == 0])
for job in all_jobs:
    collection = bpy.data.collections.new(job['key'])
    scene.collection.children.link(collection)
    for obj in job['objects']:
        collection.objects.link(obj)
        obj.hide_set(False)
for text in list(bpy.data.texts):
    bpy.data.texts.remove(text)

scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 16
scene.cycles.use_denoising = False
scene.render.use_compositing = False
scene.render.use_sequencer = False
scene.render.use_freestyle = False
scene.render.bake.use_selected_to_active = False
scene.render.bake.use_clear = False
scene.render.bake.margin = 16
scene.render.bake.margin_type = 'EXTEND'
scene.render.bake.normal_space = 'TANGENT'
scene.render.bake.normal_r = 'POS_X'
scene.render.bake.normal_g = 'POS_Y'
scene.render.bake.normal_b = 'POS_Z'
scene.view_settings.view_transform = 'Standard'
scene.view_settings.look = 'None'
scene.view_settings.exposure = 0
scene.view_settings.gamma = 1
scene.world = bpy.data.worlds.new('Neutral Bake World')
scene.world.use_nodes = True
scene.world.node_tree.nodes['Background'].inputs['Color'].default_value = (0.12, 0.12, 0.12, 1)
scene.world.node_tree.nodes['Background'].inputs['Strength'].default_value = 0.7
scene.render.resolution_x = 640
scene.render.resolution_y = 640
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = 'PNG'

def select_only(objects):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]

def new_image(key, channel, color):
    im = bpy.data.images.new(key + '_' + channel, width=SIZE, height=SIZE,
                            alpha=(channel == 'MetallicSmoothness'))
    im.colorspace_settings.name = 'sRGB' if channel == 'BaseColor' else 'Non-Color'
    values = np.empty((SIZE * SIZE, 4), dtype=np.float32)
    values[:] = color
    im.pixels.foreach_set(values.ravel())
    return im

def save_image(im, folder):
    im.file_format = 'PNG'
    im.filepath_raw = str(folder / (im.name + '.png'))
    im.save()
    return {'file': Path(im.filepath_raw).name, 'color_space': im.colorspace_settings.name,
            'sha256': hashlib.sha256(Path(im.filepath_raw).read_bytes()).hexdigest()}

def render_preview(job):
    corners = [obj.matrix_world @ Vector(c) for obj in job['objects'] for c in obj.bound_box]
    lo = Vector(tuple(min(v[i] for v in corners) for i in range(3)))
    hi = Vector(tuple(max(v[i] for v in corners) for i in range(3)))
    center = (lo + hi) / 2
    extent = max(hi - lo)
    temp = []
    cam = bpy.data.objects.new('Preview Camera', bpy.data.cameras.new('Preview Camera'))
    scene.collection.objects.link(cam)
    temp.append(cam)
    cam.location = center + Vector((0.16, -2.4, 0.65)) * extent
    cam.rotation_euler = (center-cam.location).to_track_quat('-Z', 'Y').to_euler()
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = extent * 1.25
    cam.data.clip_start = max(extent * 0.001, 0.00001)
    cam.data.clip_end = extent * 10
    scene.camera = cam
    for name, offset, energy in [('Key', (-0.7, -1, 1), 24), ('Fill', (1, -0.6, 0.1), 12)]:
        data = bpy.data.lights.new(name, 'AREA')
        data.energy = energy * extent * extent
        data.shape = 'DISK'
        data.size = extent * 0.8
        light = bpy.data.objects.new(name, data)
        scene.collection.objects.link(light)
        light.location = center + Vector(offset) * extent
        light.rotation_euler = (center-light.location).to_track_quat('-Z', 'Y').to_euler()
        temp.append(light)
    scene.cycles.samples = 32
    scene.cycles.use_denoising = True
    scene.render.filepath = str(WORK / 'Previews' / (job['key'] + '.png'))
    bpy.ops.render.render(write_still=True)
    bpy.data.batch_remove(ids=temp)
    scene.cycles.use_denoising = False
    scene.camera = None

for job in all_jobs:
    key, objects = job['key'], job['objects']
    folder = OUT / key
    folder.mkdir(exist_ok=True)
    print('ANATOMY_BEGIN', key, flush=True)
    for other in all_jobs:
        for obj in other['objects']:
            obj.hide_render = other != job
            obj.hide_set(other != job)
    select_only(objects)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.quads_convert_to_tris(quad_method='BEAUTY', ngon_method='BEAUTY')
    bpy.ops.object.mode_set(mode='OBJECT')
    uv_check = None
    for uv_angle in [45, 30, 15, 1]:
        select_only(objects)
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.uv.smart_project(angle_limit=math.radians(uv_angle), island_margin=0.008,
                                 area_weight=0.0, correct_aspect=True, scale_to_bounds=True)
        bpy.ops.object.mode_set(mode='OBJECT')
        triangles = []
        for obj in objects:
            obj.data.calc_loop_triangles()
            uv = obj.data.uv_layers.active.data
            triangles.extend([[tuple(uv[i].uv) for i in tri.loops] for tri in obj.data.loop_triangles])
        uv_check = check_triangles(triangles)
        print('ANATOMY_UV_CHECK', key, uv_angle, uv_check, flush=True)
        if uv_check['overlapping_samples'] == 0 and uv_check['degenerate_triangles'] == 0:
            break
    assert uv_check['overlapping_samples'] == 0, (key, 'UV overlap after unwrap')
    assert uv_check['degenerate_triangles'] == 0, (key, 'Degenerate UV triangle')
    selected_materials = {m for o in objects for m in o.data.materials}
    materials = [m for m in work_materials.values() if m.material in selected_materials]
    channels = [('BaseColor', 'Base Color', 'EMIT', (0, 0, 0, 1)),
                ('Roughness', 'Roughness', 'EMIT', (0.5, 0.5, 0.5, 1)),
                ('Metallic', 'Metallic', 'EMIT', (0, 0, 0, 1)),
                ('NormalGL', 'NormalGL', 'NORMAL', (0.5, 0.5, 1, 1)),
                ('AO', 'AO', 'AO', (1, 1, 1, 1))]
    if any(m.has_bump for m in materials):
        channels.append(('BumpHeight', 'BumpHeight', 'EMIT', (0, 0, 0, 1)))
    images, map_reports = {}, []
    for channel, route, bake_type, neutral in channels:
        im = new_image(key, channel, neutral)
        for material in materials:
            material.route(route, im)
        scene.cycles.samples = AO_SAMPLES if bake_type == 'AO' else 16
        for obj in objects:
            select_only([obj])
            bpy.ops.object.bake(type=bake_type)
        images[channel] = im
        map_reports.append(save_image(im, folder))
        print('ANATOMY_MAP', key, channel, flush=True)
    rough = np.empty(SIZE * SIZE * 4, dtype=np.float32)
    images['Roughness'].pixels.foreach_get(rough)
    rough = rough.reshape((-1, 4))
    smooth = new_image(key, 'Smoothness', (0.5, 0.5, 0.5, 1))
    values = np.ones_like(rough)
    values[:, :3] = 1 - rough[:, :3]
    smooth.pixels.foreach_set(values.ravel())
    images['Smoothness'] = smooth
    map_reports.append(save_image(smooth, folder))
    packed = new_image(key, 'MetallicSmoothness', (0, 0, 0, 0.5))
    met = np.empty(SIZE * SIZE * 4, dtype=np.float32)
    images['Metallic'].pixels.foreach_get(met)
    met = met.reshape((-1, 4))
    met[:, 1:3] = 0
    met[:, 3] = values[:, 0]
    packed.pixels.foreach_set(met.ravel())
    images['MetallicSmoothness'] = packed
    map_reports.append(save_image(packed, folder))

    # Consolidate source material zones into one new atlas material for this organ.
    final = bpy.data.materials.new(key + '_Baked')
    final.use_nodes = True
    nodes, links = final.node_tree.nodes, final.node_tree.links
    pbr = nodes.get('Principled BSDF')
    for channel, socket in [('BaseColor', 'Base Color'), ('Roughness', 'Roughness'), ('Metallic', 'Metallic')]:
        tex = nodes.new('ShaderNodeTexImage')
        tex.image = images[channel]
        links.new(tex.outputs['Color'], pbr.inputs[socket])
    tex = nodes.new('ShaderNodeTexImage')
    tex.image = images['NormalGL']
    normal = nodes.new('ShaderNodeNormalMap')
    normal.uv_map = 'BakeUV'
    links.new(tex.outputs['Color'], normal.inputs['Color'])
    links.new(normal.outputs[0], pbr.inputs['Normal'])
    for obj in objects:
        obj.data.materials.clear()
        obj.data.materials.append(final)
        for poly in obj.data.polygons:
            poly.material_index = 0
    select_only(objects)
    bpy.ops.wm.obj_export(filepath=str(WORK / 'UVValidation' / (key + '.obj')),
                          export_selected_objects=True, export_materials=False,
                          export_uv=True, export_normals=True,
                          forward_axis='NEGATIVE_Z', up_axis='Y')
    bpy.ops.export_scene.fbx(filepath=str(folder / (key + '_BakeUV.fbx')),
                             use_selection=True, object_types={'MESH'},
                             bake_anim=False, add_leaf_bones=False,
                             use_mesh_modifiers=False, use_tspace=True,
                             axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
                             path_mode='RELATIVE', use_custom_props=False)
    render_preview(job)
    report = {'key': key, 'label': job['label'], 'source_blend': str(source_path.relative_to(ROOT)).replace('\\', '/'),
              'source_sha256': source_hash, 'blender': bpy.app.version_string,
              'resolution': [SIZE, SIZE], 'source_objects': job['sources'],
              'source_materials': [m.report for m in materials], 'maps': map_reports,
              'ao_samples': AO_SAMPLES, 'other_samples': 16, 'padding_pixels': 16,
              'uv_method': 'Multi-object Smart UV Project on evaluated mesh copies',
              'uv_angle_degrees': uv_angle, 'pre_bake_uv_validation': uv_check,
              'ao_context': 'Self occlusion plus other meshes in this organ set; other anatomy excluded',
              'base_color_method': 'Original Principled Base Color input, EMIT bake without lighting',
              'normal_method': 'Original PBR closure, tangent +Y, includes linked bump if present',
              'procedural_bump_preserved': any(m.has_bump for m in materials),
              'bump_height_note': 'Bump driver values, not physical displacement or thickness' if 'BumpHeight' in images else None,
              'original_mesh_compatible': False,
              'requires_mesh': key + '_BakeUV.fbx',
              'not_transferred': ['comic / rim / lighting effects', 'cross-section clipping',
                                  'subsurface scattering and transmission shader behavior'],
              'preview': 'outputs/AnatomyBake/Previews/' + key + '.png'}
    (folder / 'bake_manifest.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    # Images referenced by the final material remain for the review .blend;
    # other maps have already been saved and need not stay in memory.
    for channel, im in images.items():
        if channel not in {'BaseColor', 'Roughness', 'Metallic', 'NormalGL'}:
            bpy.data.images.remove(im)
    print('ANATOMY_DONE', key, flush=True)

for job in all_jobs:
    for obj in job['objects']:
        obj.hide_render = False
        obj.hide_set(False)
for material in work_materials.values():
    bpy.data.materials.remove(material.material)
bpy.ops.outliner.orphans_purge(do_local_ids=True, do_linked_ids=True, do_recursive=True)
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(WORK / ('Abdomen_BakePreview_Repair.blend' if REPAIR else 'Abdomen_BakePreview.blend')), compress=True)
assert hashlib.sha256(source_path.read_bytes()).hexdigest() == source_hash
(OUT / 'batch_manifest.json').write_text(json.dumps({
    'source_sha256': source_hash, 'sets': [key for key in ALL_KEYS if (OUT/key/'bake_manifest.json').exists()],
    'elapsed_seconds': round(time.time() - started, 2),
    'source_not_saved': True, 'resolution': [SIZE, SIZE]}, indent=2), encoding='utf-8')
print('ANATOMY_BATCH_COMPLETE', round(time.time()-started, 2), flush=True)
