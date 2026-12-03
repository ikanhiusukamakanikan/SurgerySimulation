"""Put organ materials in the model's material folder, preserving asset GUIDs."""
import hashlib
import json
import re
import uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
TEXTURES = ROOT/'Assets/Assets/3D/Texture/HumanTexture/Blender_Baked_Abdomen'
MATERIALS = ROOT/'Assets/Assets/3D/Material/HumanModel/Baked'
assert MATERIALS.resolve().is_relative_to(ROOT.resolve())
MATERIALS.mkdir(exist_ok=True)
meta = Path(str(MATERIALS)+'.meta')
if not meta.exists():
    meta.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n',encoding='utf-8')
batch=json.loads((TEXTURES/'batch_manifest.json').read_text(encoding='utf-8'))
bindings=[]
for key in batch['sets']:
    old=TEXTURES/key/(key+'_Baked.mat')
    new=MATERIALS/(key+'_Baked.mat')
    assert old.resolve().is_relative_to(TEXTURES.resolve())
    assert new.resolve().is_relative_to(MATERIALS.resolve())
    if old.exists():
        assert not new.exists(),new
        digest=hashlib.sha256(old.read_bytes()).hexdigest()
        old.rename(new)
        Path(str(old)+'.meta').rename(Path(str(new)+'.meta'))
        assert hashlib.sha256(new.read_bytes()).hexdigest()==digest
    text=new.read_text(encoding='utf-8')
    mat_guid=re.search(r'^guid: (\w+)',Path(str(new)+'.meta').read_text(encoding='utf-8'),re.M)[1]
    textures={}
    for slot in ['_BaseMap','_BumpMap','_MetallicGlossMap','_OcclusionMap']:
        match=re.search(r'- '+slot+r':\s*\n\s*m_Texture: \{fileID: 2800000, guid: (\w+)',text)
        assert match,(key,slot)
        textures[slot]=match[1]
    fbx_meta=(TEXTURES/key/(key+'_BakeUV.fbx.meta')).read_text(encoding='utf-8')
    assert 'guid: '+mat_guid+', type: 2}' in fbx_meta,key
    bindings.append({'set':key,'material':new.relative_to(ROOT).as_posix(),
                     'material_guid':mat_guid,'texture_guids':textures,
                     'mesh':(TEXTURES/key/(key+'_BakeUV.fbx')).relative_to(ROOT).as_posix()})
(ROOT/'outputs/AnatomyBake/material_bindings.json').write_text(json.dumps(bindings,indent=2),encoding='utf-8')
print('ORGAN_MATERIALS_READY',len(bindings),'GUIDs and FBX references preserved')
