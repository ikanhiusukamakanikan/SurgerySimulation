"""Read-only inventory of the abdominal anatomy and its material inputs."""
import bpy
import json
from pathlib import Path

OUT = Path(__file__).resolve().parent
EXACT = {'Liver', 'Spleen', 'Kidney.l', 'Kidney.r', 'Stomach', 'Duodenum',
         'Jejunum', 'Ileum', 'Caecum', 'Cecum', 'Ascending colon',
         'Transverse colon', 'Descending colon', 'Sigmoid colon',
         'Greater omentum', 'Lesser omentum', 'Gallbladder', 'Pancreas',
         'Epigastric region.l', 'Epigastric region.r', 'Umbilical region.l',
         'Umbilical region.r', 'Hypogastric region.l', 'Hypogastric region.r'}

def value(socket):
    x = getattr(socket, 'default_value', None)
    if x is None or isinstance(x, (str, int, float, bool)):
        return x
    try:
        return list(x)
    except TypeError:
        return str(x)

def describe(tree, seen=None):
    seen = set() if seen is None else seen
    if tree.name in seen:
        return {'name': tree.name, 'already_described': True}
    seen.add(tree.name)
    return {'name': tree.name,
            'nodes': [{'name': n.name, 'type': n.bl_idname,
                       'inputs': [{'name': s.name, 'value': value(s), 'linked': s.is_linked}
                                  for s in n.inputs],
                       'outputs': [{'name': s.name, 'value': value(s)} for s in n.outputs],
                       'attribute': getattr(n, 'attribute_name', None),
                       'attribute_type': getattr(n, 'attribute_type', None),
                       'group': describe(n.node_tree, seen) if n.type == 'GROUP' else None}
                      for n in tree.nodes],
            'links': [[l.from_node.name, l.from_socket.name, l.to_node.name, l.to_socket.name]
                      for l in tree.links]}

objects, materials = [], {}
for obj in bpy.data.objects:
    if obj.type not in {'MESH', 'CURVE', 'SURFACE'} or obj.name not in EXACT:
        continue
    if obj.type != 'MESH':
        objects.append({'name': obj.name, 'type': obj.type,
                        'materials': [s.name for s in obj.material_slots]})
        for slot in obj.material_slots:
            if slot.material and slot.name not in materials:
                materials[slot.name] = describe(slot.material.node_tree)
        continue
    counts = {}
    for p in obj.data.polygons:
        name = obj.material_slots[p.material_index].name
        counts[name] = counts.get(name, 0) + 1
    uv = []
    for layer in obj.data.uv_layers:
        points = [tuple(p.uv) for p in layer.data]
        uv.append({'name': layer.name, 'nonzero_count': sum(p != (0, 0) for p in points)})
    objects.append({'name': obj.name, 'vertices': len(obj.data.vertices),
                    'faces': len(obj.data.polygons), 'materials': counts,
                    'uv': uv, 'visible': obj.visible_get(),
                    'modifiers': [{'type': m.type, 'render': m.show_render} for m in obj.modifiers]})
    for slot in obj.material_slots:
        if slot.material and slot.name not in materials:
            materials[slot.name] = describe(slot.material.node_tree)

report = {'blender': bpy.app.version_string, 'source': bpy.data.filepath,
          'objects': objects, 'materials': materials,
          'unit_scale': bpy.context.scene.unit_settings.scale_length,
          'unit_system': bpy.context.scene.unit_settings.system}
(OUT / 'inspection.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
print('ANATOMY_INSPECTION_COMPLETE', len(objects), len(materials), flush=True)
for o in objects:
    print(o['name'], o['materials'], 'UV', o.get('uv', []), flush=True)
print('RELATED_NAMES', [(o.name, o.type) for o in bpy.data.objects
                        if any(s in o.name.lower() for s in ('jejunum', 'ileum', 'caecum', 'cecum', 'intestine'))
                        and not o.name.endswith(('.t', '.j'))], flush=True)
