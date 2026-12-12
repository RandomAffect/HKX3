# SPDX-License-Identifier: GPL-3.0-only

"""Check the installed preview bridge against authored HKX units and axes."""

from math import isclose, sqrt
from xml.etree import ElementTree


def check_slider_projection(run, read_ragdoll_simulation, physics_source, ragdoll_id):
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
    result = read_ragdoll_simulation(source)
    assert result["collisionFilter"]["kind"] == "group" and result["collisionFilter"]["layerMasks"] == masks
    dynamic, = [value for value in result["bodies"] if value["liveMotion"]["motionType"] == "dynamic"]
    assert dynamic["filter"] == {"layer": 7, "systemGroup": 300, "subsystemId": 3, "subsystemDontCollideWith": 5}
    motion = dynamic["liveMotion"]
    assert dynamic["material"]["responseType"] == "reporting" and motion["massKilograms"] == 4
    assert (motion["gravityMultiplier"], motion["timeFactor"], motion["angularDamping"]) == (0.75, 0.5, 2)
    for actual, expected in zip(motion["inertiaAtCenterOfMassKgM2"], [(1, 0, 0), (0, 2, 0), (0, 0, 3)], strict=True):
        assert all(isclose(a, b, abs_tol=1e-6) for a, b in zip(actual, expected, strict=True)), actual
    slider, = result["joints"]
    assert slider["kind"] == "prismatic" and slider["linearConstraintAxes"] == [1, 2]
    assert (slider["angularFirstAxis"], slider["angularAxisCount"]) == (0, 3)
    travel = slider["linearTravelLimit"]
    assert (travel["minMetres"], travel["maxMetres"], travel["axis"]) == (-1, 2, 0)
    assert slider["linearFriction"] == {"enabledCode": 1, "axis": 0, "maxForceNewtons": 3}
    assert slider["frameA"]["translationMetres"] == [-1, 0, 0] and slider["frameB"]["translationMetres"] == [1, 0, 0]
    assert slider["frameA"]["rotationXyzw"] == [0, 0, 0, 1]
    assert isclose(abs(slider["frameB"]["rotationXyzw"][2]), sqrt(0.5), abs_tol=1e-6)
    slot, = slider["motorSlots"]
    drive = slot["metricParameters"]
    assert drive["kind"] == "velocity" and slot["coordinate"] == "linear" and slot["enabled"]
    assert slot["targetPositionMetres"] == 0.5 and drive["velocityTarget"] == -1
    assert (drive["minEffort"], drive["maxEffort"], drive["tau"]) == (-2, 4, 0.25)
    assert not drive["useVelocityTargetFromConstraintTargets"]


