"""Validate baked pixels and shared UVs; author independent Unity assets."""
import csv
import hashlib
import json
import re
import uuid
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
WORK = Path(__file__).resolve().parent
OUT = ROOT / 'Assets/Assets/3D/Texture/HumanTexture/Blender_Baked_Abdomen'
MATERIALS = ROOT / 'Assets/Assets/3D/Material/HumanModel/Baked'
MATERIALS.mkdir(exist_ok=True)
batch = json.loads((OUT / 'batch_manifest.json').read_text(encoding='utf-8'))
baseline = json.loads((WORK / 'source_before.json').read_text(encoding='utf-8'))
for name, expected in baseline.items():
    assert hashlib.sha256((ROOT / name).read_bytes()).hexdigest() == expected, name + ' changed'

def guid_for(path):
    meta = Path(str(path) + '.meta')
    if meta.exists():
        return re.search(r'^guid: (\w+)$', meta.read_text(encoding='utf-8'), re.M)[1]
    return uuid.uuid4().hex

def default_meta(path, folder=False):
    meta = 'fileFormatVersion: 2\nguid: ' + guid_for(path) + '\n'
    if folder:
        meta += 'folderAsset: yes\n'
    meta += 'DefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
    Path(str(path) + '.meta').write_text(meta, encoding='utf-8')

