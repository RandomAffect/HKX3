# Skyrim SE in-game verification checklist

All in-game checks are pending. Run the human skeleton comparisons first, then the other checks as suitable assets and runtime instrumentation become available.

## Setup and evidence

Use a disposable game profile and a fixed starting save or scene. Record the Skyrim executable version, HKX3 revision, load order, actor or clip, and asset paths and SHA-256 hashes for each variant. Change only the intended asset or matched pair. Verify which files win in the game profile, restart the game between variants, repeat the same sequence, and restore the profile and save after testing. Record the outcome, repetitions, and any reproducible differences with a clip or trace when available.

## Sanitized vanilla human skeleton

On the local stock male fixture, Check reported 349 `hkTransform` W findings and one unsorted global fixup. Default Sanitization changed the disposable copy, after which Check reported zero findings. A second repair produced identical bytes. The stock source was unchanged.

- [ ] **Compare the original and default-sanitized vanilla male skeleton.** Copy the stock `meshes/actors/character/character assets/skeleton.hkx` for the test variant and run `sanitize-hkx` with default options. Run `check-hkx --diagnostic` before and after repair, then record the findings, exit statuses, and both hashes. Use the same stock companion NIF, meshes, behaviors, and clips in both runs. If the hashes match, record the run as a load and playback control for a byte-identical output. [Check and repair commands](../README.md#check-and-repair-a-packfile) · [Vanilla reference poses and body placement](hkx3-armature-ragdoll-design.md#what-the-vanilla-reference-poses-represent)
- [ ] **Exercise animation and both directions of the ragdoll handoff.** Load the same scene with a stock male human actor visible in third person. Compare idle, locomotion with turns and stops, a living knockdown and get-up, a death ragdoll, and a reload. Expect the sanitized asset to load and behave like the original. Look for failed loads, crashes, changes in footing or body placement, visible collision changes, pose snaps, and failed recovery. Repeat a discrepancy with the same starting pose and trigger. [Ragdoll acceptance checks](hkx3-armature-ragdoll-design.md#planned-acceptance-checks)

## Extracted motion mapper scale W

- [ ] **Isolate scale W and compare both variants in game.** Use one human skeleton and its matching assets. Start with a copy that has passed default Sanitization, with `extractedMotionMapping.scale.W = 1` in both mapper directions. Make a second copy with those two fields set to `0`, the value observed in XP32MSSE. Verify that only the two scale W fields differ and that diagnostic Check identifies both. Replay the human sequence above and a repeatable action whose bound clip contains extracted motion. Compare displacement, heading, pose scale, and animation-to-physics and physics-to-animation handoffs. If a reproducible difference appears, change one mapper direction at a time to localize it. Record any matching behavior for the build and scenarios exercised. [Stock and XPMSSE scale W evidence](hkx3-skeleton-mapper-investigation.md#fourth-scale-component-of-extractedmotionmapping) · [Check and Sanitization decision](hkx3-skeleton-mapper-investigation.md#decisions)

## Freshly compressed spline animation

- [ ] **Play fresh managed 64-bit spline output in Skyrim SE.** Install a freshly compressed version of a playable, bound multi-block clip and compare it with the original under the same behavior. Check pose continuity across shared block frames and at the loop seam for a looping clip. Exercise extracted motion, annotation-driven events, and float-track effects in fixtures that use them. Record the encoder mode, exercised block boundaries, and differences in pose, timing, events, or motion. [Skyrim compressor acceptance](havok-spline-compression-csharp-plan.md#acceptance-fixture-and-results) · [Fresh compression workflow](Feature%20-%20Skyrim%20SE%20Spline%20Transform%20Codec.md#verify-fresh-compression) · [Clip and root-motion fixtures](pynifly-skyrim-se-implementation-reference.md#reference-fixtures-and-verification)

## Wing chain mapping

- [ ] **Observe Vampire Brute wing interpolation.** With the stock paired assets, capture the wing pose during driven animation, release to ragdoll, and physics readback. Track `LeftWing1`, `LeftWing2`, and `LeftWing3` against `Ragdoll_LeftWing01` and `Ragdoll_LeftWing02`. Record the middle animation joint's motion relative to the endpoints and repeat on the right wing. Use runtime transform traces if measuring the interpolation itself. [Chain behavior and Vampire Brute example](hkx3-skeleton-mapper-investigation.md#mapper-behavior)

## Edited ragdolls and generated NIFs

The planned normalization must pass offline HKX checks before NIF export. Generate the NIF's ragdoll and physics from that accepted HKX. The stock NIF supplies a historical comparison and a runtime control. [Ragdoll consistency check](hkx3-armature-ragdoll-design.md#ragdoll-consistency-check) · [Ragdoll normalization](hkx3-armature-ragdoll-design.md#ragdoll-normalization)

- [ ] **Verify that the generated NIF matches the accepted HKX.** Once the exporter is available, generate and reopen the NIF. In common frames and units, compare body attachments, collider geometry, mass, COM, inertia, and ordered joint endpoints against the accepted HKX. Record both file hashes and the wrapper profile. [Generated NIF acceptance checks](hkx3-armature-ragdoll-design.md#planned-acceptance-checks) · [Body wrapper conventions](hkx3-armature-ragdoll-design.md#nif-free-preview-and-generated-skyrim-nif)
- [ ] **Exercise the matched HKX and generated NIF in game.** Compare the pair with the matching stock control during animation drive, release to ragdoll, collision, and recovery. For human fixtures, observe the COM, knees, and feet in standing and flexed poses. Record displaced pivots, loss of foot contact, visible pose snaps, or mesh deformation. For a nonzero `bhkRigidBodyT` offset fixture, verify the body frame during both drive and readback before qualifying that wrapper. [Stock hierarchy and pose evidence](hkx3-skeleton-mapper-investigation.md#corpus-findings) · [Body wrapper conventions](hkx3-armature-ragdoll-design.md#nif-free-preview-and-generated-skyrim-nif)
- [ ] **Verify named collider behavior and capacity.** Use a fixture with known runtime consumers and confirm that the game recognizes each intended collider. Vary the count around the observed stock maximum of three while preserving the intended consumer bindings. Record which colliders take effect and whether the runtime rejects or ignores any. [Named collider membership and unverified limit](hkx3-armature-ragdoll-design.md#physicsdata-views-and-packfile-storage)

## Physics calibration

- [ ] **Calibrate the runtime behaviors with controlled fixtures.** Establish the live world and solver profile. On an uncapped angular spring fixture, hold initial error and rate fixed while varying inertia and timestep. Vary mass in a prismatic fixture. Measure powered-chain axes and solver row order, break-threshold behavior, packed body caps, and callback and phantom behavior where the target runtime consumes those records. Record inputs and measured outputs with the runtime and solver settings. [SkeletonModel runtime acceptance](hkx3-skeleton-model-coverage.md#implementation-order-and-acceptance)
