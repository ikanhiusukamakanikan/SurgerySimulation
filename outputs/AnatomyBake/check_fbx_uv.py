"""Read back the exported FBX files and record their actual UV triangles."""
import bpy
import hashlib
import json
from pathlib import Path
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
WORK = Path(__file__).resolve().parent
OUT = ROOT / 'Assets/Assets/3D/Texture/HumanTexture/Blender_Baked_Abdomen'
batch = {'sets': [p.parent.name for p in sorted(OUT.glob('*/bake_manifest.json'))]}
cache_path = WORK/'fbx_roundtrip.json'
cache = {r['set']:r for r in json.loads(cache_path.read_text(encoding='utf-8'))} if cache_path.exists() else {}
reports = []
for key in batch['sets']:
    bpy.data.batch_remove(ids=list(bpy.data.objects))
    path = OUT / key / (key+'_BakeUV.fbx')
    digest = hashlib.sha256(path.read_bytes()).hexdigest()
    if key in cache and cache[key].get('fbx_sha256') == digest:
        reports.append(cache[key])
        continue
    bpy.ops.import_scene.fbx(filepath=str(path), use_anim=False)
    triangles, names, materials, face_count = [], [], set(), 0
    for obj in bpy.context.scene.objects:
        if obj.type != 'MESH':
            continue
        mesh = obj.data
        assert len(mesh.uv_layers) == 1, (key, obj.name, 'UV layer count')
        uv = mesh.uv_layers[0].data
        mesh.calc_loop_triangles()
        for tri in mesh.loop_triangles:
            triangles.append([tuple(uv[i].uv) for i in tri.loops])
        names.append(obj.name)
        materials.update(m.name for m in mesh.materials if m)
        face_count += len(mesh.polygons)
    assert triangles, key
    assert key+'_Baked' in materials, (key, materials)
    array = np.array(triangles, dtype=np.float64)
    np.savez_compressed(WORK/'UVValidation'/(key+'_FBXTriangles.npz'), triangles=array)
    reports.append({'set':key,'fbx_sha256':digest,'objects':names,'materials':sorted(materials),
                    'polygons':face_count,'triangles':len(triangles),
                    'uv_bounds':[float(array.min()),float(array.max())]})
    print('FBX_ROUNDTRIP_VERIFIED',key,len(triangles),flush=True)
(WORK/'fbx_roundtrip.json').write_text(json.dumps(reports,indent=2),encoding='utf-8')
print('FBX_ROUNDTRIP_COMPLETE',flush=True)
