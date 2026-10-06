"""Three readable material pickups for MAYDAY.

Blender metres, Z up, +Y front, floor-centred origin.  The open carrier
envelopes are approximately 0.60 X / 0.51 Y / 0.49 Z metres.  Item kind
strings map to the existing Unity enum; these are bundles collected into
inventory, not new detachable aircraft replacement-part types.

Only uses the shared props_common construction/export API.
"""

import math

import props_common as p


def _tray(prefix, body, badge, caption):
    """Low open tray with a readable front badge, rim and side handles."""
    p.box(prefix + "_TrayBase", (0, 0, .037), (.56, .45, .064), body, bevel=.018)
    p.box(prefix + "_InnerFloor", (0, 0, .071), (.505, .395, .012), "Dark", bevel=.006)
    p.box(prefix + "_FrontWall", (0, .222, .093), (.565, .039, .096), body, bevel=.014)
    p.box(prefix + "_RearWall", (0, -.222, .093), (.565, .039, .096), body, bevel=.014)
    for suffix, sign in (("L", -1), ("R", 1)):
        x = sign * .272
        p.box(prefix + "_SideWall_" + suffix, (x, 0, .093), (.033, .427, .096), body, bevel=.011)
        p.rod(prefix + "_HandleFront_" + suffix, (x, .095, .105), (sign * .295, .075, .121), .011, "Metal")
        p.rod(prefix + "_HandleRear_" + suffix, (x, -.095, .105), (sign * .295, -.075, .121), .011, "Metal")
        p.rod(prefix + "_HandleGrip_" + suffix, (sign * .295, -.075, .121), (sign * .295, .075, .121), .011, "Dark")
        p.marker("Grip_" + suffix, (sign * .295, 0, .121))
    p.box(prefix + "_FrontBadge", (0, .245, .101), (.28, .012, .073), badge, bevel=.011)
    p.text_label(prefix + "_FrontBadgeText", caption, (0, .253, .101), .046, "Cream")
    p.marker("Base", (0, 0, 0))


def _hex_nut(prefix, x, y, z, radius=.054):
    """Broad six-sided nut with a recessed dark bore and raised metal lip."""
    p.cyl(prefix + "_HexBody", (x, y, z), radius, .039, "Metal", vertices=6)
    p.cyl(prefix + "_RecessedBore", (x, y, z + .020), radius * .43, .0015, "Dark", vertices=12)
    p.ring(prefix + "_BoreLip", (x, y, z + .022), radius * .43, .004, "Metal")


def build_metal():
    p.start("MetalParts", "금속 부품", "Metal")
    _tray("Metal", "Teal", "Navy", "METAL")

    # A folded bracket rises above the carrier, making the pickup readable
    # from a distance without an opaque shipping-box silhouette.
    p.box("Metal_FoldedBracket_Upright", (-.043, -.080, .289), (.363, .028, .322), "Metal", bevel=.012)
    p.box("Metal_FoldedBracket_LowerLip", (-.043, -.015, .132), (.363, .153, .026), "Metal", bevel=.009)
    p.box("Metal_FoldedBracket_TopRib", (-.043, -.060, .435), (.335, .036, .031), "Cream", bevel=.009)
    for suffix, x in (("L", -.170), ("R", .086)):
        p.cyl("Metal_BracketBoltRecess_" + suffix, (x, -.064, .374), .026, .003, "Dark", axis="Y", vertices=12)
        p.cyl("Metal_BracketBoltInset_" + suffix, (x, -.061, .374), .012, .003, "Metal", axis="Y", vertices=6)
    # Broad seams and a contrasting diagonal reinforcing rod suggest a used,
    # serviceable structural component, rather than featureless silver cubes.
    p.rod("Metal_BracketDiagonalBrace", (-.179, -.047, .182), (.078, -.047, .342), .010, "Copper")
    p.box("Metal_StackedPlate_Lower", (-.060, .065, .165), (.335, .233, .032), "Metal", bevel=.009)
    p.box("Metal_StackedPlate_Upper", (-.083, .077, .202), (.285, .204, .028), "Cream", bevel=.008)
    p.box("Metal_StackBand", (-.083, .078, .220), (.041, .210, .013), "Dark", bevel=.004)
    _hex_nut("Metal_NutLarge", .184, .123, .112, .057)
    _hex_nut("Metal_NutSmall", .200, -.014, .112, .045)
    p.cyl("Metal_SpareBoltShaft", (.135, -.150, .177), .014, .151, "Metal", vertices=12)
    p.cyl("Metal_SpareBoltHexHead", (.135, -.150, .263), .032, .023, "Metal", vertices=6)
    p.box("Metal_YellowInspectionTab", (-.190, -.059, .284), (.054, .012, .057), "Yellow", bevel=.007)
    p.finish()


