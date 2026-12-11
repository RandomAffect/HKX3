# SPDX-License-Identifier: GPL-3.0-only

"""Check the installed preview bridge against authored HKX units and axes."""

from math import isclose, sqrt
from xml.etree import ElementTree


def check_preview_projection(run, read_ragdoll_preview, physics_source, ragdoll_id):
    document = ElementTree.parse(physics_source)
    section = document.find("hksection")
    scale = 69.99125

    def record(serial):
        return section.find(f"hkobject[@name='{ragdoll_id(serial)}']")

    def param(parent, name, value=None, **attributes):
        field = ElementTree.SubElement(parent, "hkparam", name=name, **attributes)
        field.text = None if value is None else str(value)
        return field

    def add_object(parent, serial, class_name=None):
        attributes = {"class": class_name} if class_name else {}
        return ElementTree.SubElement(parent, "hkobject", name=ragdoll_id(serial), **attributes)

    # Specify a layer rule involving bit 31, plus an independent per-body exclusion word.
    param(record(49), "worldCinfo", ragdoll_id(90))
    world = add_object(section, 90, "hkpWorldCinfo")
    param(world, "collisionFilter", ragdoll_id(91))
    group = add_object(section, 91, "hkpGroupFilter")
    param(group, "prepad", "0 0", type="hkFixedArray2")
    param(group, "postpad", "0 0 0", type="hkFixedArray3")
    param(group, "pad256", "(0 0 0 0) " * 4, type="hkFixedArray4")
    masks = [1 << index for index in range(32)]
    masks[7] |= 1 << 31
    masks[31] |= 1 << 7
    param(group, "collisionLookupTable", " ".join(map(str, masks)), type="hkFixedArray32")

    body = record(6)
    body.find(".//hkparam[@name='type']").text = "MOTION_BOX_INERTIA"
    inverse = " ".join(str(1 / (moment * scale**2)) for moment in (1, 2, 3))
    body.find(".//hkparam[@name='inertiaAndMassInv']").text = f"({inverse} 0.25)"
    # The XML wire values represent packed hkHalf bits, encoding physical 0.75, 0.5 and 2.0.
    body.find(".//hkparam[@name='gravityFactor']").text = "1.8125"
    state = body.find(f".//hkobject[@name='{ragdoll_id(19)}']")
    param(state, "timeFactor", 1.75)
    param(state, "angularDamping", 2)
    material = add_object(param(body, "material"), 92)
    param(material, "responseType", "RESPONSE_REPORTING")
    collidable = body.find(f".//hkobject[@name='{ragdoll_id(25)}']")
    handle = add_object(param(collidable, "broadPhaseHandle"), 93)
    param(handle, "collisionFilterInfo", (300 << 16) | (5 << 10) | (3 << 5) | 7)

    # Use the same ordered bodies as the hinge and give the slider distinct local frames.
    joint = record(45)
    joint.set("class", "hkpPrismaticConstraintData")
    atoms = joint.find("hkparam[@name='atoms']/hkobject")
    for child in list(atoms):
        if child.get("name") != "transforms":
            atoms.remove(child)
    transforms = atoms.find("hkparam[@name='transforms']/hkobject")
    transforms.find("hkparam[@name='transformA']").text = f"(1 0 0)(0 1 0)(0 0 1)({-scale} 0 0)"
    transforms.find("hkparam[@name='transformB']").text = f"(0 1 0)(-1 0 0)(0 0 1)({scale} 0 0)"
    for index, (name, fields) in enumerate((
        ("ang", {"firstConstrainedAxis": 0, "numConstrainedAxes": 3}),
        ("lin0", {"axisIndex": 1}),
        ("lin1", {"axisIndex": 2}),
        ("linLimit", {"axisIndex": 0, "min": -scale, "max": 2 * scale}),
        ("friction", {"isEnabled": 1, "frictionAxis": 0, "maxFrictionForce": 3 * scale}),
        ("motor", {"isEnabled": "true", "motorAxis": 0, "targetPosition": 0.5 * scale, "motor": ragdoll_id(48)}),
    )):
        atom = add_object(param(atoms, name), 100 + index)
        for key, value in fields.items():
            param(atom, key, value)

    motor = record(48)
    for child in list(motor):
        motor.remove(child)
    motor.set("class", "hkpVelocityConstraintMotor")
    for key, value in (("type", "TYPE_VELOCITY"), ("minForce", -2 * scale), ("maxForce", 4 * scale),
                       ("tau", 0.25), ("velocityTarget", -scale), ("useVelocityTargetFromConstraintTargets", "false")):
        param(motor, key, value)

    source = run / "ragdoll-prismatic.xml"
    document.write(source, encoding="utf-8", xml_declaration=True)
    result = read_ragdoll_preview(source)
    assert result["collisionFilter"]["kind"] == "group" and result["collisionFilter"]["layerMasks"] == masks
    dynamic, = [value for value in result["bodies"] if value["motionType"] == "dynamic"]
    assert dynamic["filter"] == {"layer": 7, "systemGroup": 300, "subsystemId": 3, "subsystemDontCollideWith": 5}
    assert dynamic["responseType"] == "reporting" and dynamic["massKilograms"] == 4
    assert (dynamic["gravityMultiplier"], dynamic["timeFactor"], dynamic["angularDamping"]) == (0.75, 0.5, 2)
    for actual, expected in zip(dynamic["inertiaAtCenterOfMassKgM2"], [(1, 0, 0), (0, 2, 0), (0, 0, 3)], strict=True):
        assert all(isclose(a, b, abs_tol=1e-6) for a, b in zip(actual, expected, strict=True)), actual
    slider, = result["joints"]
    assert slider["kind"] == "prismatic" and slider["linearConstraintAxes"] == [1, 2]
    assert slider["angularConstraintAxes"] == [0, 1, 2]
    assert slider["linearTravelLimit"] == {"minMetres": -1, "maxMetres": 2, "axis": 0}
    assert slider["linearFriction"] == {"axis": 0, "maxForceNewtons": 3}
    assert slider["frameA"]["translationMetres"] == [-1, 0, 0] and slider["frameB"]["translationMetres"] == [1, 0, 0]
    assert slider["frameA"]["rotationXyzw"] == [0, 0, 0, 1]
    assert isclose(abs(slider["frameB"]["rotationXyzw"][2]), sqrt(0.5), abs_tol=1e-6)
    drive, = slider["motors"]
    assert drive["kind"] == "velocity" and drive["coordinate"] == "linear" and drive["enabled"]
    assert drive["targetPositionMetres"] == 0.5 and drive["velocityTarget"] == -1
    assert (drive["minEffort"], drive["maxEffort"], drive["tau"]) == (-2, 4, 0.25)
    assert not drive["useVelocityTargetFromConstraintTargets"]
    assert any("own gravity and solver settings" in warning for warning in result["warnings"])
    assert any("limits angular damping" in warning for warning in result["nativeWarnings"])
