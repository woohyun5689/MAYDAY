from pathlib import Path
from collections import Counter
import json
import xml.etree.ElementTree as ET
from PIL import Image, ImageOps, ImageDraw
from pypdf import PdfReader

root=Path(__file__).resolve().parents[1]
pdf=next(root.glob('*.pdf'))
pages=PdfReader(pdf).pages
assert len(pages)==14
spec=json.loads((root/'modeling_specs.json').read_text(encoding='utf-8'))
checks=[]
for island in spec['islets']:
    assert Counter(island['species'])==Counter({k:v for k,v in island['mix'].items() if v})
    assert len(island['plants'])==island['trees']==sum(island['mix'].values())
    checks.append({'island':island['code'],'mature_trees':island['trees'],'mix':island['mix'],'understory':island['understory_counts']})
svgs=list((root/'SVG').glob('*.svg'));assert len(svgs)==14
for path in svgs:ET.parse(path)
images=sorted((root/'Preview').glob('sheet-*.png'));assert len(images)==14
for start in range(0,14,4):
    montage=Image.new('RGB',(1500,1100),'#D8DEDA')
    for j,path in enumerate(images[start:start+4]):
        im=Image.open(path);im.thumbnail((742,545));montage.paste(im,((j%2)*750,(j//2)*550))
    montage.save(root/'Review'/f'review-{start+1:02d}.png')
report={'version':'v004','pdf_pages':14,'svg_files':14,'rendered_pages':14,'checks':checks,'visual_review':'Pending visual inspection','scope':'Design artifact only; no game integration'}
(root/'Review'/'blueprint_review.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'pdf_pages':14,'svg_files':14,'rendered_pages':14,'mixtures_verified':checks},ensure_ascii=False))
