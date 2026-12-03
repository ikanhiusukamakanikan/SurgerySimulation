import bpy
from pathlib import Path
from mathutils import Vector

root = Path(__file__).resolve().parent
scene = bpy.context.scene
scene.render.use_compositing = False
scene.render.use_sequencer = False
scene.render.use_freestyle = False
scene.view_settings.view_transform = 'Standard'
scene.view_settings.look = 'None'
scene.view_settings.exposure = 0
scene.view_settings.gamma = 1
for text in list(bpy.data.texts):
    bpy.data.texts.remove(text)
obj = bpy.data.objects['Skin-1_UVSample']
corners = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
low = Vector(tuple(min(v[i] for v in corners) for i in range(3)))
high = Vector(tuple(max(v[i] for v in corners) for i in range(3)))
center = (low + high) / 2
extent = max(high - low)
scene.world.node_tree.nodes['Background'].inputs['Color'].default_value = (0.09, 0.09, 0.09, 1)
scene.world.node_tree.nodes['Background'].inputs['Strength'].default_value = 0.6

def aim(obj, point):
    obj.rotation_euler = (point - obj.location).to_track_quat('-Z', 'Y').to_euler()

cam_data = bpy.data.cameras.new('BakePreviewCamera')
cam = bpy.data.objects.new('BakePreviewCamera', cam_data)
scene.collection.objects.link(cam)
cam.location = center + Vector((extent * 0.1, -extent * 2, extent * 0.15))
aim(cam, center)
cam_data.type = 'ORTHO'
cam_data.ortho_scale = extent * 1.16
cam_data.clip_end = extent * 10
scene.camera = cam
for light in list(bpy.data.objects):
    if light.type == 'LIGHT':
        bpy.data.objects.remove(light, do_unlink=True)
for name, offset, energy in [('Key', (-1, -1, 1), 8), ('Fill', (1, -0.5, 0), 4)]:
    data = bpy.data.lights.new(name, 'AREA')
    data.energy = energy * extent * extent
    data.shape = 'DISK'
    data.size = extent * 0.7
    light = bpy.data.objects.new(name, data)
    scene.collection.objects.link(light)
    light.location = center + Vector(offset) * extent
    aim(light, center)
scene.cycles.samples = 32
scene.cycles.use_denoising = True
scene.render.resolution_x = 768
scene.render.resolution_y = 1024
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = 'PNG'
scene.render.filepath = str(root / 'Skin-1_MeshPreview.png')
scene.render.film_transparent = False
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(root / 'Skin-1_BakePreview.blend'), compress=True)
bpy.ops.render.render(write_still=True)
print('SKIN_PREVIEW_COMPLETE', flush=True)
