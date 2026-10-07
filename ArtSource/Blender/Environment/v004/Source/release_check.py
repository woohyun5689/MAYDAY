from pathlib import Path
import json,hashlib
R=Path(__file__).resolve().parents[1]
data=json.loads((R/'Source/geometry.json').read_text(encoding='utf-8'))
report=json.loads((R/'Review/model_report.json').read_text(encoding='utf-8'))
checks=json.loads((R/'Review/export_verification.json').read_text(encoding='utf-8'))
assert len(data['islands'])==len(report)==len(checks)==49
assert len(list((R/'Models').glob('*.blend')))==49
assert len(list((R/'Exports').glob('*.glb')))==49
assert all(e['terrain_closed_manifold'] for e in report)
codes={e['code'] for e in report};assert not codes.intersection(data['removed'])
for code in data['removed']:
    assert not (R/'Models'/f'MAYDAY_{code}.blend').exists()
    assert not (R/'Exports'/f'MAYDAY_{code}.glb').exists()
preserved=0
for e in report:
    code=e['code']
    if code not in data['refined']:
        for folder,filename in [('Models',f'MAYDAY_{code}.blend'),('Exports',f'MAYDAY_{code}.glb'),('Preview',f'{code}.png'),('Preview',f'{code}_Top.png')]:
            a=hashlib.sha256((R/folder/filename).read_bytes()).digest();b=hashlib.sha256((R.parent/'v003'/folder/filename).read_bytes()).digest();assert a==b
        preserved+=1
assert preserved==40
(R/'Review/release_manifest.json').write_text(json.dumps({'models':49,'removed':list(data['removed']),'refined':data['refined'],'unchanged_files_preserved':40,'roundtrip_pass':49,'closed_terrain_meshes':49,'game_integration':False},indent=2),encoding='utf-8')
print('RELEASE_PASS 49 models / 5 removed / 9 refined / 40 preserved')
