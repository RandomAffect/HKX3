# SPDX-License-Identifier: GPL-3.0-only

"""Independent SI predictions for the detached rigid-body preview."""

import math
from importlib import import_module
from pathlib import Path
import sys
import unittest

from mathutils import Matrix, Vector


FPS = 120
NO_GRAVITY = (0.0, 0.0, 0.0)


def body(name, *, inertia=((2.0, 0.0, 0.0), (0.0, 3.0, 0.0), (0.0, 0.0, 4.0)), mass=2.0,
         com=(0.0, 0.0, 0.0), gravity_multiplier=1.0):
    return {
        "name": name, "objectId": name, "centerOfMassMetres": com,
        "motionType": "dynamic" if mass is not None else "fixed", "massKilograms": mass,
        "inertiaAtCenterOfMassKgM2": inertia, "linearDamping": 0.0, "angularDamping": 0.0,
        "gravityMultiplier": gravity_multiplier,
    }


def joint(kind, *, point_a=(0.0, 0.0, 0.0), point_b=(0.0, 0.0, 0.0), **settings):
    rotation = (0.0, 0.0, 0.0, 1.0)
    return {
        "kind": kind, "bodyAObjectId": "body", "bodyBObjectId": "world", "name": kind,
        "frameA": {"translationMetres": point_a, "rotationXyzw": rotation},
        "frameB": {"translationMetres": point_b, "rotationXyzw": rotation},
        **settings,
    }


def create(test, bodies, poses, joints=(), *, previous=None, contacts=None, gravity=NO_GRAVITY):
    records = {"bodies": bodies, "joints": joints, "warnings": []}
    targets = {1: poses} if previous is None else {0: previous, 1: poses}
    session = dynamics.create_dynamics(records, targets, 1, FPS, 180, contacts or (lambda _: ()), gravity=gravity)
    test.addCleanup(session.close)
    return session


