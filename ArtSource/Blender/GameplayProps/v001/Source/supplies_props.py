"""Five editable MAYDAY survival supplies; metres, +Y front, +Z up.

All visible details are geometry. Helpers own scene creation, versioned saves,
exports and previews. This module does not touch character or plane sources.
"""
from math import sin, cos, pi

import props_common as p


def fuel_can():
    p.start('FuelCan', '연료통', 'Fuel')
    # Broad rounded tank, stamped X braces, cap on the high right shoulder.
    p.box('Tank_Main', (0, 0, .269), (.435, .257, .538), 'Yellow', bevel=.035)
    p.box('Tank_BaseRim', (0, 0, .026), (.455, .270, .052), 'Navy', bevel=.018)
    p.box('Tank_LowerSeam', (0, 0, .059), (.444, .265, .015), 'Yellow', bevel=.006)
    p.box('Tank_Shoulder', (.063, 0, .540), (.308, .250, .072), 'Yellow', bevel=.031)
    p.box('Cap_RaisedShoulder', (.148, 0, .568), (.136, .167, .069), 'Yellow', bevel=.022)
    p.cyl('Filler_Neck', (.148, 0, .606), .048, .035, 'Metal', vertices=20)
    p.cyl('Filler_Cap', (.148, 0, .633), .058, .027, 'Dark', vertices=20)
    p.cyl('Filler_CapTop', (.148, 0, .649), .046, .008, 'Yellow', vertices=20)
    for j in range(4):
        angle=j*pi/2
        p.box('Cap_Grip_%02d'%j,
              (.148+.054*sin(angle), .054*cos(angle), .637),
              (.017, .019, .024), 'Dark', bevel=.004, rot=(0,0,-angle))
    # The open grip is deliberately detached from the tank shoulder above z=.58.
    p.tube('Carry_Handle', [(-.135,0,.533),(-.135,0,.623),(-.112,0,.653),
                           (-.004,0,.653),(.019,0,.623),(.019,0,.554)], .024, 'Yellow')
    p.rod('Handle_GripInset', (-.105,0,.653),(-.012,0,.653), .014, 'Navy')
    for front in (-1,1):
        y=front*.133
        p.rod('Pressed_Brace_A',(-.151,y,.133),(.150,y,.345),.0065,'Orange')
        p.rod('Pressed_Brace_B',(.151,y,.133),(-.150,y,.345),.0065,'Orange')
        p.box('Stamped_Center',(0,y,.239),(.046,.012,.047),'Yellow',bevel=.010)
    p.box('Fuel_Badge',(0,.135,.438),(.236,.014,.099),'Navy',bevel=.015)
    p.text_label('Fuel_Text','FUEL',(0,.144,.447),.038,'Cream')
    p.text_label('Capacity_Text','20 L',(0,.144,.411),.023,'Yellow')
    p.box('Pour_DirectionMark',(.150,.139,.519),(.059,.014,.016),'Cream',bevel=.004)
    p.marker('Grip',( -.060,0,.650))
    p.marker('Pour',(.148,0,.654))
    p.finish()


