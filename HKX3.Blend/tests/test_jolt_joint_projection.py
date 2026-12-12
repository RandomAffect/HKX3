# SPDX-License-Identifier: GPL-3.0-only

"""! Verify authored joint projection through the installed managed bridge."""

from itertools import count
from math import isclose, pi, sqrt
from xml.etree import ElementTree


_SCALE = 69.99125
_IDENTITY = "(1 0 0)(0 1 0)(0 0 1)"
_QUARTER_TURN = "(0 1 0)(-1 0 0)(0 0 1)"


def _fixture(physics_source, path, object_id):
    document = ElementTree.parse(physics_source)
    section = document.find("hksection")
    serial = count(400)

    def param(owner, name, value=None, **attributes):
        field = ElementTree.SubElement(owner, "hkparam", name=name, **attributes)
        field.text = None if value is None else str(value)
        return field

    def atom(owner, name, **fields):
        inline = ElementTree.SubElement(param(owner, name), "hkobject", name=object_id(next(serial)))
        for key, value in fields.items():
            param(inline, key, value)
        return inline

    def instance(index, definition_type, *, reverse=False):
        definition_id = object_id(300 + index)
        joint = ElementTree.SubElement(section, "hkobject", name=object_id(200 + index), **{"class": "hkpConstraintInstance"})
        param(joint, "name", f"Projection joint {index}")
        param(joint, "data", definition_id)
        param(joint, "priority", 3)
        param(joint, "wantRuntime", "true")
        endpoints = (40, 6) if reverse else (6, 40)
        param(joint, "entities", " ".join(object_id(value) for value in endpoints), type="hkFixedArray2")
        definition = ElementTree.SubElement(section, "hkobject", name=definition_id, **{"class": definition_type})
        return joint, atom(definition, "atoms")

    def transforms(atoms):
        atom(atoms, "transforms", transformA=f"{_IDENTITY}(0 {_SCALE} 0)",
             transformB=f"{_QUARTER_TURN}({_SCALE} 0 0)")

    def angular(atoms, *, invalid=False):
        atom(atoms, "twistLimit", isEnabled=1, twistAxis=0, refAxis=2, minAngle=17 * pi / 18, maxAngle=19 * pi / 18,
             angularLimitsTauFactor=0.625)
        atom(atoms, "coneLimit", isEnabled=2, twistAxisInA=0, refAxisInB=2,
             angleMeasurementMode=3 if invalid else "ZERO_WHEN_VECTORS_ALIGNED", memOffsetToAngleOffset=6,
             minAngle=-100, maxAngle=pi / 9, angularLimitsTauFactor=0.75)
        atom(atoms, "planesLimit", isEnabled=0, twistAxisInA=1, refAxisInB=2,
             angleMeasurementMode="ZERO_WHEN_VECTORS_PERPENDICULAR", memOffsetToAngleOffset=7,
             minAngle=-pi / 7, maxAngle=pi / 12, angularLimitsTauFactor=0.5)

    _, point = instance(1, "hkpBallAndSocketConstraintData", reverse=True)
    atom(point, "pivots", translationA=f"({_SCALE} 0 0 0)", translationB=f"(0 0 {-2 * _SCALE} 0)")
    atom(point, "ballSocket", solvingMethod=1, bodiesToNotify=3, velocityStabilizationFactor=23,
         maxImpulse=12.5, inertiaStabilizationFactor=0.75)
    setup = atom(point, "setupStabilization", enabled="true", maxAngle=0.375)
    param(setup, "padding", "0 0 0 0 0 0 0 0", type="hkFixedArray8")

    _, hinge = instance(2, "hkpHingeConstraintData")
    transforms(hinge)
    atom(hinge, "2dAng", freeRotationAxis=2)
    _, hinge_limits = instance(3, "hkpHingeLimitsData", reverse=True)
    atom(hinge_limits, "rotations", rotationA=_QUARTER_TURN, rotationB=_IDENTITY)
    atom(hinge_limits, "2dAng", freeRotationAxis=1)
    atom(hinge_limits, "angLimit", isEnabled=1, limitAxis=2, minAngle=-0.25, maxAngle=0.75, angularLimitsTauFactor=0.5)

    _, ragdoll = instance(4, "hkpRagdollConstraintData")
    transforms(ragdoll)
    angular(ragdoll)
    group = atom(ragdoll, "ragdollMotors", isEnabled="false", target_bRca=_QUARTER_TURN)
    param(group, "motors", f"{object_id(48)} null {object_id(48)}", type="hkFixedArray3")
    atom(ragdoll, "angFriction", isEnabled=1, firstFrictionAxis=1, numFrictionAxes=2, maxFrictionTorque=0.5 * _SCALE**2)
    _, ragdoll_limits = instance(5, "hkpRagdollLimitsData")
    atom(ragdoll_limits, "rotations", rotationA=_IDENTITY, rotationB=_QUARTER_TURN)
    angular(ragdoll_limits)

    _, slider = instance(6, "hkpPrismaticConstraintData")
    transforms(slider)
    atom(slider, "lin0", axisIndex=2)
    atom(slider, "lin1", axisIndex=0)
    atom(slider, "linLimit", axisIndex=1, min=0.25 * _SCALE, max=1.5 * _SCALE)
    atom(slider, "ang", firstConstrainedAxis=1, numConstrainedAxes=2)
    atom(slider, "friction", isEnabled=1, frictionAxis=1, maxFrictionForce=3 * _SCALE)
    atom(slider, "motor", isEnabled="false", motorAxis=1, targetPosition=0.5 * _SCALE)

    _, unsupported = instance(7, "hkpPointToPlaneConstraintData")
    transforms(unsupported)
    atom(unsupported, "lin", axisIndex=1)
    _, invalid = instance(8, "hkpRagdollLimitsData")
    atom(invalid, "rotations", rotationA=_IDENTITY, rotationB=_IDENTITY)
    angular(invalid, invalid=True)

    modified, modified_hinge = instance(9, "hkpHingeConstraintData")
    transforms(modified_hinge)
    atom(modified_hinge, "2dAng", freeRotationAxis=0)
    modifier = ElementTree.SubElement(section, "hkobject", name=object_id(349), **{"class": "hkpMassChangerModifierConstraintAtom"})
    param(modified, "constraintModifiers", object_id(349))
    param(modifier, "pad", "0 0", type="hkFixedArray2")
    param(modifier, "factorA", "(1 2 3 4)")
    param(modifier, "factorB", "(2 3 4 5)")

    ragdoll_instance = section.find(f"hkobject[@name='{object_id(3)}']")
    constraints = ragdoll_instance.find("hkparam[@name='constraints']")
    constraints.set("numelements", "10")
    constraints.text = " ".join(object_id(index) for index in (44, *range(201, 210)))
    document.write(path, encoding="utf-8", xml_declaration=True)


