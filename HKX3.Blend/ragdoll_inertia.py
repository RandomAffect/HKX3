# SPDX-License-Identifier: GPL-3.0-only

"""Fit the authored HKX mass properties independently of contact geometry."""

import math


_TRIANGLE_ROUNDOFF = 1e-6
_BLENDER_FLOAT_MAX = float.fromhex("0x1.fffffep+127")


def fit_inertia(mass, moments):
    """! Return the native inertia source and its three input values.

    Inputs are kilograms and body-local principal moments in kg·m².
    BOX values are local half extents in metres. PRINCIPAL retains valid
    limiting cases that have no positive-volume box.
    """
    if mass is None or not math.isfinite(mass) or mass <= 0:
        raise ValueError("The dynamic mass must be finite and positive.")
    if len(moments) != 3 or any(value is None or not math.isfinite(value) or value <= 0 for value in moments):
        raise ValueError("The authored principal moments must be finite and positive.")
    ix, iy, iz = moments
    slacks = (iy + iz - ix, iz + ix - iy, ix + iy - iz)
    minimum = min(slacks)
    if minimum < -_TRIANGLE_ROUNDOFF * max(moments):
        raise ValueError("The authored moments violate the inertia triangle inequalities.")
    if minimum <= 0:
        return "PRINCIPAL", (ix, iy, iz)
    half_extents = tuple(math.sqrt(1.5 * slack / mass) for slack in slacks)
    if not all(0 < extent <= _BLENDER_FLOAT_MAX for extent in half_extents):
        raise ValueError("The fitted box is outside Blender's supported length range.")
    return "BOX", half_extents


def fit_body_inertia(body):
    """! Fit the typed diagonal HKX tensor from a detached preview body."""
    tensor = body.get("inertiaAtCenterOfMassKgM2")
    if tensor is None or len(tensor) != 3 or any(len(row) != 3 for row in tensor):
        raise ValueError("The dynamic body has no authored 3 × 3 inertia tensor.")
    if any(tensor[row][column] != 0 for row in range(3) for column in range(3) if row != column):
        raise ValueError("The body inertia axes do not match the authored HKX frame.")
    return fit_inertia(body.get("massKilograms"), tuple(tensor[axis][axis] for axis in range(3)))
