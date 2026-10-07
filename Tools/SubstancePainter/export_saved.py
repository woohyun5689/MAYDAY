"""Continue the native Painter export after a storage interruption."""
from pathlib import Path
code=Path('C:/Users/admin/Desktop/mayday_unity/Tools/SubstancePainter/author_library.py').read_text(encoding='utf-8')
exec(code.rsplit('\nwrite_mesh()\n',1)[0],globals(),globals())
def continue_export():
    try:
        result=sp.export.export_project_textures(export_config())
        records=[{'name':r[0],'foundation':r[1],'roughness':r[3],'metallic':r[4],'wear':r[6]} for r in RECIPES]
        files=[p for paths in result.textures.values() for p in paths]
        (SOURCE/'painter-authoring.json').write_text(json.dumps({'application':'Adobe Substance 3D Painter','project':'MAYDAY_SurfaceMasters.spp','materials':records,'textures':files,'testsExecuted':False,'previewsRendered':False,'visualReviewPerformed':False},ensure_ascii=False,indent=2),encoding='utf-8')
        (SOURCE/'authoring-error.txt').unlink(missing_ok=True)
    except Exception:
        (SOURCE/'authoring-error.txt').write_text(traceback.format_exc(),encoding='utf-8');raise
sp.project.execute_when_not_busy(continue_export)