def build_electronics():
    p.start("ElectronicsParts", "전자 부품", "Electronics")
    _tray("Electronics", "Navy", "Teal", "ELEC")

    # The principal PCB faces +Y.  Its green slab, black ICs and gold edge
    # fingers remain readable at inventory-icon and world-pickup distances.
    p.box("Electronics_MainPCB", (-.036, -.105, .300), (.397, .023, .341), "Teal", bevel=.011)
    p.box("Electronics_PCBLowerSocket", (-.036, -.098, .151), (.413, .050, .034), "Dark", bevel=.007)
    for suffix, x, z in (("TL", -.214, .447), ("TR", .142, .447), ("BL", -.214, .153), ("BR", .142, .153)):
        p.cyl("Electronics_MountScrew_" + suffix, (x, -.090, z), .009, .007, "Metal", axis="Y", vertices=8)
    p.box("Electronics_MainIC", (-.071, -.082, .316), (.137, .032, .096), "Dark", bevel=.009)
    p.box("Electronics_ICIdentifier", (-.071, -.064, .319), (.075, .004, .025), "Navy", bevel=.003)
    for index, x in enumerate((-.122, -.096, -.070, -.044, -.018)):
        for suffix, z in (("Top", .375), ("Bottom", .257)):
            p.box("Electronics_ICPin_" + suffix + str(index), (x, -.084, z), (.012, .011, .025), "Metal", bevel=.002)
    p.box("Electronics_SecondaryIC", (.084, -.080, .211), (.064, .034, .059), "Dark", bevel=.005)
    p.box("Electronics_CopperTrace_Left", (-.178, -.091, .289), (.009, .005, .184), "Copper", bevel=.001)
    p.box("Electronics_CopperTrace_Top", (-.049, -.091, .416), (.273, .005, .009), "Copper", bevel=.001)
    p.box("Electronics_CopperTrace_Right", (.114, -.091, .347), (.009, .005, .141), "Copper", bevel=.001)
    p.box("Electronics_CopperTrace_Bottom", (-.028, -.091, .201), (.160, .005, .009), "Copper", bevel=.001)
    for index, x in enumerate((-.170, -.130, -.090, -.050, -.010, .030)):
        p.box("Electronics_GoldConnectorFinger_" + str(index), (x, -.089, .154), (.023, .008, .027), "Copper", bevel=.002)
    for index, z in enumerate((.294, .330, .366)):
        p.box("Electronics_Capacitor_" + str(index), (.066, -.075, z), (.044, .026, .017), "Cream", bevel=.004)
    p.box("Electronics_StatusLED", (.087, -.077, .415), (.022, .025, .022), "Yellow", bevel=.007)

    # A second horizontal board and clearly separate cable coil give the tray
    # thickness and an irregular silhouette when viewed from three quarters.
    p.box("Electronics_SparePCB", (-.115, .086, .113), (.230, .176, .018), "Olive", bevel=.008)
    p.box("Electronics_SparePCBChip", (-.128, .067, .135), (.097, .075, .027), "Dark", bevel=.005)
    p.box("Electronics_SparePCBTerminal", (-.132, .158, .133), (.131, .026, .026), "Copper", bevel=.004)
    coil = []
    for index in range(37):
        angle = (index / 36) * math.pi * 3.30
        coil.append((.148 + .071 * math.cos(angle), .122 + .004 * index / 36,
                     .244 + .089 * math.sin(angle)))
    p.tube("Electronics_HeavyCableCoil", coil, .011, "Dark")
    p.tube("Electronics_CableTail", [coil[-1], (.214, .138, .160), (.191, .183, .137)], .011, "Dark")
    p.box("Electronics_CablePlug", (.183, .188, .132), (.055, .046, .045), "Orange", bevel=.008)
    p.box("Electronics_PlugMetalNose", (.147, .188, .132), (.025, .030, .025), "Metal", bevel=.003)
    p.finish()


