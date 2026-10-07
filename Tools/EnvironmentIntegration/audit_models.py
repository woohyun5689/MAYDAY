"""Inspect exported model data only; never opens or runs the game."""
from pathlib import Path
from collections import Counter
import json,struct,math

ROOT=Path(__file__).resolve().parents[2]
report=[]
for path in sorted((ROOT/'Assets/MaydayIslands/Editor/EnvironmentSource').glob('[IS][0-9][0-9].bytes')):
    data=path.read_bytes();offset=4;entry={'code':path.stem,'groups':[]}
    for name in ['Terrain','Vegetation','Relics']:
        count=struct.unpack_from('<i',data,offset)[0];offset+=4
        vertices=[struct.unpack_from('<fff',data,offset+i*16) for i in range(count)];offset+=count*16
        edges=Counter();faces=Counter();degenerate=0;volume=0
        for i in range(0,count,3):
            a,b,c=vertices[i:i+3]
            ab=[b[j]-a[j] for j in range(3)];ac=[c[j]-a[j] for j in range(3)]
            cross=[ab[1]*ac[2]-ab[2]*ac[1],ab[2]*ac[0]-ab[0]*ac[2],ab[0]*ac[1]-ab[1]*ac[0]]
            if sum(x*x for x in cross)<1e-12:degenerate+=1
            volume+=sum(a[j]*cross[j] for j in range(3))/6
            if name=='Terrain':
                tri=[tuple(round(x,4) for x in v) for v in [a,b,c]];faces[tuple(sorted(tri))]+=1
                for j in range(3):edges[tuple(sorted((tri[j],tri[(j+1)%3])))]+=1
        group={'name':name,'triangles':count//3,'nonfinite_vertices':sum(not all(math.isfinite(x) for x in v) for v in vertices),'degenerate_triangles':degenerate}
        if name=='Terrain':group.update(boundary_edges=sum(n==1 for n in edges.values()),nonmanifold_edges=sum(n>2 for n in edges.values()),duplicate_triangles=sum(n-1 for n in faces.values()),signed_volume=round(volume,3))
        entry['groups'].append(group)
    entry['trunks']=struct.unpack_from('<i',data,offset)[0];report.append(entry)
destination=ROOT/'Assets/MaydayIslands/Art/ApprovedEnvironment/model-audit.json'
destination.write_text(json.dumps({'scope':'58 environment models, static mesh inspection only; no game tests or Play Mode','models':report},indent=2),encoding='utf-8')
problems=[{'code':r['code'],**g} for r in report for g in r['groups'] if any(g.get(k,0) for k in ['nonfinite_vertices','degenerate_triangles','boundary_edges','nonmanifold_edges','duplicate_triangles']) or (g['name']=='Terrain' and g['signed_volume']<=0)]
print(json.dumps({'models':len(report),'problems':problems},indent=2))
