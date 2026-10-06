"""Run with Blender --background --threads 4 --python-exit-code 1 --python build_props.py.
Pass -- materials, kits, supplies, hammer to build a single group.
"""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
import props_common as p

def hammer():
    p.start('RepairHammer','수리 망치','','repair_tool')
    p.box('Ash shaft',(0,0,.105),(.045,.047,.43),'Wood',.009)
    p.box('Rubber hand grip',(0,0,-.025),(.056,.058,.18),'Dark',.012)
    for z in [-.09,-.058,-.026,.006,.038]:
        p.box('Grip ribs',(0,0,z),(.059,.061,.009),'Navy',.003)
    p.box('Grip pommel',(0,0,-.109),(.061,.064,.021),'Orange',.006)
    p.box('Forged head',(0,0,.30),(.12,.24,.105),'Metal',.015)
    p.box('Striking face',(0,.135,.30),(.115,.04,.12),'Metal',.007)
    p.box('Head centre band',(0,-.003,.30),(.123,.068,.108),'Navy',.006)
    p.box('Compact peen',(0,-.15,.30),(.08,.09,.075),'Metal',.009)
    p.cyl('Handle wedge',(0,0,.358),.012,.008,'Copper')
    p.marker('Grip',(0,0,0)); p.marker('Contact',(0,.155,.30))
    p.finish()

groups=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else ['materials','kits','supplies','hammer']
for group in groups:
    if group=='hammer': hammer()
    else:
        module={'materials':'materials_props','kits':'repair_kits','supplies':'supplies_props'}[group]
        __import__(module).build()
