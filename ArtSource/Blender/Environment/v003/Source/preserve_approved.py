from pathlib import Path
import json,shutil,hashlib
R=Path(__file__).resolve().parents[1];old=R.parent/'v002'
report=json.loads((R/'Review/model_report.json').read_text(encoding='utf-8'))
oldreport=json.loads((old/'Review/model_report.json').read_text(encoding='utf-8'))
checks=[]
for i,entry in enumerate(report):
    code=entry['code']
    if int(code[1:])>4:continue
    original=next(e for e in oldreport if e['code']==code)
    for folder,filename in [('Models',f'MAYDAY_{code}.blend'),('Exports',f'MAYDAY_{code}.glb'),('Preview',f'{code}.png'),('Preview',f'{code}_Top.png')]:
        source=old/folder/filename;dest=R/folder/filename;shutil.copy2(source,dest)
        assert hashlib.sha256(source.read_bytes()).digest()==hashlib.sha256(dest.read_bytes()).digest()
    report[i]={**original,'family':'approved','mature_trees':entry['mature_trees'],'land_pieces':entry['land_pieces']}
    checks.append({'code':code,'blend_glb_and_previews_byte_identical_to_v002':True})
(R/'Review/model_report.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
(R/'Review/approved_preservation.json').write_text(json.dumps(checks,indent=2),encoding='utf-8')
print('APPROVED_PRESERVED',len(checks))
