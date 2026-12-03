"""Assemble the delivered FBX copies into one review file, with baked maps."""
import bpy
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
WORK = Path(__file__).resolve().parent
OUT = ROOT/'Assets/Assets/3D/Texture/HumanTexture/Blender_Baked_Abdomen'
batch = json.loads((OUT/'batch_manifest.json').read_text(encoding='utf-8'))
bpy.data.batch_remove(ids=list(bpy.data.objects))
scene = bpy.context.scene
scene.name = 'Baked Abdomen Review'
for key in batch['sets']:
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(OUT/key/(key+'_BakeUV.fbx')), use_anim=False)
    objects = [o for o in bpy.data.objects if o not in before]
    collection = bpy.data.collections.new(key)
    scene.collection.children.link(collection)
    material = bpy.data.materials.new(key+'_Review')
    material.use_nodes = True
    tree = material.node_tree
    pbr = tree.nodes.get('Principled BSDF')
    for channel, socket in [('BaseColor','Base Color'),('Roughness','Roughness'),('Metallic','Metallic')]:
        tex=tree.nodes.new('ShaderNodeTexImage')
        tex.image=bpy.data.images.load(str(OUT/key/(key+'_'+channel+'.png')), check_existing=True)
        tex.image.colorspace_settings.name='sRGB' if channel=='BaseColor' else 'Non-Color'
        tree.links.new(tex.outputs['Color'],pbr.inputs[socket])
    tex=tree.nodes.new('ShaderNodeTexImage')
    tex.image=bpy.data.images.load(str(OUT/key/(key+'_NormalGL.png')),check_existing=True)
    tex.image.colorspace_settings.name='Non-Color'
    normal=tree.nodes.new('ShaderNodeNormalMap')
    normal.uv_map='BakeUV'
    tree.links.new(tex.outputs['Color'],normal.inputs['Color'])
    tree.links.new(normal.outputs[0],pbr.inputs['Normal'])
    for obj in objects:
        for old in list(obj.users_collection):
            old.objects.unlink(obj)
        collection.objects.link(obj)
        if obj.type=='MESH':
            obj.data.materials.clear()
            obj.data.materials.append(material)
            for p in obj.data.polygons: p.material_index=0
scene.render.engine='CYCLES'
scene.render.use_freestyle=False
scene.render.use_compositing=False
scene.render.use_sequencer=False
scene.view_settings.view_transform='Standard'
scene.view_settings.look='None'
bpy.ops.outliner.orphans_purge(do_local_ids=True,do_linked_ids=True,do_recursive=True)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(WORK/'Abdomen_BakePreview.blend'),compress=True)
print('ASSEMBLED_PREVIEW_COMPLETE',len(batch['sets']),flush=True)