def check_jolt_body_projection(run, read_ragdoll_simulation, physics_source, ragdoll_id):
    """! Check saved motion and shape occurrences independently of joint eligibility."""
    scale = 69.99125
    binary = read_ragdoll_simulation(run / "ragdoll.hkx")
    xml = read_ragdoll_simulation(run / "ragdoll.xml")
    assert binary["persistedSnapshotSha256"] != xml["persistedSnapshotSha256"]
    assert binary["bodies"] == xml["bodies"]
    assert binary["collisionFilter"] == xml["collisionFilter"]
    original, = binary["bodies"]
    assert original["objectId"] == ragdoll_id(6) and original["motionObjectId"] == ragdoll_id(18)
    assert original["savedMotionObjectId"] is None and original["savedMotion"] is None
    assert original["shapeObjectId"] == ragdoll_id(26)
    frame = original["referenceFrame"]
    assert all(isclose(a, b, abs_tol=1e-6) for a, b in zip(frame["translationMetres"], (70 / scale, 140 / scale, 0), strict=True))
    assert all(isclose(a, b, abs_tol=1e-6) for a, b in zip(frame["rotationXyzw"], (0, 0, sqrt(0.5), sqrt(0.5)), strict=True))

    document = ElementTree.parse(physics_source)
    section = document.find("hksection")

    def record(serial):
        return section.find(f"hkobject[@name='{ragdoll_id(serial)}']")

    def param(parent, name, value=None, **attributes):
        field = parent.find(f"hkparam[@name='{name}']")
        if field is None:
            field = ElementTree.SubElement(parent, "hkparam", name=name, **attributes)
        if value is not None:
            field.text = str(value)
        return field

    def add_object(parent, serial, class_name=None):
        attributes = {"class": class_name} if class_name else {}
        return ElementTree.SubElement(parent, "hkobject", name=ragdoll_id(serial), **attributes)

    def write(name):
        path = run / name
        document.write(path, encoding="utf-8", xml_declaration=True)
        return path

    for body_id, material_id in ((6, 110), (40, 111)):
        material = add_object(param(record(body_id), "material"), material_id)
        param(material, "responseType", "RESPONSE_SIMPLE_CONTACT")
        param(material, "friction", 0.4)
        param(material, "restitution", 0.2)
        motion = record(body_id).find("hkparam[@name='motion']/hkobject")
        param(motion, "gravityFactor", "1.875")
        param(motion.find("hkparam[@name='motionState']/hkobject"), "timeFactor", "1.875")

    body = record(6)
    live = body.find("hkparam[@name='motion']/hkobject")
    param(live, "type", "MOTION_KEYFRAMED")
    param(live, "inertiaAndMassInv", "(0 0 0 0)")
    param(live, "savedMotion", ragdoll_id(112))
    param(live, "savedQualityTypeIndex", 4)
    saved = add_object(section, 112, "hkpMaxSizeMotion")
    param(saved, "type", "MOTION_BOX_INERTIA")
    param(saved, "deactivationNumInactiveFrames", "0 0", type="hkFixedArray2")
    param(saved, "deactivationRefPosition", "(0 0 0 0)(0 0 0 0)", type="hkFixedArray2")
    param(saved, "deactivationRefOrientation", "0 0", type="hkFixedArray2")
    inverse = " ".join(str(1 / (moment * scale**2)) for moment in (2, 3, 4))
    param(saved, "inertiaAndMassInv", f"({inverse} 0.2)")
    param(saved, "gravityFactor", "1.875")
    param(saved, "linearVelocity", f"({scale} {-2 * scale} {0.5 * scale} 0)")
    param(saved, "angularVelocity", "(0 0 1.5707963267948966 0)")
    state = add_object(param(saved, "motionState"), 113)
    param(state, "timeFactor", "1.875")
    param(state, "objectRadius", 0.35 * scale)
    param(state, "maxLinearVelocity", 70)
    param(state, "maxAngularVelocity", 31)
    swept = add_object(param(state, "sweptTransform"), 114)
    param(swept, "centerOfMassLocal", f"(0 {0.25 * scale} 0 0)")

    saved_fixture = write("jolt-saved-motion.xml")
    snapshot = read_ragdoll_simulation(saved_fixture)
    assert snapshot["schemaVersion"] == 1
    assert snapshot["collisionFilter"]["kind"] == "default"
    keyframed, fixed = snapshot["bodies"]
    assert keyframed["objectId"] == ragdoll_id(6) and fixed["objectId"] == ragdoll_id(40)
    assert keyframed["material"]["responseType"] == "simpleContact"
    assert fixed["liveMotion"]["motionType"] == "fixed" and fixed["savedMotion"] is None
    assert keyframed["liveMotion"]["motionType"] == "keyframed" and keyframed["liveMotion"]["massKilograms"] is None
    assert keyframed["liveMotion"]["centerOfMassMetres"] != keyframed["savedMotion"]["centerOfMassMetres"]
    assert keyframed["savedMotionObjectId"] == ragdoll_id(112)
    assert keyframed["referenceFrame"] == frame
    motion = keyframed["savedMotion"]
    assert motion["motionType"] == "dynamic" and motion["nativeMotionType"] == 3 and motion["nativeQualityIndex"] == 4
    assert (motion["gravityMultiplier"], motion["timeFactor"], motion["packedMaxLinearVelocity"], motion["packedMaxAngularVelocity"]) == (1, 1, 70, 31)
    assert isclose(motion["massKilograms"], 5, abs_tol=1e-6) and isclose(motion["objectRadiusMetres"], 0.35, abs_tol=1e-6)
    assert motion["centerOfMassMetres"] == [0, 0.25, 0] and motion["linearVelocityMetresPerSecond"] == [1, -2, 0.5]
    assert isclose(motion["angularVelocityDegreesPerSecond"][2], 90, abs_tol=1e-5)
    for actual, expected in zip(motion["inertiaAtCenterOfMassKgM2"], ((2, 0, 0), (0, 3, 0), (0, 0, 4)), strict=True):
        assert all(isclose(a, b, abs_tol=1e-6) for a, b in zip(actual, expected, strict=True)), actual

    # Use a later-stage joint type and preserve independent child filters even on disabled and null slots.
    joint = record(45)
    joint.set("class", "hkpPointToPlaneConstraintData")
    atoms = joint.find("hkparam[@name='atoms']/hkobject")
    for child in list(atoms):
        if child.get("name") != "transforms":
            atoms.remove(child)
    param(add_object(param(atoms, "lin"), 115), "axisIndex", 2)
    collidable = body.find("hkparam[@name='collidable']/hkobject")
    filter_word = (300 << 16) | (5 << 10) | (3 << 5) | 7
    param(add_object(param(collidable, "broadPhaseHandle"), 116), "collisionFilterInfo", filter_word)
    param(collidable, "shape", ragdoll_id(140))
    compound = add_object(section, 140, "hkpListShape")
    slots = param(compound, "childInfo", numelements="6")
    for index, (child, filter_info) in enumerate(((142, 37), (143, 2**32 - 1), (None, 19), (None, 20), (145, 0), (146, 43))):
        slot = add_object(slots, 150 + index)
        param(slot, "shape", ragdoll_id(child) if child else "null")
        param(slot, "collisionFilterInfo", filter_info)
    param(compound, "numDisabledChildren", 2)
    param(compound, "enabledChildren", "27 0 0 0 0 0 0 0", type="hkFixedArray8")
    capsule = add_object(section, 142, "hkpCapsuleShape")
    param(capsule, "radius", 0.2 * scale)
    param(capsule, "vertexA", "(0 0 0 0)")
    param(capsule, "vertexB", f"({scale} 0 0 0)")
    wrapper = add_object(section, 143, "hkpConvexTransformShape")
    param(wrapper, "transform", f"(0 1 0)(-1 0 0)(0 0 1)({2 * scale} {0.5 * scale} 0)")
    param(add_object(param(wrapper, "childShape"), 144), "childShape", ragdoll_id(142))
    plane = add_object(section, 145, "hkpPlaneShape")
    param(plane, "plane", "(0 0 1 0)")
    param(plane, "aabbHalfExtents", "(1 1 1 0)")
    disabled_list = add_object(section, 146, "hkpListShape")
    child = add_object(param(disabled_list, "childInfo", numelements="1"), 147)
    param(child, "shape", ragdoll_id(142))
    param(disabled_list, "enabledChildren", "1 0 0 0 0 0 0 0", type="hkFixedArray8")
    param(record(49), "worldCinfo", ragdoll_id(160))
    world = add_object(section, 160, "hkpWorldCinfo")
    param(world, "collisionFilter", ragdoll_id(161))
    explicit_filter = add_object(section, 161, "hkpNullCollisionFilter")
    param(explicit_filter, "prepad", "0 0", type="hkFixedArray2")
    param(explicit_filter, "postpad", "0 0 0", type="hkFixedArray3")

    snapshot = read_ragdoll_simulation(write("jolt-shape-occurrences.xml"))
    joint, = snapshot["joints"]
    assert joint["typeName"] == "hkpPointToPlaneConstraintData" and joint["issue"]
    assert snapshot["collisionFilter"]["kind"] == "null"
    compound, _ = snapshot["bodies"]
    assert compound["nativeCollisionFilterInfo"] == filter_word
    assert compound["filter"] == {"layer": 7, "systemGroup": 300, "subsystemId": 3, "subsystemDontCollideWith": 5}
    nodes = compound["shapeOccurrences"]
    assert [node["occurrencePath"] for node in nodes] == ["$", "$[0]", "$[1]", "$[1].child", "$[2]", "$[3]", "$[4]", "$[5]", "$[5][0]"]
    assert [node["kind"] for node in nodes] == ["list", "leaf", "transform", "leaf", "absent", "absent", "unsupported", "list", "leaf"]
    assert [node["enabled"] for node in nodes] == [True, True, True, True, False, True, True, False, False]
    assert [node["slotEnabled"] for node in nodes] == [None, True, True, None, False, True, True, False, True]
    assert [node["collisionFilterInfo"] for node in nodes] == [None, 37, 2**32 - 1, None, 19, 20, 0, 43, 0]
    assert nodes[1]["shapeObjectId"] == nodes[3]["shapeObjectId"] == nodes[8]["shapeObjectId"] == ragdoll_id(142)
    assert nodes[4]["shapeObjectId"] is None and nodes[5]["shapeObjectId"] is None and nodes[5]["issue"]
    assert nodes[6]["nativeType"] == "hkpPlaneShape" and nodes[6]["issue"]
    assert nodes[3]["frame"]["translationMetres"] == [2, 0.5, 0]
    assert isclose(nodes[3]["frame"]["rotationXyzw"][2], sqrt(0.5), abs_tol=1e-6)
    assert isclose(nodes[3]["shape"]["radiusMetres"], 0.2, abs_tol=1e-6) and nodes[3]["shape"]["pointBMetres"] == [1, 0, 0]

    explicit_filter.set("class", "hkpConstrainedSystemFilter")
    snapshot = read_ragdoll_simulation(write("jolt-unsupported-filter.xml"))
    assert snapshot["collisionFilter"]["kind"] == "unsupported"
    assert snapshot["collisionFilter"]["nativeType"] == "hkpConstrainedSystemFilter"
    return saved_fixture