def _sealant_cartridge(prefix, x, y, height, color):
    bottom = .093
    radius = .061
    p.cyl(prefix + "_Body", (x, y, bottom + height * .5), radius, height, color, vertices=20)
    p.cyl(prefix + "_BottomCrimp", (x, y, bottom + .008), radius + .003, .018, "Metal", vertices=20)
    p.cyl(prefix + "_OrangeLabelBand", (x, y, bottom + height * .49), radius + .0018, .078, "Orange", vertices=20)
    p.sphere(prefix + "_RoundedShoulder", (x, y, bottom + height), (radius, radius, .023), color)
    p.cyl(prefix + "_NozzleCollar", (x, y, bottom + height + .022), .035, .026, "Dark", vertices=16)
    p.cyl(prefix + "_NozzleBase", (x, y, bottom + height + .047), .025, .030, "Cream", vertices=16)
    p.cyl(prefix + "_NozzleTaper", (x, y, bottom + height + .069), .016, .021, "Cream", vertices=12)
    p.cyl(prefix + "_NozzleTip", (x, y, bottom + height + .088), .009, .019, "Cream", vertices=12)
    p.cyl(prefix + "_NozzleOpening", (x, y, bottom + height + .098), .0046, .001, "Dark", vertices=8)
    p.box(prefix + "_LabelPanel", (x, y + .062, bottom + height * .49), (.076, .007, .044), "Navy", bevel=.006)
    p.text_label(prefix + "_LabelType", "S", (x, y + .067, bottom + height * .49), .037, "Cream")


def build_sealant():
    p.start("Sealant", "밀봉재", "Sealant")
    _tray("Sealant", "Olive", "Orange", "SEAL")
    _sealant_cartridge("Sealant_TallCartridge", -.170, -.052, .275, "Cream")
    _sealant_cartridge("Sealant_ShortCartridge", -.011, -.077, .226, "Paper")

    # Wide low tub contrasts with the tall nozzle cartridges.  A blue lid and
    # small putty blade make this material unmistakably a repair consumable.
    p.cyl("Sealant_CompoundTub", (.159, .074, .167), .091, .171, "Cream", vertices=20)
    p.cyl("Sealant_CompoundTubBand", (.159, .074, .162), .093, .075, "Orange", vertices=20)
    p.cyl("Sealant_CompoundTubLidRim", (.159, .074, .259), .097, .025, "Dark", vertices=20)
    p.cyl("Sealant_CompoundTubLid", (.159, .074, .276), .094, .018, "Blue", vertices=20)
    p.ring("Sealant_LidEmbossedRing", (.159, .074, .287), .059, .005, "Cream")
    p.box("Sealant_TubFrontLabel", (.159, .169, .165), (.101, .008, .050), "Navy", bevel=.007)
    p.text_label("Sealant_TubType", "S", (.159, .175, .165), .043, "Cream")
    p.box("Sealant_PuttyBlade", (.166, -.133, .202), (.090, .017, .125), "Metal", bevel=.006)
    p.box("Sealant_PuttyKnifeNeck", (.166, -.133, .283), (.031, .020, .053), "Metal", bevel=.005)
    p.box("Sealant_PuttyKnifeHandle", (.166, -.133, .336), (.056, .038, .088), "Navy", bevel=.012)
    p.cyl("Sealant_KnifeHandleRivet", (.166, -.111, .351), .009, .004, "Metal", axis="Y", vertices=10)
    p.finish()


def build():
    build_metal()
    build_electronics()
    build_sealant()


if __name__ == "__main__":
    build()