def extinguisher():
    p.start('Extinguisher', '소화기', 'Extinguisher')
    p.cyl('Foot_Ring',(0,0,.025),.112,.050,'Dark',vertices=24)
    p.cyl('Pressure_Body',(0,0,.252),.105,.418,'Red',vertices=24)
    p.sphere('Rounded_Shoulder',(0,0,.446),(.105,.105,.090),'Red')
    p.ring('Lower_ProtectiveBead',(0,0,.067),.103,.008,'Red')
    p.cyl('Shoulder_Neck',(0,0,.529),.037,.063,'Metal',vertices=16)
    p.box('Valve_Block',(0,0,.571),(.095,.074,.057),'Metal',bevel=.013)
    p.box('Valve_Top',(0,-.017,.611),(.116,.117,.027),'Dark',bevel=.012,rot=(.11,0,0))
    p.box('Operating_Lever',(0,-.020,.635),(.112,.124,.015),'Red',bevel=.007,rot=(.06,0,0))
    p.tube('Carry_Loop',[(-.049,-.019,.579),(-.049,-.068,.605),
                         (.049,-.068,.605),(.049,-.019,.579)],.010,'Dark')
    # Gauge faces forward; the needle and safe zone remain actual geometry.
    p.cyl('Gauge_Housing',(0,.083,.556),.036,.028,'Metal',axis='Y',vertices=20)
    p.cyl('Gauge_Face',(0,.100,.556),.028,.007,'Cream',axis='Y',vertices=20)
    p.ring('Gauge_Rim',(0,.106,.556),.030,.004,'Dark',rot=(pi/2,0,0))
    p.tube('Gauge_SafeZone',[(-.011,.111,.579),(0,.111,.582),(.012,.111,.577)],.003,'Teal')
    p.rod('Gauge_Needle',(0,.112,.556),(.012,.112,.574),.0025,'Navy')
    p.sphere('Gauge_NeedleHub',(0,.113,.556),(.004,.002,.004),'Navy')
    p.ring('Safety_Pin',(-.063,-.002,.585),.015,.0035,'Metal',rot=(pi/2,0,0))
    # Hose follows the side of the cylinder and terminates in a stowed nozzle.
    p.tube('Flexible_Hose',[(.043,-.008,.572),(.112,-.009,.564),
                           (.153,-.008,.528),(.159,-.008,.454),
                           (.157,-.006,.357),(.146,.012,.279),
                           (.143,.030,.242)],.011,'Dark')
    p.cyl('Hose_Nozzle',(.143,.030,.207),.024,.086,'Dark',vertices=16)
    p.cyl('Nozzle_Collar',(.143,.030,.244),.027,.019,'Metal',vertices=16)
    p.cyl('Nozzle_Opening',(.143,.030,.161),.018,.006,'Navy',vertices=16)
    p.box('Hose_StowClip',(.110,.021,.231),(.044,.059,.033),'Red',bevel=.007)
    p.cyl('Safety_LabelBand',(0,0,.299),.1065,.151,'Cream',vertices=24)
    p.text_label('Fire_Text','FIRE',(0,.111,.321),.030,'Red')
    p.text_label('Safety_Text','SOS',(0,.111,.279),.022,'Navy')
    p.box('Label_Footer',(0,.108,.244),(.098,.009,.006),'Navy',bevel=.002)
    p.marker('Grip',(0,-.035,.611))
    p.marker('Spray',(.143,.030,.157))
    p.finish()


def ration():
    p.start('Ration', '비상 식량 상자', 'Ration')
    # A sealed rectangular food tin: rolled top rim, tamper bands, broad label.
    p.box('Tin_Body',(0,0,.221),(.568,.477,.412),'Cream',bevel=.034)
    p.box('Tin_BaseRim',(0,0,.014),(.589,.499,.028),'Olive',bevel=.013)
    p.box('Tin_LidGasket',(0,0,.429),(.582,.491,.018),'Dark',bevel=.013)
    p.box('Tin_SealedLid',(0,0,.452),(.600,.510,.048),'Olive',bevel=.020)
    p.box('Lid_CenterPanel',(0,0,.474),(.465,.377,.010),'Cream',bevel=.018)
    for sign in (-1,1):
        x=sign*.199
        for front in (-1,1):
            p.box('Tamper_Band_Face',(x,front*.241,.246),(.044,.014,.408),'Orange',bevel=.004)
        p.box('Tamper_Band_Top',(x,0,.481),(.044,.493,.018),'Orange',bevel=.004)
    p.box('Food_Label',(0,.245,.249),(.315,.013,.220),'Teal',bevel=.017)
    p.text_label('Rations_Text','RATIONS',(0,.256,.300),.038,'Cream')
    p.text_label('Days_Text','3 DAYS',(0,.256,.235),.030,'Cream')
    p.box('Food_LabelRule',(0,.255,.190),(.205,.006,.008),'Yellow',bevel=.003)
    for sign in (-1,1):
        for z in (.069,.401):
            p.cyl('Tin_CornerSeal',(sign*.245,.244,z),.009,.010,'Metal',axis='Y',vertices=12)
    p.ring('Pull_Tab',(.091,.004,.484),.027,.004,'Metal')
    p.box('Pull_Tab_Hinge',(.065,.004,.480),(.027,.018,.010),'Metal',bevel=.004)
    p.marker('Grip',(0,0,.454))
    p.marker('Consume',(0,.258,.254))
    p.finish()