def _linked_request(path, snapshot):
    armature, ragdoll = snapshot["armature"], snapshot["ragdoll"]
    physics = ragdoll["physics"]
    return {
        "sourcePath": str(path.resolve()), "rootObjectId": snapshot["rootObjectId"],
        "persistedSnapshotSha256": snapshot["persistedSnapshotSha256"],
        "rigObjectIds": [armature["objectId"], *(bone["objectId"] for bone in armature["bones"]),
                         ragdoll["objectId"], ragdoll["skeletonObjectId"],
                         *(bone["objectId"] for bone in ragdoll["bones"]), *dict.fromkeys(ragdoll["bodyObjectIds"])],
        "editableObjectIds": [record["objectId"] for record in physics["records"]
                              if any(field["editable"] for field in record["fields"])],
        "physicsIdentitySha256": physics["identitySha256"],
    }


def run(run_directory, bridge, physics_source, object_id):
    """! Compare XML, a verified staged-edit snapshot, and an adopted binary round trip."""
    source = run_directory / "jolt-joints.xml"
    _fixture(physics_source, source, object_id)
    contents = source.read_bytes()
    snapshot = bridge.read_ragdoll_simulation(source)
    assert snapshot["schemaVersion"] == 1
    assert [body["objectId"] for body in snapshot["bodies"]] == list(map(object_id, (6, 40)))
    records = snapshot["joints"]
    assert [joint["objectId"] for joint in records] == [object_id(index) for index in (44, *range(201, 210))]
    hinge, point, unlimited, hinge_limits, ragdoll, ragdoll_limits, slider, unsupported, invalid, modified = records
    assert hinge["definitionObjectId"] == object_id(45) and hinge["kind"] == "limitedHinge"
    assert [joint["issue"] for joint in records[:7]] == [None] * 7
    assert point["priority"] == 3 and point["wantRuntime"] and point["kind"] == "point"
    assert point["orderedBodyObjectIds"] == [object_id(40), object_id(6)]
    assert point["bodyAObjectId"] == object_id(40) and point["bodyBObjectId"] == object_id(6)
    assert point["frameA"]["translationMetres"] == [1, 0, 0] and point["frameB"]["translationMetres"] == [0, 0, -2]
    assert point["ballSocket"] == {"solvingMethod": 1, "bodiesToNotify": 3, "nativeVelocityStabilizationFactor": 23,
                                   "nativeMaxImpulse": 12.5, "inertiaStabilizationFactor": 0.75}
    assert point["stabilization"] == {"enabled": True, "nativeMaxAngleRadians": 0.375}
    assert unlimited["kind"] == "hinge" and unlimited["freeRotationAxis"] == 2 and unlimited["hingeLimit"] is None
    assert hinge_limits["kind"] == "hingeLimits" and ragdoll_limits["kind"] == "ragdollLimits"
    for pivotless in (hinge_limits, ragdoll_limits):
        assert pivotless["frameA"]["translationMetres"] is None and pivotless["frameB"]["translationMetres"] is None
    assert isclose(abs(hinge_limits["frameA"]["rotationXyzw"][2]), sqrt(0.5), abs_tol=1e-6)
    assert hinge_limits["freeRotationAxis"] == 1 and hinge_limits["hingeLimit"]["axisInA"] == 2
    assert ragdoll["kind"] == "ragdoll" and ragdoll["ragdollLimits"] == ragdoll_limits["ragdollLimits"]
    limits = ragdoll["ragdollLimits"]
    assert (limits["twist"]["axisInA"], limits["twist"]["axisInB"], limits["twist"]["referenceAxis"]) == (0, 0, 2)
    assert isclose(limits["twist"]["minDegrees"], 170, abs_tol=2e-5)
    assert isclose(limits["twist"]["maxDegrees"], 190, abs_tol=2e-5)
    assert limits["twist"]["tauFactor"] == 0.625
    assert (limits["cone"]["enabledCode"], limits["cone"]["axisInB"], limits["cone"]["measurementMode"]) == (2, 2, 0)
    assert limits["cone"]["nativeMinRadians"] == -100 and limits["cone"]["nativeAngleOffsetIndex"] == 6
    assert (limits["plane"]["enabledCode"], limits["plane"]["axisInA"], limits["plane"]["measurementMode"]) == (0, 1, 1)
    assert isclose(limits["plane"]["nativeMinRadians"], -pi / 7, abs_tol=1e-7)
    assert isclose(limits["plane"]["nativeMaxRadians"], pi / 12, abs_tol=1e-7)
    friction = ragdoll["angularFriction"]
    assert (friction["enabledCode"], friction["firstAxis"], friction["axisCount"]) == (1, 1, 2)
    assert isclose(friction["maxTorqueNewtonMetres"], 0.5, abs_tol=1e-6)
    motor_a, missing, motor_b = ragdoll["motorSlots"]
    assert motor_a["motorObjectId"] == motor_b["motorObjectId"] == object_id(48)
    assert motor_a["nativeDefinition"]["maxEffortNative"] == 240 and motor_a["motorType"] == "hkpPositionConstraintMotor"
    assert missing["motorObjectId"] is None and missing["index"] == 1 and not missing["enabled"]
    assert motor_b["targetOrientation"] == [0, 1, 0, -1, 0, 0, 0, 0, 1]
    assert slider["kind"] == "prismatic" and slider["linearConstraintAxes"] == [2, 0]
    assert (slider["angularFirstAxis"], slider["angularAxisCount"]) == (1, 2)
    travel = slider["linearTravelLimit"]
    assert (travel["axis"], travel["minMetres"], travel["maxMetres"]) == (1, 0.25, 1.5)
    assert isclose(travel["nativeMin"], _SCALE / 4, abs_tol=1e-6)
    assert slider["linearFriction"] == {"enabledCode": 1, "axis": 1, "maxForceNewtons": 3}
    assert slider["motorSlots"][0]["targetPositionMetres"] == 0.5
    assert unsupported["kind"] == "unsupported" and unsupported["typeName"] in unsupported["issue"]
    assert "measurement mode 3" in invalid["issue"]
    modifier, = modified["modifiers"]
    assert modifier["objectId"] == object_id(349) and modifier["typeName"] in modified["issue"]
    assert modifier["parameters"]["nativeFactorA"] == [1, 2, 3, 4]

    link = _linked_request(source, bridge.read_skeleton(source))
    patches = [{"objectId": object_id(45), "values": {"maxDegrees": 50}}]
    edited = bridge.read_edited_ragdoll_simulation(link, patches)
    assert isclose(edited["joints"][0]["hingeLimit"]["maxDegrees"], 50, abs_tol=1e-5)
    assert edited["joints"][1:] == records[1:] and edited["bodies"] == snapshot["bodies"]
    destination = run_directory / "jolt-joints.hkx"
    bridge.export_skeleton(link, patches, str(destination), sidecar=True)
    binary = bridge.read_ragdoll_simulation(destination)
    assert binary["joints"] == edited["joints"] and binary["bodies"] == edited["bodies"]
    assert source.read_bytes() == contents
