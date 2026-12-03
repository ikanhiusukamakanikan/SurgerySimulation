import bpy
import json
from pathlib import Path

root = Path(__file__).resolve().parent
report = {"blender_version": bpy.app.version_string, "file": bpy.data.filepath,
          "materials": [], "objects": [], "images": []}

def socket_value(socket):
    value = getattr(socket, "default_value", None)
    if value is None or isinstance(value, (str, int, float, bool)):
        return value
    try:
        return list(value)
    except TypeError:
        return str(value)

def describe_tree(tree, depth=0):
    if tree is None or depth > 5:
        return None
    return {"name": tree.name, "nodes": [
        {"name": n.name, "type": n.bl_idname, "label": n.label,
         "inputs": {s.name: {"value": socket_value(s), "linked": s.is_linked}
                    for s in n.inputs},
         "image": n.image.name if n.type == 'TEX_IMAGE' and n.image else None,
         "operation": getattr(n, "operation", None),
         "blend_type": getattr(n, "blend_type", None),
         "group": describe_tree(n.node_tree, depth+1) if n.type == 'GROUP' else None}
        for n in tree.nodes],
        "links": [[l.from_node.name, l.from_socket.name, l.to_node.name, l.to_socket.name]
                  for l in tree.links]}

for mat in bpy.data.materials:
    if "skin" in mat.name.lower():
        report["materials"].append({"name": mat.name, "users": mat.users,
                                  "nodes": describe_tree(mat.node_tree)})

for obj in bpy.data.objects:
    if obj.type != 'MESH':
        continue
    mats = [slot.material.name if slot.material else None for slot in obj.material_slots]
    if "Skin-1" not in mats:
        continue
    mesh = obj.data
    target_indices = {i for i, name in enumerate(mats) if name == "Skin-1"}
    faces = [p for p in mesh.polygons if p.material_index in target_indices]
    uv_data = []
    for uv in mesh.uv_layers:
        points = [uv.data[i].uv[:] for p in faces for i in p.loop_indices]
        uv_data.append({"name": uv.name, "active_render": uv.active_render,
                        "bounds": [[min(p[j] for p in points), max(p[j] for p in points)]
                                   for j in range(2)] if points else None})
    report["objects"].append({"name": obj.name, "mesh": mesh.name,
                              "vertices": len(mesh.vertices), "polygons": len(mesh.polygons),
                              "skin1_polygons": len(faces), "materials": mats,
                              "uv_layers": uv_data,
                              "scale": list(obj.scale),
                              "modifiers": [{"name": m.name, "type": m.type,
                                             "show_render": m.show_render} for m in obj.modifiers]})

for im in bpy.data.images:
    report["images"].append({"name": im.name, "path": im.filepath,
                            "packed": bool(im.packed_file), "size": list(im.size)})

out = root / "inspection.json"
out.write_text(json.dumps(report, indent=2), encoding="utf-8")
print("SKIN_INSPECTION_SAVED", str(out), flush=True)
print("SKIN1_OBJECTS", len(report["objects"]), flush=True)
