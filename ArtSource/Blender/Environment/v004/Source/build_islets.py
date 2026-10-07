from pathlib import Path
import sys,random,json,shutil
sys.path.insert(0,str(Path(__file__).resolve().parent))
import model_common as m
import bpy

bpy.ops.wm.read_factory_settings(use_empty=False)
requested=set(sys.argv[sys.argv.index('--')+1:]) if '--' in sys.argv else set()
if requested:m.REPORT=json.loads((m.ROOT/'Review/model_report.json').read_text(encoding='utf-8'));m.REPORT=[e for e in m.REPORT if e['code'] not in requested]
for code,d in m.DATA['plants'].items():m.TEMPLATES[code]=m.meshdata('VEG_'+code,d['vertices'],d['faces'])
for d in m.DATA['islands']:
    if requested and d['code'] not in requested:continue
    if d['source']=='v003 file preserved':
        oldroot=m.ROOT.parent/'v003';oldreport=json.loads((oldroot/'Review'/'model_report.json').read_text(encoding='utf-8'))
        entry=next(e.copy() for e in oldreport if e['code']==d['code'])
        for folder,filename in [('Models',f"MAYDAY_{d['code']}.blend"),('Exports',f"MAYDAY_{d['code']}.glb"),('Preview',f"{d['code']}.png"),('Preview',f"{d['code']}_Top.png")]:shutil.copy2(oldroot/folder/filename,m.ROOT/folder/filename)
        entry.update(family=d['family'],mature_trees=d['mature_trees_actual'],land_pieces=len(d['polys']));m.REPORT.append(entry)
        continue
    code=d['code'];m.start(code,d['title'])
    terrain=m.meshdata(code+'_Terrain',d['vertices'],d['faces']);o=bpy.data.objects.new(code+'_Terrain',terrain);m.COL.objects.link(o);o.parent=m.ROOTOBJ
    for i,p in enumerate(d['instances']):
        o=bpy.data.objects.new(f"{p['code']}_{i:03d}",m.TEMPLATES[p['code']]);m.COL.objects.link(o);o.parent=m.ROOTOBJ
        x,y,z=p['pos'];o.location=(x,y,m.ground(d,x,y));o.scale=(p['scale'],)*3;o.rotation_euler.z=p['rotation'];o['vegetation_family']=p['code']
    rng=random.Random(int(code[1:])*89)
    if d['family']=='sandbar' or code=='S03':
        for i in range(25):
            x=rng.uniform(-d['rx'],d['rx']);y=rng.uniform(-d['ry'],d['ry']);z=m.ground(d,x,y)
            if .1<z<2.1:m.rock('Loose_gravel',(x,y,z+.04),rng.uniform(.14,.32),i)
        for i in range(4):
            x=rng.uniform(-d['rx']*.7,d['rx']*.7);y=rng.uniform(-d['ry']*.7,d['ry']*.7);z=m.ground(d,x,y);zz=m.ground(d,x+2.2,y+.7)
            if z>.15 and zz>.15:m.rod('Driftwood',(x,y,z+.12),(x+2.2,y+.7,zz+.12),.13,'#94754F')
    if code=='S04':
        existing=set(m.COL.objects);m.PROP_ANCHOR=d['anchor'];m.ruins(d);m.PROP_ANCHOR=None
        for o in set(m.COL.objects)-existing:o.location.x+=d['anchor'][0];o.location.y+=d['anchor'][1]
    m.ROOTOBJ['landform']=d.get('form',d['title']);m.ROOTOBJ['family']=d['family'];m.ROOTOBJ['mature_trees']=d['mature_trees_actual']
    m.deliver(code,d['title'],True)
    entry=m.REPORT[-1];entry['family']=d['family'];entry['mature_trees']=d['mature_trees_actual'];entry['land_pieces']=len(d['polys'])
    (m.ROOT/'Review'/'model_report.json').write_text(json.dumps(m.REPORT,ensure_ascii=False,indent=2),encoding='utf-8')
assert len(m.REPORT)==49
m.REPORT.sort(key=lambda e:e['code'])
(m.ROOT/'Review/model_report.json').write_text(json.dumps(m.REPORT,ensure_ascii=False,indent=2),encoding='utf-8')
print('ISLETS_COMPLETE',len(m.REPORT),flush=True)