class DynamicsTests(unittest.TestCase):
    def test_gravity_and_release_linear_velocity_use_metres_per_second(self):
        current = Vector((2.0, 0.0, 1.5))
        previous = current - Vector((0.125 / FPS, 0.0, 0.0))
        session = create(self, [body("body", gravity_multiplier=0.5)], {"body": Matrix.Translation(current)},
                         previous={"body": Matrix.Translation(previous)}, gravity=(0.0, 0.0, -9.81))
        pose = session.body_poses(121)["body"]
        observed = pose.translation.copy()
        continuous_z = 1.5 - 9.81 * 0.5 / 2
        discrete_z = continuous_z - 9.81 * 0.5 / (2 * FPS)
        self.assertAlmostEqual(observed.x, 2.125, delta=2e-5)
        self.assertAlmostEqual(observed.z, discrete_z, delta=4e-6)
        self.assertAlmostEqual(observed.z, continuous_z, delta=0.021)
        pose.translation = (0.0, 0.0, 0.0)
        self.assertEqual(session.body_poses(121)["body"].translation, observed)
        print(f"SI flight at 1 s, x {observed.x:.8f} m vs 2.12500000 m, z {observed.z:.8f} m "
              f"vs {discrete_z:.8f} m discrete and {continuous_z:.8f} m continuous")

    def test_off_centre_impulse_uses_rotated_full_tensor_and_com(self):
        # I_body = [[2, 1], [1, 3]] in the XY block. Rotating by 90 degrees
        # about Z yields I_world^(-1) = [[2, 1], [1, 3]]/5 in that block.
        inertia = ((2.0, 1.0, 0.0), (1.0, 3.0, 0.0), (0.0, 0.0, 4.0))
        local_com = Vector((0.0, 0.25, 0.0))
        release = Matrix.Rotation(math.pi / 2, 4, "Z")
        previous = release.copy()
        previous.translation.x = 1.0 / FPS
        contact = dynamics.Contact("body", None, Vector((-0.25, 0.0, 1.0)), Vector((1.0, 0.0, 0.0)), 0.0, 0.0, 0.0)
        session = create(self, [body("body", inertia=inertia, com=local_com)], {"body": release},
                         previous={"body": previous}, contacts=lambda _: (contact,))
        result = session.body_poses(2)["body"]
        velocity_x = FPS * ((result @ local_com).x + 0.25)
        delta = (result @ release.inverted()).to_3x3()
        omega_x = FPS * (delta[2][1] - delta[1][2]) / 2
        omega_y = FPS * (delta[0][2] - delta[2][0]) / 2

        # Unit closing speed, 2 kg mass and Y torque arm 1 m give J = 1/(1/2+3/5).
        impulse = 10.0 / 11.0
        self.assertAlmostEqual(velocity_x, -1.0 + impulse / 2, delta=6e-6)
        # Read back velocity via the sine of a small angle in Blender's float matrix.
        self.assertAlmostEqual(omega_x, impulse / 5, delta=2e-5)
        self.assertAlmostEqual(omega_y, impulse * 3 / 5, delta=2e-5)
        print(f"Off-centre impulse, COM vx {velocity_x:.8f} vs {-6/11:.8f} m/s, "
              f"omega ({omega_x:.8f}, {omega_y:.8f}) vs ({2/11:.8f}, {6/11:.8f}) rad/s")

    def test_release_angular_velocity_keeps_a_stationary_offset_com(self):
        local_com = Vector((0.2, 0.0, 0.0))
        sine, cosine = math.sin(-0.3 / FPS), math.cos(-0.3 / FPS)
        prior = Matrix(((cosine, -sine, 0, 0), (sine, cosine, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)))
        prior.translation = local_com - prior @ local_com
        session = create(self, [body("body", com=local_com)], {"body": Matrix.Identity(4)},
                         previous={"body": prior})
        result = session.body_poses(121)["body"]
        angle = math.atan2(result[1][0], result[0][0])
        self.assertAlmostEqual(angle, 0.3, delta=2e-6)
        self.assertLess(((result @ local_com) - local_com).length, 3e-7)
        print(f"Torque-free release rotation at 1 s, {angle:.8f} vs 0.30000000 rad")

    def test_contact_works_when_b_is_the_only_dynamic_body(self):
        previous = {"body": Matrix.Translation((0, 0, 1.0 / FPS)), "world": Matrix.Identity(4)}
        poses = {"body": Matrix.Identity(4), "world": Matrix.Identity(4)}
        contact = dynamics.Contact("world", "body", Vector((0, 0, 0)), Vector((0, 0, -1)), 0.0, 0.0, 1.0)
        session = create(self, [body("body"), body("world", mass=None)], poses,
                         previous=previous, contacts=lambda _: (contact,))
        result = session.body_poses(2)
        self.assertAlmostEqual(result["body"].translation.z, 1 / FPS, delta=1e-8)
        self.assertEqual(result["world"], poses["world"])

    def test_authored_separate_point_anchors_move_body(self):
        anchor = joint("point", point_a=(-0.3, 0.0, 0.0), point_b=(0.2, 0.0, 0.0))
        session = create(self, [body("body"), body("world", mass=None)],
                         {"body": Matrix.Translation((1.25, 0.0, 0.0)), "world": Matrix.Identity(4)}, [anchor])
        result = session.body_poses(61)
        self.assertAlmostEqual(result["body"].translation.x, 0.5, delta=1e-4)
        self.assertEqual(result["world"].translation, Vector((0.0, 0.0, 0.0)))
        print(f"Separate local anchors, body x {result['body'].translation.x:.8f} vs 0.50000000 m")

    def test_ragdoll_angular_friction_uses_a_basis_and_torque_units(self):
        friction = {"firstAxis": 0, "axisCount": 1, "maxTorqueNewtonMetres": 0.2}
        ragdoll = joint("ragdoll", angularFriction=friction)
        # Body A's local X is world Y, and its local X inertia is 2 kg·m².
        release = Matrix.Rotation(math.pi / 2, 4, "Z")
        sine, cosine = math.sin(-0.3 / FPS), math.cos(-0.3 / FPS)
        previous = Matrix(((cosine, 0, sine, 0), (0, 1, 0, 0), (-sine, 0, cosine, 0), (0, 0, 0, 1))) @ release
        session = create(self, [body("body"), body("world", mass=None)],
                         {"body": release, "world": Matrix.Identity(4)}, [ragdoll],
                         previous={"body": previous, "world": Matrix.Identity(4)})
        result = session.body_poses(121)["body"] @ release.inverted()
        angle = math.atan2(result[0][2], result[2][2])
        expected = 0.3 - 0.2 / 2.0 * (1.0 + 1.0 / FPS) / 2.0
        self.assertAlmostEqual(angle, expected, delta=6e-7)
        print(f"Angular friction after 1 s, {angle:.8f} vs {expected:.8f} rad")

    def test_hinge_motor_respects_torque_and_enabled_state(self):
        drive = {"kind": "velocity", "coordinate": "angular", "axisIndex": 2,
                 "enabled": True, "minEffort": -5.0, "maxEffort": 5.0, "tau": 1.0,
                 "velocityTarget": 180.0, "useVelocityTargetFromConstraintTargets": False}
        for enabled in (True, False):
            with self.subTest(enabled=enabled):
                hinge = joint("limitedHinge", freeRotationAxis=2, motors=[{**drive, "enabled": enabled}])
                session = create(self, [body("body"), body("world", mass=None)],
                                 {"body": Matrix.Identity(4), "world": Matrix.Identity(4)}, [hinge])
                result = session.body_poses(13)["body"]
                angle = math.degrees(math.atan2(result[1][0], result[0][0]))
                expected = math.degrees(5.0 / 4.0 * 12 * 13 / (2 * FPS**2)) if enabled else 0.0
                self.assertAlmostEqual(angle, expected, delta=2e-6)
                self.assertEqual(bool(session.diagnostics), enabled)
                print(f"Hinge motor enabled={enabled}, angle {angle:.8f} vs {expected:.8f} degrees at 0.1 s")

    def test_hinge_limit_is_signed_and_uses_independent_orientation(self):
        # The dynamic side has an authored +20 degree frame rotation about Z.
        # Its +30 degree world pose places the joint coordinate at +50 degrees.
        half_angle = math.radians(10.0)
        hinge = joint("limitedHinge", freeRotationAxis=2,
                      hingeLimit={"minDegrees": -10.0, "maxDegrees": 15.0, "enabled": True, "axis": 2})
        hinge["frameA"]["rotationXyzw"] = (0.0, 0.0, math.sin(half_angle), math.cos(half_angle))
        session = create(self, [body("body"), body("world", mass=None)],
                         {"body": Matrix.Rotation(math.radians(30.0), 4, "Z"), "world": Matrix.Identity(4)}, [hinge])
        result = session.body_poses(61)["body"]
        angle = math.degrees(math.atan2(result[1][0], result[0][0]))
        self.assertGreaterEqual(angle, -30.001)
        self.assertLessEqual(angle, -4.999)

    def test_position_motor_uses_signed_effort_and_angular_target(self):
        drive = {"kind": "position", "coordinate": "angular", "axisIndex": 2,
                 "enabled": True, "minEffort": -2.0, "maxEffort": 8.0, "tau": 0.3, "damping": 1.0,
                 "proportionalRecoveryVelocity": 0.0, "constantRecoveryVelocity": 0.0,
                 "targetAngleDegrees": -15.0}
        hinge = joint("limitedHinge", freeRotationAxis=2, motors=[drive])
        session = create(self, [body("body"), body("world", mass=None)],
                         {"body": Matrix.Identity(4), "world": Matrix.Identity(4)}, [hinge])
        result = session.body_poses(13)["body"]
        angle = math.degrees(math.atan2(result[1][0], result[0][0]))
        expected = math.degrees(-2.0 / 4.0 * 12 * 13 / (2 * FPS**2))
        self.assertAlmostEqual(angle, expected, delta=2e-6)
        print(f"Position target at -15 degrees, angle {angle:.8f} vs {expected:.8f} degrees at 0.1 s")

    def test_prismatic_motor_force_and_authored_travel(self):
        drive = {"kind": "velocity", "coordinate": "linear", "axisIndex": 0,
                 "enabled": True, "minEffort": -12.0, "maxEffort": 12.0, "tau": 1.0,
                 "velocityTarget": 1.0, "useVelocityTargetFromConstraintTargets": False}
        slider = joint("prismatic", point_b=(0.25, 0.0, 0.0), motors=[drive],
                       linearTravelLimit={"axis": 0, "minMetres": 0.0, "maxMetres": 0.1},
                       linearConstraintAxes=[1, 2], angularConstraintAxes=[0, 1, 2])
        session = create(self, [body("body"), body("world", mass=None)],
                         {"body": Matrix.Translation((0.25, 0.0, 0.0)), "world": Matrix.Identity(4)}, [slider])
        at_0_1s = session.body_poses(13)["body"]
        at_1s = session.body_poses(121)["body"]
        initial_motion = 0.25 + 12.0 / 2.0 * 12 * 13 / (2 * FPS**2)
        self.assertAlmostEqual(at_0_1s.translation.x, initial_motion, delta=3e-7)
        self.assertAlmostEqual(at_1s.translation.x, 0.35, delta=3e-7)
        self.assertEqual(at_1s.translation.yz, Vector((0.0, 0.0)))
        print(f"Prismatic motor, x {at_0_1s.translation.x:.8f} vs {initial_motion:.8f} m at 0.1 s, "
              f"then {at_1s.translation.x:.8f} vs 0.35000000 m at the travel bound")

    def test_prismatic_spring_uses_newtons_per_metre(self):
        drive = {"kind": "springDamper", "coordinate": "linear", "axisIndex": 0, "enabled": True,
                 "minEffort": -20.0, "maxEffort": 20.0, "targetPositionMetres": 0.4,
                 "linearSpringStiffness": 25.0, "linearSpringDamping": 5.0}
        slider = joint("prismatic", motors=[drive],
                       linearTravelLimit={"axis": 0, "minMetres": 0.0, "maxMetres": 1.0},
                       linearConstraintAxes=[1, 2], angularConstraintAxes=[0, 1, 2])
        release = Matrix.Translation((0.2, 0.0, 0.0))
        previous = Matrix.Translation((0.2 - 0.5 / FPS, 0.0, 0.0))
        session = create(self, [body("body"), body("world", mass=None)],
                         {"body": release, "world": Matrix.Identity(4)}, [slider],
                         previous={"body": previous, "world": Matrix.Identity(4)})
        # Stiffness contributes 5 N and damping -2.5 N at the release pose.
        expected_movement = (0.5 + 2.5 / (2 * FPS)) / FPS
        found = session.body_poses(2)["body"].translation.x - release.translation.x
        self.assertAlmostEqual(found, expected_movement, delta=5e-8)
        print(f"Prismatic spring, first step moved {found:.8f} vs {expected_movement:.8f} m")

    def test_invalid_inertia_refuses_detached_preview(self):
        bad_tensor = ((1.0, 2.0, 0.0), (2.0, 1.0, 0.0), (0.0, 0.0, 1.0))
        with self.assertRaisesRegex(dynamics.UnsupportedDynamics, "positive-definite"):
            create(self, [body("body", inertia=bad_tensor)], {"body": Matrix.Identity(4)})


def run(module_name):
    """! Run the analytical fixtures against the selected add-on solver module."""
    global dynamics
    dynamics = import_module(module_name)
    suite = unittest.defaultTestLoader.loadTestsFromTestCase(DynamicsTests)
    if not unittest.TextTestRunner().run(suite).wasSuccessful():
        raise AssertionError("Detached ragdoll dynamics regressions failed.")


if __name__ == "__main__":
    sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
    run("ragdoll_dynamics")
