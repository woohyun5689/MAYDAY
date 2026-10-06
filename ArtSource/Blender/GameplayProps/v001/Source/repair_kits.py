"""Five inventory-preview repair kits, in metres, Blender Z-up / +Y front.

The cases share a carrying-handle/latch vocabulary, but each has a different
visible repair module. They do not add world pickups or new item kinds.
Built through props_common so collection, material and export rules stay shared.
"""

from math import cos, sin, pi

import props_common as p


def _case(body_mat):
    # Overall body .48 x .31 m; module/handle keeps complete height about .34 m.
    p.box("Case_Shell", (0, 0, .107), (.466, .286, .186), body_mat, bevel=.028)
    p.box("Lid_Seal", (0, 0, .198), (.470, .291, .013), "Dark", bevel=.017)
    p.box("Orange_Lid", (0, 0, .219), (.480, .304, .036), "Orange", bevel=.019)
    p.box("Lower_Rim", (0, 0, .028), (.474, .294, .031), "Dark", bevel=.016)

    for side in (-1, 1):
        for end in (-1, 1):
            tag = ("L" if side > 0 else "R") + ("Front" if end > 0 else "Back")
            p.box("Corner_" + tag, (side*.209, end*.120, .081),
                  (.040, .040, .122), "Dark", bevel=.013)
            p.box("Foot_" + tag, (side*.170, end*.090, .012),
                  (.064, .047, .024), "Dark", bevel=.010)

        # Broad readable front catches, with actual clearance at the lid seam.
        tag = "L" if side > 0 else "R"
        p.box("Latch_Base_" + tag, (side*.179, .148, .188),
              (.035, .012, .060), "Dark", bevel=.006)
        p.box("Latch_Clip_" + tag, (side*.179, .156, .194),
              (.023, .009, .040), "Metal", bevel=.004)
        p.cyl("Latch_Hinge_" + tag, (side*.179, .163, .210),
              .005, .031, "Metal", axis="X", vertices=12)
        p.box("Back_Hinge_" + tag, (side*.166, -.147, .202),
              (.051, .014, .034), "Metal", bevel=.006)

    # Rear-biased raised handle leaves the upper-front display module visible.
    for side in (-1, 1):
        tag = "L" if side > 0 else "R"
        p.box("Handle_Mount_" + tag, (side*.115, -.098, .244),
              (.050, .043, .018), "Metal", bevel=.007)
        p.cyl("Handle_Pivot_" + tag, (side*.115, -.098, .257),
              .015, .023, "Dark", axis="Y", vertices=12)
    handle = [(-.115, -.098, .256), (-.112, -.098, .300),
              (-.087, -.098, .325), (.087, -.098, .325),
              (.112, -.098, .300), (.115, -.098, .256)]
    p.tube("Handle_Frame", handle, .010, "Dark")
    p.box("Handle_Grip", (0, -.098, .325), (.154, .029, .027),
          body_mat, bevel=.012)

    p.box("Front_Badge", (0, .147, .121), (.278, .011, .094),
          "Navy", bevel=.012)
    p.box("Badge_Divider", (.023, .155, .121), (.0028, .003, .059),
          "Metal", bevel=.001)
    for side in (-1, 1):
        p.cyl("Badge_Rivet_" + str(side), (side*.124, .155, .087),
              .0035, .004, "Metal", axis="Y", vertices=10)

    # No pickup or consumption logic is implied by these modelling anchors.
    p.marker("PreviewCenter", (0, 0, .170))
    p.marker("HandleAnchor", (0, -.098, .325))
    p.marker("ModuleAnchor", (0, .025, .239))


def _label(code):
    # props_common text faces +Y, with local +X toward image-right (-world X).
    p.text_label("System_Label", code, (-.063, .1555, .121), .026, "Cream")


def _icon_engine():
    x, y, z = .077, .157, .125
    p.box("Icon_Engine_Block", (x, y, z), (.041, .005, .028), "Cream", bevel=.004)
    p.box("Icon_Engine_Head", (x+.004, y, z+.020), (.029, .005, .008), "Cream", bevel=.002)
    p.box("Icon_Engine_Intake", (x+.004, y, z+.026), (.009, .005, .010), "Cream", bevel=.002)
    p.box("Icon_Engine_Exhaust", (x-.027, y, z+.007), (.019, .005, .010), "Cream", bevel=.002)
    for s in (-1, 1):
        p.box("Icon_Engine_Mount_" + str(s), (x+s*.014, y, z-.019),
              (.014, .005, .007), "Cream", bevel=.002)


def _icon_fuel():
    x, y, z = .077, .159, .124
    outline = [(x, y, z+.033), (x+.018, y, z+.007),
               (x+.022, y, z-.008), (x+.015, y, z-.023),
               (x, y, z-.030), (x-.015, y, z-.023),
               (x-.022, y, z-.008), (x-.018, y, z+.007),
               (x, y, z+.033)]
    p.tube("Icon_Fuel_Drop", outline, .0031, "Cream")
    p.cyl("Icon_Fuel_Drop_Center", (x, y, z-.011), .009, .003,
          "Cream", axis="Y", vertices=12)