def check_uv(path, resolution=256):
    points, faces = [], []
    if path.suffix == '.npz':
        triangles = np.load(path)['triangles']
        points = triangles.reshape((-1,2)).tolist()
        faces = np.arange(len(points)).reshape((-1,3)).tolist()
    else:
        for line in path.read_text(encoding='utf-8').splitlines():
            if line.startswith('vt '):
                points.append(tuple(map(float, line.split()[1:3])))
            elif line.startswith('f '):
                faces.append([int(c.split('/')[1])-1 for c in line.split()[1:]])
    assert points and faces, path.name
    points = np.array(points)
    assert points.min() >= -1e-5 and points.max() <= 1.00001, path.name
    coverage = np.zeros((resolution, resolution), dtype=np.uint16)
    area = 0.0
    degenerate = 0
    for face in faces:
        polygon_area = 0.0
        for i in range(1, len(face)-1):
            a, b, c = points[[face[0], face[i], face[i+1]]]
            cross = float((b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0]))
            triangle_area = abs(cross) * 0.5
            polygon_area += triangle_area
            if triangle_area < 1e-13:
                continue
            tri = np.array([a, b, c]) * resolution
            lower = np.maximum(np.floor(tri.min(axis=0)-0.5).astype(int), 0)
            upper = np.minimum(np.ceil(tri.max(axis=0)-0.5).astype(int)+1, resolution)
            if np.any(upper <= lower):
                continue
            x, y = np.meshgrid(np.arange(lower[0], upper[0])+0.5,
                               np.arange(lower[1], upper[1])+0.5)
            a, b, c = tri
            denominator = (b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
            u = ((x-a[0])*(c[1]-a[1])-(y-a[1])*(c[0]-a[0]))/denominator
            v = ((b[0]-a[0])*(y-a[1])-(b[1]-a[1])*(x-a[0]))/denominator
            inside = (u > 1e-6) & (v > 1e-6) & (u+v < 1-1e-6)
            coverage[lower[1]:upper[1], lower[0]:upper[0]] += inside.astype(np.uint16)
        area += polygon_area
        degenerate += polygon_area < 1e-12
    covered = int(np.count_nonzero(coverage))
    overlaps = int(np.count_nonzero(coverage > 1))
    assert covered > 100, path.name
    assert overlaps == 0, (path.name, 'UV overlap', overlaps, covered)
    assert area <= 1.001, (path.name, 'UV area exceeds atlas', area)
    assert degenerate == 0, (path.name, 'degenerate UV faces', degenerate)
    return {'uv_faces': len(faces), 'uv_vertices': len(points), 'uv_area': area,
            'degenerate_uv_faces': degenerate, 'coverage_test_resolution': resolution,
            'covered_samples': covered, 'overlapping_samples': overlaps}, coverage > 0

texture_template = (ROOT / 'Assets/Scenes/MainScene/Lightmap-1_comp_dir.png.meta').read_text(encoding='utf-8')
texture_template = texture_template.split('  - serializedVersion: 4\n    buildTarget: Standalone')[0]
texture_template += '  userData: Blender abdomen bake; requires accompanying BakeUV mesh\n  assetBundleName: \n  assetBundleVariant: \n'
material_template = (ROOT / 'Assets/Assets/3D/Material/HumanModel/Skin-1.mat').read_text(encoding='utf-8')
model_template = (ROOT / 'Assets/Assets/3D/FBX/HumanModel.fbx.meta').read_text(encoding='utf-8')
default_meta(OUT, folder=True)
default_meta(MATERIALS, folder=True)
reports, catalog = [], []
for key in batch['sets']:
    folder = OUT / key
    report = json.loads((folder / 'bake_manifest.json').read_text(encoding='utf-8'))
    uv, covered = check_uv(WORK / 'UVValidation' / (key + '_FBXTriangles.npz'))
    texture_guids, images, stats = {}, {}, []
    for item in report['maps']:
        path = folder / item['file']
        with Image.open(path) as image:
            image.verify()
        with Image.open(path) as image:
            assert image.size == (2048, 2048), path.name
            data = np.asarray(image)
            images[path.stem.removeprefix(key+'_')] = data
            digest = hashlib.sha256(path.read_bytes()).hexdigest()
            assert digest == item['sha256'], path.name
            stats.append({'file': path.name, 'mode': image.mode,
                          'extrema': image.getextrema(), 'bytes': path.stat().st_size,
                          'sha256_verified': True})
        channel = path.stem.removeprefix(key + '_')
        guid = guid_for(path)
        texture_guids[channel] = guid
        meta = re.sub(r'^guid: .*$', 'guid: '+guid, texture_template, flags=re.M)
        meta = meta.replace('    sRGBTexture: 0', '    sRGBTexture: '+('1' if channel=='BaseColor' else '0'))
        meta = meta.replace('  textureType: 12', '  textureType: '+('1' if channel=='NormalGL' else '0'))
        if channel == 'NormalGL':
            meta = meta.replace('    externalNormalMap: 0', '    externalNormalMap: 1')
        Path(str(path)+'.meta').write_text(meta, encoding='utf-8')
    # Check actual texture samples inside the UV islands, with V flipped for PNG.
    sample = images['BaseColor'][4::8, 4::8, :3][np.flipud(covered)]
    assert len(sample) and sample.mean() > 1, (key, 'empty base color bake')
    assert np.array_equal(images['MetallicSmoothness'][:, :, 0], images['Metallic'][:, :, 0])
    assert np.array_equal(images['MetallicSmoothness'][:, :, 3], images['Smoothness'][:, :, 0])
    assert np.max(np.abs(images['Roughness'][:, :, 0].astype(int) + images['Smoothness'][:, :, 0].astype(int) - 255)) <= 1
    assert (folder / (key+'_BakeUV.fbx')).read_bytes().startswith(b'Kaydara FBX Binary'), key
    preview = ROOT / report['preview']
    with Image.open(preview) as image:
        image.verify()

    mat_path = MATERIALS / (key+'_Baked.mat')
    material = material_template.replace('m_Name: Skin-1', 'm_Name: '+key+'_Baked')
    if key == 'AbdominalSkin':
        material = material.replace('    RenderType: Opaque', '    RenderType: Opaque\n    DclTissue: Skin')
    material = material.replace('  m_ValidKeywords: []', '  m_ValidKeywords:\n  - _NORMALMAP\n  - _METALLICSPECGLOSSMAP\n  - _OCCLUSIONMAP')
    for slot, channel in {'_BaseMap':'BaseColor', '_MainTex':'BaseColor', '_BumpMap':'NormalGL',
                          '_MetallicGlossMap':'MetallicSmoothness', '_OcclusionMap':'AO'}.items():
        material, count = re.subn(r'(- '+re.escape(slot)+r':\s*\n\s*m_Texture:) \{fileID: 0\}',
                                  r'\1 {fileID: 2800000, guid: '+texture_guids[channel]+', type: 3}', material)
        assert count == 1, (key, slot)
    material = re.sub(r'(- _Smoothness:) [\d.]+', r'\1 1', material)
    for color in ['_BaseColor', '_Color']:
        material = re.sub(r'(- '+color+r':) \{[^}]+\}', r'\1 {r: 1, g: 1, b: 1, a: 1}', material)
    mat_path.write_text(material, encoding='utf-8')
    mat_guid = guid_for(mat_path)
    Path(str(mat_path)+'.meta').write_text('fileFormatVersion: 2\nguid: '+mat_guid+'\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n  userData: Separate baked material\n  assetBundleName: \n  assetBundleVariant: \n', encoding='utf-8')
    model_path = folder / (key+'_BakeUV.fbx')
    remap = ('  externalObjects:\n  - first:\n      type: UnityEngine:Material\n'
             '      assembly: UnityEngine.CoreModule\n      name: '+key+'_Baked\n'
             '    second: {fileID: 2100000, guid: '+mat_guid+', type: 2}\n')
    model_meta = re.sub(r'^guid: .*$', 'guid: '+guid_for(model_path), model_template, flags=re.M)
    model_meta, count = re.subn(r'  externalObjects:.*?(?=  materials:)', remap, model_meta, flags=re.S)
    assert count == 1
    Path(str(model_path)+'.meta').write_text(model_meta, encoding='utf-8')
    default_meta(folder, folder=True)
    result = {'set': key, 'png_count': len(stats), 'all_png_hashes_verified': True,
              'uv': uv, 'base_color_interior_mean_rgb': sample.mean(axis=0).tolist(),
              'packed_channels_verified': True, 'fbx_binary_verified': True,
              'preview_render_verified': True, 'preview_path': report['preview'],
              'unity_import_settings_authored': True, 'unity_editor_validation_run': False,
              'images': stats}
    (folder / 'validation.json').write_text(json.dumps(result, indent=2), encoding='utf-8')
    reports.append(result)
    catalog.append({'set': key, 'name': report['label'],
                    'objects': '; '.join(s['object'] for s in report['source_objects']),
                    'materials': '; '.join(m['material'] for m in report['source_materials']),
                    'maps': len(stats), 'resolution': '2048x2048',
                    'source_bump': report['procedural_bump_preserved'],
                    'requires_mesh': key+'/'+key+'_BakeUV.fbx'})
    print('ANATOMY_VALIDATED', key, 'PNGs', len(stats), 'UV area', round(uv['uv_area'], 3), flush=True)

with (OUT/'bake_catalog.csv').open('w',encoding='utf-8-sig',newline='') as file:
    writer=csv.DictWriter(file,fieldnames=list(catalog[0]))
    writer.writeheader()
    writer.writerows(catalog)
summary={'sets': len(reports), 'png_count': sum(r['png_count'] for r in reports),
         'all_source_hashes_unchanged': True, 'source_files_verified': len(baseline),
         'all_uv_overlap_checks_passed': True, 'all_packed_channels_verified': True,
         'blender_previews_rendered': True, 'unity_editor_validation_run': False,
         'reports': [r['set']+'/validation.json' for r in reports]}
(OUT/'validation_summary.json').write_text(json.dumps(summary,indent=2),encoding='utf-8')
for file in OUT.rglob('*'):
    if file.is_file() and file.suffix in {'.txt','.json','.csv'}:
        default_meta(file)
print(json.dumps(summary,indent=2))
