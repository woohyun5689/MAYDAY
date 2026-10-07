from pathlib import Path
import ast, math, json, random

ROOT=Path(__file__).resolve().parents[1]
BP=ROOT.parents[2]/'Environment'/'Blueprints'/'v004'
ROOT.mkdir(parents=True,exist_ok=True)
ns={'math':math,'random':random,'WOOD':'#7D4721','LEAF':'#306E3B','SOIL':'#647450','GREY':'#7C8380','GRAVEL':'#AAA994','GREEN':'#66A359','SAND':'#E0C487'}
def load_defs(file,names):
    tree=ast.parse(file.read_text(encoding='utf-8'))
    selected=[]
    for node in tree.body:
        name=node.name if isinstance(node,ast.FunctionDef) else node.targets[0].id if isinstance(node,ast.Assign) and isinstance(node.targets[0],ast.Name) else ''
        if name in names:selected.append(node)
    exec(compile(ast.Module(body=selected,type_ignores=[]),str(file),'exec'),ns)

load_defs(BP/'Source'/'drawing_base.py',{'project','tree'})
load_defs(BP/'Source'/'vegetation.py',{'VEG','add_tube','shade','add_crown','make_plant','MIX'})
load_defs(BP/'Source'/'build_blueprints.py',{'delta','boundary','polar','ground','surface','terrain','plantable'})
spec=json.loads((BP/'modeling_specs.json').read_text(encoding='utf-8'))
plants={}
for code,data in ns['VEG'].items():
    v,f=ns['make_plant'](code)
    if code=='P01':
        f.extend([([i for i in range(7,-1,-1)],ns['WOOD']),([48+i for i in range(8)],ns['WOOD'])])
    # Closed buttress wedges replace the drawing-only single triangles.
    if code=='B02':
        new=[]
        for ix,col in f:
            if len(ix)==3 and all(v[j][2]<=1.25 for j in ix):
                a,b,c=[v[j] for j in ix];start=len(v);v.extend([(a[0]*.9,a[1]*.9,.08),(b[0]*.7,b[1]*.7,.08),(c[0]+.12,c[1]+.12,c[2])])
                new.extend([([ix[0],ix[1],start+1,start],col),([ix[1],ix[2],start+2,start+1],col),([ix[2],ix[0],start,start+2],col),([start,start+1,start+2],col)])
        f+=new
    plants[code]={'title':data['name'],'vertices':v,'faces':f}

def close_terrain(d):
    v,f=ns['terrain'](d);n=48;edge=len(v)-n;bottom=len(v)
    for x,y,z in v[edge:bottom]:v.append((x*.96,y*.96,-4.5))
    for i in range(n):f.append(([edge+i,bottom+i,bottom+(i+1)%n,edge+(i+1)%n],'#64746D'))
    f.append(([bottom+i for i in range(n-1,-1,-1)],'#64746D'))
    return v,f

assets=[]
for d in spec['islets']:
    v,f=close_terrain(d)
    instances=[dict(code=code,pos=p[:3],scale=p[3],rotation=p[4]) for p,code in zip(d['plants'],d['species'])]
    rng=random.Random(d['seed']+801)
    for code,count in d['understory_counts'].items():
        added=0
        while added<count:
            x=rng.uniform(-d['rx'],d['rx']);y=rng.uniform(-d['ry'],d['ry'])
            if ns['plantable'](d,x,y):
                instances.append(dict(code=code,pos=(x,y,ns['ground'](d,x,y)),scale=rng.uniform(.8,1.1),rotation=rng.uniform(0,math.tau)));added+=1
    assets.append(dict(code=d['code'],title=d['title'],kind=d['kind'],vertices=v,faces=f,instances=instances,rx=d['rx'],ry=d['ry'],small=True))

for idx,(code,title,kind,rx,ry,geo,trace,wx,wy) in enumerate(spec['major_islands']):
    d=dict(code=code,kind=kind,rx=rx,ry=ry,mainid=code)
    v,f=close_terrain(d);rng=random.Random(idx+601);instances=[]
    count={'I01':52,'I02':21,'I03':9,'I04':8,'I05':42,'I06':48,'I07':0,'I08':30,'I09':68}[code]
    for attempt in range(30000):
        if len(instances)==count:break
        x=rng.uniform(-rx,rx);y=rng.uniform(-ry,ry);z=ns['ground'](d,x,y);r=ns['polar'](d,x,y)[1]
        if r>.76 or z<1.2:continue
        if ns['surface'](d,x,y,z) not in [ns['SOIL'],ns['GREEN'],'#63896D','#A6AC6D']:continue
        if code=='I01' and abs(x)<7:continue
        if code!='I01' and abs(x)<6 and abs(y)<7:continue
        if any((x-p['pos'][0])**2+(y-p['pos'][1])**2<3.3**2 for p in instances):continue
        family='P01' if y<-ry*.25 and rng.random()<.65 else 'W01' if r>.61 else 'B02' if r<.4 and rng.random()<.5 else 'B01'
        instances.append(dict(code=family,pos=(x,y,z),scale=rng.uniform(.8,1.15),rotation=rng.uniform(0,math.tau)))
    assert len(instances)==count,(code,len(instances),count)
    for p in list(instances)[::2]:
        x,y,z=p['pos'];instances.append(dict(code='U01',pos=(x+1,y+.6,z),scale=.9,rotation=0))
    assets.append(dict(code=code,title=title,kind=kind,vertices=v,faces=f,instances=instances,rx=rx,ry=ry,small=False,trace=trace,reference_world_center=(wx,wy)))

data={'blueprint':'v004','unit':'metre','plants':plants,'islands':assets}
(ROOT/'Source'/'geometry.json').write_text(json.dumps(data,ensure_ascii=False),encoding='utf-8')
print('Prepared',len(plants),'plants and',len(assets),'islands')