def _icon_electrical():
    x, y, z = .077, .159, .124
    bolt = [(x-.011, y, z+.031), (x+.010, y, z+.002),
            (x-.010, y, z+.002), (x+.011, y, z-.031)]
    icon = p.tube("Icon_Electric_Bolt", bolt, .0045, "Cream")
    # Lightning needs sharp changes of direction; automatic Bezier handles read as S.
    for point in icon.data.splines[0].bezier_points:
        point.handle_left_type = "VECTOR"
        point.handle_right_type = "VECTOR"


def _icon_navigation():
    x, y, z = .077, .158, .124
    p.ring("Icon_Compass_Rim", (x, y, z), .027, .0027, "Cream", rot=(pi/2, 0, 0))
    for n in range(4):
        angle = n*pi/2
        a = (x+.030*cos(angle), y, z+.030*sin(angle))
        b = (x+.035*cos(angle), y, z+.035*sin(angle))
        p.rod("Icon_Compass_Tick_" + str(n), a, b, .0019, "Cream")
    p.rod("Icon_Compass_North", (x, y+.002, z), (x-.013, y+.002, z+.020), .004, "Cream")
    p.rod("Icon_Compass_South", (x, y+.002, z), (x+.013, y+.002, z-.020), .0035, "Red")
    p.cyl("Icon_Compass_Pin", (x, y+.006, z), .004, .003, "Metal", axis="Y", vertices=10)


def _icon_hull():
    x, y, z = .077, .159, .125
    outline = [(x-.025, y, z+.027), (x+.025, y, z+.027),
               (x+.022, y, z-.004), (x+.015, y, z-.018),
               (x, y, z-.031), (x-.015, y, z-.018),
               (x-.022, y, z-.004), (x-.025, y, z+.027)]
    p.tube("Icon_Hull_Shield", outline, .0032, "Cream")
    p.rod("Icon_Hull_Brace_H", (x-.015, y, z+.006), (x+.015, y, z+.006), .0025, "Cream")
    p.rod("Icon_Hull_Brace_V", (x, y, z+.017), (x, y, z-.016), .0025, "Cream")


def _engine_module():
    p.box("Engine_Module_Tray", (0, .028, .241), (.224, .135, .012), "Dark", bevel=.008)
    p.box("Engine_Cartridge", (0, .026, .267), (.147, .084, .044), "Navy", bevel=.012)
    # Cooling fins are a physical silhouette, not a painted symbol.
    for index in range(5):
        p.box("Engine_Cooling_Fin_" + str(index), ((index-2)*.025, .026, .270),
              (.010, .102, .055), "Metal", bevel=.003)
    p.cyl("Engine_Connector_Housing", (-.095, .026, .265), .023, .034,
          "Copper", axis="X", vertices=12)
    p.cyl("Engine_Connector_End", (-.115, .026, .265), .015, .010,
          "Dark", axis="X", vertices=12)
    p.box("Engine_Orange_Cap", (.091, .026, .266), (.028, .079, .044), "Orange", bevel=.008)
    p.cyl("Engine_Front_Port", (0, .085, .269), .016, .018, "Dark", axis="Y", vertices=12)
    p.cyl("Engine_Front_Port_Rim", (0, .097, .269), .019, .007, "Metal", axis="Y", vertices=12)


def _fuel_module():
    # This is a leak-repair kit: sealant cartridges, not a second fuel container.
    p.box("Sealant_Module_Tray", (0, .023, .241), (.223, .153, .011), "Olive", bevel=.009)
    for index, x in enumerate((-.068, 0, .068)):
        p.cyl("Sealant_Cartridge_" + str(index), (x, .010, .266), .022, .095,
              "Cream", axis="Y", vertices=16)
        p.cyl("Sealant_Base_" + str(index), (x, -.042, .266), .023, .010,
              "Metal", axis="Y", vertices=12)
        p.cyl("Sealant_Nozzle_Collar_" + str(index), (x, .063, .266), .021, .013,
              "Orange", axis="Y", vertices=12)
        p.cyl("Sealant_Nozzle_" + str(index), (x, .082, .266), .008, .025,
              "Dark", axis="Y", vertices=10)
        p.cyl("Sealant_Label_Band_" + str(index), (x, .012, .266), .0227, .030,
              "Teal", axis="Y", vertices=16)
    p.box("Sealant_Tray_Front", (0, .112, .247), (.215, .015, .025), "Dark", bevel=.005)


