import json
from pathlib import Path
import substance_painter as sp
resources=sp.resource.search('s:starterassets')
names=['wood','bark','leaf','sand','rock','stone','metal','steel','paint','fabric','skin','rubber','leather','concrete','grass']
entries=[{'name':r.gui_name(),'url':r.identifier().url()} for r in resources if sp.resource.Usage.BASE_MATERIAL in r.usages()]
folder=Path('C:/Users/admin/Desktop/mayday_unity/ArtSource/SubstancePainter');folder.mkdir(parents=True,exist_ok=True)
(folder/'resource-catalog.json').write_text(json.dumps({'api':sp.__version__,'project_open':sp.project.is_open(),'resources':entries},ensure_ascii=False),encoding='utf-8')
