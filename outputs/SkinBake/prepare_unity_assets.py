"""Validate the bake and write import settings plus a separate URP material."""
import hashlib
import json
import re
import uuid
from pathlib import Path
from PIL import Image
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/Assets/3D/Texture/HumanTexture/Skin-1_Baked"
manifest_path = OUT / "bake_manifest.json"
manifest = json.loads(manifest_path.read_text(encoding='utf-8'))
expected_originals = {
    'Assets/Assets/3D/Blender/HumanModel.blend': '84e27208a721e7963c301a80b318a7e054706ea92de554f9fa100f38bd0fd689',
    'Assets/Assets/3D/Material/HumanModel/Skin-1.mat': 'd5ec8b58650a96a4d31a3d8424dd5c24f852ec80036afbcec3d39ebbda988948',
    'Assets/Assets/3D/FBX/HumanModel.fbx': '8906a288854317a60547106baebde4fdc72060a8eb7d821f4052c55e97a46422',
}
for name, expected_hash in expected_originals.items():
    assert hashlib.sha256((ROOT / name).read_bytes()).hexdigest() == expected_hash, name

def guid_for(path):
    meta = Path(str(path) + '.meta')
    if meta.exists():
        return re.search(r'^guid: ([a-f0-9]+)$', meta.read_text(encoding='utf-8'), re.M)[1]
    return uuid.uuid4().hex

texture_template = (ROOT / 'Assets/Scenes/MainScene/Lightmap-1_comp_dir.png.meta').read_text(encoding='utf-8')
texture_template = texture_template.split('  - serializedVersion: 4\n    buildTarget: Standalone')[0]
texture_template += '  userData: Skin-1 Blender bake; atlas requires Skin-1_UVSample UVs\n  assetBundleName: \n  assetBundleVariant: \n'
texture_guids = {}
validation = []
for item in manifest['maps']:
    path = OUT / item['file']
    with Image.open(path) as im:
        im.verify()
    with Image.open(path) as im:
        assert im.size == (2048, 2048), path.name
        pixels = np.asarray(im)
        stats = {'file': path.name, 'size': list(im.size), 'mode': im.mode,
                 'extrema': im.getextrema(), 'bytes': path.stat().st_size,
                 'sha256_matches_manifest': hashlib.sha256(path.read_bytes()).hexdigest() == item['sha256']}
        assert stats['sha256_matches_manifest'], path.name
        validation.append(stats)
    key = path.stem.removeprefix('Skin-1_')
    tex_guid = guid_for(path)
    texture_guids[key] = tex_guid
    meta = re.sub(r'^guid: .*$', 'guid: ' + tex_guid, texture_template, flags=re.M)
    meta = meta.replace('    sRGBTexture: 0', '    sRGBTexture: ' + ('1' if key == 'BaseColor' else '0'))
    meta = meta.replace('  textureType: 12', '  textureType: ' + ('1' if key == 'NormalGL' else '0'))
    if key == 'NormalGL':
        meta = meta.replace('    externalNormalMap: 0', '    externalNormalMap: 1')
    Path(str(path) + '.meta').write_text(meta, encoding='utf-8')

# Check packed map against independently saved channel images.
packed = np.asarray(Image.open(OUT / 'Skin-1_MetallicSmoothness.png'))
metal = np.asarray(Image.open(OUT / 'Skin-1_Metallic.png'))
smooth = np.asarray(Image.open(OUT / 'Skin-1_Smoothness.png'))
assert packed.shape[2] == 4
assert np.array_equal(packed[:, :, 0], metal[:, :, 0])
assert np.array_equal(packed[:, :, 3], smooth[:, :, 0])

# Validate OBJ UV triangles cover area rather than reproducing degenerate source UVs.
uvs, uv_faces = [], []
for line in (OUT / 'Skin-1_UVSample.obj').read_text(encoding='utf-8').splitlines():
    if line.startswith('vt '):
        uvs.append(tuple(map(float, line.split()[1:3])))
    elif line.startswith('f '):
        uv_faces.append([int(corner.split('/')[1]) - 1 for corner in line.split()[1:]])
assert uvs and uv_faces
areas = []
for face in uv_faces:
    a = np.asarray(uvs[face[0]])
    area = 0.0
    for i in range(1, len(face)-1):
        b, c = np.asarray(uvs[face[i]]), np.asarray(uvs[face[i+1]])
        area += abs(float(np.cross(b-a, c-a))) / 2
    areas.append(area)
assert all(-0.000001 <= n <= 1.000001 for uv in uvs for n in uv)
assert sum(areas) > 0.1, sum(areas)

mat_path = OUT / 'Skin-1_Baked_UVSample.mat'
material = (ROOT / 'Assets/Assets/3D/Material/HumanModel/Skin-1.mat').read_text(encoding='utf-8')
material = material.replace('m_Name: Skin-1', 'm_Name: Skin-1_Baked_UVSample')
material = material.replace('  m_ValidKeywords: []', '  m_ValidKeywords:\n  - _NORMALMAP\n  - _METALLICSPECGLOSSMAP\n  - _OCCLUSIONMAP')
for slot, key in {'_BaseMap':'BaseColor', '_MainTex':'BaseColor', '_BumpMap':'NormalGL',
                  '_MetallicGlossMap':'MetallicSmoothness', '_OcclusionMap':'AO'}.items():
    pattern = r'(- ' + re.escape(slot) + r':\s*\n\s*m_Texture:) \{fileID: 0\}'
    material, count = re.subn(pattern, r'\1 {fileID: 2800000, guid: ' + texture_guids[key] + ', type: 3}', material)
    assert count == 1, slot
material = re.sub(r'(- _Smoothness:) [\d.]+', r'\1 1', material)
for color in ['_BaseColor', '_Color']:
    material = re.sub(r'(- ' + color + r':) \{[^}]+\}', r'\1 {r: 1, g: 1, b: 1, a: 1}', material)
mat_path.write_text(material, encoding='utf-8')
Path(str(mat_path)+'.meta').write_text('fileFormatVersion: 2\nguid: '+guid_for(mat_path)+'\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n  userData: Separate sample; original Skin-1 unchanged\n  assetBundleName: \n  assetBundleVariant: \n', encoding='utf-8')

validation_report = {
    'all_png_valid': True, 'all_source_hashes_unchanged': True,
    'packed_metallic_and_smoothness_match': True,
    'uv_vertices': len(uvs), 'uv_faces': len(uv_faces), 'uv_area': sum(areas),
    'degenerate_uv_faces': sum(a < 1e-12 for a in areas),
    'images': validation,
    'unity_import_settings_authored': True,
    'unity_editor_validation_run': False,
}
(OUT / 'validation.json').write_text(json.dumps(validation_report, indent=2), encoding='utf-8')
print(json.dumps(validation_report, indent=2))