def _electrical_module():
    p.box("Electrical_Module_Tray", (0, .029, .241), (.221, .131, .012), "Dark", bevel=.009)
    p.box("Electrical_Test_Block", (0, .030, .264), (.174, .105, .041), "Navy", bevel=.009)
    p.box("Electrical_Circuit_Top", (0, .030, .287), (.154, .090, .010), "Teal", bevel=.005)
    for index, x in enumerate((-.055, 0, .055)):
        p.cyl("Electrical_Terminal_Boot_" + str(index), (x, .049, .299),
              .014, .014, "Dark", vertices=12)
        p.cyl("Electrical_Copper_Terminal_" + str(index), (x, .049, .309),
              .010, .008, "Copper", vertices=12)
    p.tube("Electrical_Test_Lead_Red", [(-.055, .049, .314), (-.075, .027, .318),
           (-.078, -.006, .306), (-.032, -.018, .300)], .0042, "Red")
    p.tube("Electrical_Test_Lead_Blue", [(.055, .049, .314), (.075, .027, .318),
           (.078, -.006, .306), (.032, -.018, .300)], .0042, "Blue")
    # Two large fuse windows read from the normal front/three-quarter preview.
    for side in (-1, 1):
        p.box("Electrical_Fuse_Window_" + str(side), (side*.042, .084, .265),
              (.047, .009, .021), "Cream", bevel=.004)
        p.box("Electrical_Fuse_Link_" + str(side), (side*.042, .090, .265),
              (.030, .004, .007), "Copper", bevel=.001)


def _navigation_module():
    p.box("Navigation_Module_Tray", (0, .027, .242), (.212, .160, .012), "Dark", bevel=.010)
    p.cyl("Compass_Housing", (0, .027, .264), .072, .042, "Navy", vertices=24)
    p.cyl("Compass_Face", (0, .027, .287), .061, .007, "Cream", vertices=24)
    p.ring("Compass_Metal_Bezel", (0, .027, .290), .065, .006, "Metal")
    for index in range(8):
        angle = index*pi/4
        p.box("Compass_Dial_Tick_" + str(index),
              (.050*cos(angle), .027+.050*sin(angle), .294),
              (.013 if index % 2 == 0 else .008, .003, .003), "Navy",
              bevel=.001, rot=(0, 0, angle))
    p.rod("Compass_Needle_North", (0, .027, .297), (.015, .065, .297), .0045, "Red")
    p.rod("Compass_Needle_South", (0, .027, .297), (-.015, -.011, .297), .0045, "Blue")
    p.rod("Compass_Arrow_A", (.015, .065, .297), (.002, .055, .297), .003, "Red")
    p.rod("Compass_Arrow_B", (.015, .065, .297), (.017, .049, .297), .003, "Red")
    p.cyl("Compass_Axle", (0, .027, .302), .008, .008, "Metal", vertices=12)
    p.box("Navigation_Calibration_Block", (-.095, .027, .258), (.025, .070, .029), "Teal", bevel=.006)
    p.cyl("Navigation_Calibration_Knob", (-.115, .027, .259), .014, .015, "Metal", axis="X", vertices=12)


def _hull_module():
    p.box("Hull_Module_Tray", (0, .028, .241), (.241, .153, .011), "Dark", bevel=.009)
    # Offset stiff repair plates and a rolled patch differentiate this silhouette.
    for index, angle in enumerate((-.10, .075)):
        z = .253 + index*.010
        p.box("Hull_Repair_Plate_" + str(index), (0, .027, z),
              (.213, .118, .008), "Metal", bevel=.004, rot=(0, 0, angle))
        for sx in (-1, 1):
            for sy in (-1, 1):
                x0, y0 = sx*.092, sy*.046
                x, y = x0*cos(angle)-y0*sin(angle), .027+x0*sin(angle)+y0*cos(angle)
                p.cyl("Hull_Plate_Rivet_%d_%d_%d" % (index, sx, sy),
                      (x, y, z+.005), .004, .003, "Dark", vertices=10)
    p.cyl("Hull_Flexible_Patch_Roll", (0, .027, .292), .023, .119, "Olive", axis="X", vertices=16)
    for side in (-1, 1):
        p.cyl("Hull_Roll_End_" + str(side), (side*.061, .027, .292),
              .019, .005, "Paper", axis="X", vertices=12)
        p.cyl("Hull_Roll_Core_" + str(side), (side*.065, .027, .292),
              .007, .005, "Dark", axis="X", vertices=10)
    for side in (-1, 1):
        x = side*.041
        p.tube("Hull_Roll_Strap_" + str(side), [(x, -.004, .267),
               (x, .004, .313), (x, .050, .313), (x, .058, .267)], .004, "Wood")


def build():
    kits = [
        ("EngineKit", "엔진 수리 키트", "ENG", 0, "Wood", _icon_engine, _engine_module),
        ("FuelKit", "연료 수리 키트", "FUEL", 1, "Olive", _icon_fuel, _fuel_module),
        ("ElectricalKit", "전기 수리 키트", "ELEC", 2, "Wood", _icon_electrical, _electrical_module),
        ("NavigationKit", "항법 수리 키트", "NAV", 3, "Olive", _icon_navigation, _navigation_module),
        ("HullKit", "동체 수리 키트", "HULL", 4, "Wood", _icon_hull, _hull_module),
    ]
    for name, title, code, system, body_mat, icon, module in kits:
        p.start(name, title, "", purpose="inventory_kit", system=system)
        _case(body_mat)
        _label(code)
        icon()
        module()
        p.finish()


if __name__ == "__main__":
    build()