def water_bottle():
    p.start('WaterBottle', '물병', 'Water')
    # Opaque canteen plastic. The graphic stripe wraps around the cylinder.
    p.cyl('Bottle_FlatFoot',(0,0,.012),.086,.024,'Dark',vertices=24)
    p.sphere('Bottle_RoundedBottom',(0,0,.076),(.096,.096,.067),'Teal')
    p.cyl('Bottle_Body',(0,0,.214),.096,.297,'Teal',vertices=24)
    p.sphere('Bottle_Shoulder',(0,0,.355),(.096,.096,.070),'Teal')
    p.cyl('Bottle_Neck',(0,0,.421),.047,.058,'Teal',vertices=20)
    p.ring('Bottle_LowerRib',(0,0,.102),.095,.005,'Blue')
    p.ring('Bottle_UpperRib',(0,0,.332),.095,.005,'Blue')
    p.cyl('Bottle_LabelBand',(0,0,.232),.0975,.105,'Cream',vertices=24)
    p.text_label('Water_Text','H2O',(0,.103,.238),.035,'Navy')
    p.box('Water_LabelRule',(0,.099,.201),(.063,.007,.005),'Teal',bevel=.002)
    p.cyl('Cap_Seal',(0,0,.443),.055,.014,'Navy',vertices=20)
    p.cyl('Cap_Body',(0,0,.468),.059,.045,'Yellow',vertices=20)
    p.cyl('Cap_Top',(0,0,.495),.055,.010,'Navy',vertices=20)
    for j in range(8):
        a=2*pi*j/8
        p.box('Cap_Grip_%02d'%j,(.059*sin(a),.059*cos(a),.469),
              (.007,.013,.029),'Yellow',bevel=.003,rot=(0,0,-a))
    p.ring('Cap_TetherLoop',(.065,0,.468),.016,.004,'Navy',rot=(pi/2,0,0))
    p.marker('Grip',(0,0,.260))
    p.marker('Drink',(0,0,.500))
    p.finish()


def flare_launcher():
    p.start('FlareLauncher', '비상 신호탄 발사기', 'FlareGun')
    # Compact rescue equipment, one short orange tube and a dark swept grip.
    p.cyl('Single_Barrel',(0,.075,.362),.055,.410,'Orange',axis='Y',vertices=24)
    p.cyl('Barrel_RescueBand',(0,.180,.362),.057,.052,'Yellow',axis='Y',vertices=24)
    p.cyl('Rear_Breech',(0,-.174,.362),.060,.088,'Dark',axis='Y',vertices=20)
    p.cyl('Rear_BreechCap',(0,-.220,.362),.052,.011,'Orange',axis='Y',vertices=20)
    p.box('Receiver',(0,-.083,.290),(.140,.220,.117),'Orange',bevel=.018)
    # Place the rotated grip's lowest corner exactly on the common ground plane.
    tilt=.28
    grip_height=.231
    grip_depth=.107
    grip_z=(grip_height*cos(tilt)+grip_depth*sin(tilt))*.5
    p.box('Dark_Grip',(0,-.144,grip_z),(.098,grip_depth,grip_height),
          'Navy',bevel=.020,rot=(-tilt,0,0))
    for j in range(3):
        z=.068+j*.043
        y=-.144+(z-grip_z)*sin(tilt)
        p.box('Grip_RaisedPad_%02d'%j,(0,y+.054,z),(.077,.010,.016),
              'Dark',bevel=.005,rot=(-tilt,0,0))
    p.tube('Rounded_TriggerGuard',[(0,-.103,.259),(0,-.103,.192),
                                  (0,-.069,.171),(0,-.019,.178),
                                  (0,.016,.214),(0,.018,.259)],.009,'Dark')
    p.rod('Trigger',(0,-.034,.256),(0,-.060,.220),.007,'Metal')
    for sign in (-1,1):
        p.cyl('Breech_Hinge',(sign*.071,-.113,.314),.015,.012,'Metal',axis='X',vertices=16)
    p.box('Rescue_Badge',(0,.033,.292),(.103,.014,.059),'Cream',bevel=.008)
    p.text_label('SOS_Text','SOS',(0,.044,.295),.028,'Navy')
    p.box('Front_Sight',(0,.213,.422),(.025,.030,.016),'Navy',bevel=.004)
    # Recessed dark front face and rounded orange rim read as one barrel.
    p.cyl('Muzzle_Recess',(0,.280,.362),.043,.008,'Navy',axis='Y',vertices=24)
    p.ring('Muzzle_Rim',(0,.287,.362),.050,.007,'Orange',rot=(pi/2,0,0))
    p.marker('Grip',(0,-.144,.130))
    p.marker('Muzzle',(0,.295,.362))
    p.finish()


def build():
    fuel_can()
    extinguisher()
    ration()
    water_bottle()
    flare_launcher()


if __name__ == '__main__':
    build()
