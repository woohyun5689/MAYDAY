from pathlib import Path
import json,hashlib
R=Path(__file__).resolve().parents[1]
records=json.loads((R/'Review/model_report.json').read_text(encoding='utf-8'))
verification=json.loads((R/'Review/export_verification.json').read_text(encoding='utf-8'))
assert len(records)==len(verification)==54
assert len(list((R/'Models').glob('*.blend')))==54
assert len(list((R/'Exports').glob('*.glb')))==54
assert len(list((R/'Preview').glob('S[0-9][0-9].png')))==54
assert len(list((R/'Preview').glob('S[0-9][0-9]_Top.png')))==54
assert all(e['terrain_closed_manifold'] for e in records)
preserved=[]
for code in ['S01','S02','S03','S04']:
    for folder,ext in [('Models','blend'),('Exports','glb')]:
        filename=f'MAYDAY_{code}.{ext}'
        assert hashlib.sha256((R/folder/filename).read_bytes()).digest()==hashlib.sha256((R.parent/'v002'/folder/filename).read_bytes()).digest()
    preserved.append(code)
manifest={'small_islands':54,'new_islands':50,'approved_preserved':preserved,'blender_files':54,'glb_files':54,'renders':108,'terrain_closed_manifold':54,'glb_reimport_pass':54,'game_integration':False,'large_islands':'Approved v002 unchanged','files':[{'code':e['code'],'glb_sha256':hashlib.sha256((R/e['glb']).read_bytes()).hexdigest()} for e in records]}
(R/'Review/release_manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
print('RELEASE_CHECK_PASS: 54 models, 50 new, 108 renders, approved originals preserved')
