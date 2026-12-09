# Armature and ragdoll design

Reading a Skyrim SE skeleton initializes the manipulation hierarchy and a private in-memory HKX object graph. The open `SkeletonModel` owns the hierarchy, and its HKX object model is the sole authority for object UUIDs. `Commit` applies hierarchy edits to the graph, `Restore` rebuilds the hierarchy from it, and `WriteSkeleton` synchronizes and publishes the model. Editing and saving require only the HKX.

Use the [current API](#current-skeletonmodel-api) to open, inspect, edit, and save a supported skeleton. See [planned changes](#planned-changes) for creation-time UUIDs, optional sidecar publication on binary saves, coupled reference-pose editing, preview, and NIF export.

## Packfile binding and invariants

### Skeleton asset profile

The read and write APIs use the same Skyrim SE skeleton asset profile. A valid asset has one unambiguous animation skeleton, with each bone, parent, and reference pose entry resolvable. A ragdoll is optional. When present, apply the graph binding rules below to its skeleton, bone-to-body associations, joints, and mapper references.

Apply the profile to the asset as a whole. Allow skeleton-related containers and records, including the optional ragdoll, skeleton mappers, companion physics data, Resource Data, and private format information needed for round-trip fidelity. Reject unrelated asset payloads such as embedded animation clips or behavior graphs. Existing source fidelity records remain private, including related definitions that were disconnected on import.

### Binding the graph

- Resolve the ragdoll skeleton through `hkaRagdollInstance.skeleton`. Resolve the animation skeleton through `hkaAnimationContainer.skeletons` after excluding that ragdoll skeleton by reference, or directly from a standalone `hkaSkeleton` root. Identify each mapper by its ordered skeleton references. If there is more than one candidate for a role, report the ambiguity. Armature-only files expose the animation skeleton with an absent ragdoll and absent ragdoll maps. [Animation container](../HKX3/HKX/Internal/Models/hkaAnimationContainer.cs) · [Root container](../HKX3/HKX/Internal/Models/hkRootLevelContainer.cs)
- Bind a companion system to the ragdoll through its shared body references when there is a unique match. Report ambiguous matches and preserve unrelated systems privately.
- Preserve bone, body, and joint order on import. Within the object model, links refer to their actual owners and targets. Translate them to owner-local indices at the packfile boundary. Validate matching bone, parent, and pose counts, valid acyclic parent links, mapper endpoints in the correct skeletons, valid bone-to-body slots, and joint endpoints in the body collection of the owning instance or system.
- Expose ordered collections and link endpoints through read-only views. Any future structural edit must update affected links as a unit. For example, reordering bones requires remapping parent and pose entries, both directional mappers, and any affected bone-indexed records such as local frames or animation bindings. Report the affected object and index when a relationship cannot be resolved. [Local frame records](../HKX3/HKX/Internal/Models/hkaSkeletonLocalFrameOnBone.cs) · [Animation binding](../HKX3/HKX/Internal/Models/hkaAnimationBinding.cs)
- On import, map each source record once to its model identity. Preserve shared references and distinct source identities. The private HKX file model retains ordered fields, unexposed data, imported disconnected records, and layout details. The packfile adapter uses the existing HKX reader and writer. [Packfile model](../HKX3/HKX/PackFile.cs)

## Current SkeletonModel API

Open the model, keep its owning reference while using descendant handles, and save to an explicit destination. This example inspects the bone count and saves XML with the model’s assigned object IDs. [File output rules](hkx3-requirements.md#file-output-and-publication)

```csharp
using HKX3;

var model = SkeletonModel.ReadSkeleton("skeleton.hkx");
System.Console.WriteLine(model.Armature.Bones.Count);
SkeletonModel.WriteSkeleton("skeleton-inspected.xml", model);
```

### Method owners and signatures

The C# file entry points are public static methods on `SkeletonModel`. `ReadSkeleton` returns the caller-owned root. The other public model types in these signatures are typed weak handles with methods and read-only properties. Navigation exposes `Armature.Bones`, `Armature.Ragdoll`, `Armature.AnimationToRagdoll`, `Armature.RagdollToAnimation`, and the ordered `Ragdoll.Bones`, `Ragdoll.Bodies`, and `Ragdoll.Constraints` through those handles. The two collider views expose a common `Collider` handle carrying the same body identity. Mutations resolve the receiving handle and run on the owner. The adapter uses the existing generic `PackFile` operations in `HKX3.Util` internally. [Generic packfile operations](../HKX3/HKX/Util.cs)

**Open, save, and restore**

| Owner | Signature | Contract |
| --- | --- | --- |
| `SkeletonModel` | `public static SkeletonModel ReadSkeleton(string pathname)` | Detect and validate the source by content. Restore IDs from a valid adjacent binary sidecar or assign them during a sidecar-free binary read. Return the strong root reference only after validating all HKX object UUIDs. |
| `SkeletonModel` | `public static void WriteSkeleton(string pathname, SkeletonModel model)` | Save the synchronized model as XML or HKX and advance the checkpoint on success. [Output rules](hkx3-requirements.md#file-output-and-publication) |
| `SkeletonModel` | `public Armature Armature { get; }` | Return the weak handle to the owned armature. The armature navigates to the optional ragdoll. |
| `SkeletonModel` | `public void Commit()` | Apply the current manipulation records to the in-memory HKX object graph. |
| `SkeletonModel` | `public void Restore()` | Rebuild the manipulation hierarchy from the in-memory HKX object graph and invalidate handles to discarded records. |
| `SkeletonModel` | `public void Reset()` | Call `Restore()` through the compatibility alias. |

**Inspect the model**

| Owner | Signature | Contract |
| --- | --- | --- |
| `Armature` | `public Ragdoll? Ragdoll { get; }` | Navigate to the associated ragdoll when present. |
| `Bone`, `RagdollBone` | `public BoneTransform GetReferenceLocalTransform()` | Return the parent-relative pose in API units. The same transform type represents both skeletons. |
| `RagdollBone` | `public RigidBody? Body { get; }` | Resolve the bone's body through the ragdoll instance's body-slot map. |
| `BoneTransform` | `public static BoneTransform FromAxisAngleDegrees(Vector3 translationMetres, Vector3 unitAxis, float angleDegrees, Vector3 scale)` | Construct a parent-relative transform from an explicit axis and angle in degrees. Store the rotation as a unit quaternion. |
| `Ragdoll` | `public PhysicsData PhysicsData { get; }` | Expose the public collider and joint views. |
| `PhysicsData` | `public IReadOnlyList<NamedCollider> NamedColliders { get; }` | Enumerate system-only body colliders in their source order. |
| `PhysicsData` | `public IReadOnlyList<RagdollCollider> RagdollColliders { get; }` | Enumerate collider views in ragdoll body order. |
| `PhysicsData` | `public IReadOnlyList<JointConstraint> JointConstraints { get; }` | Enumerate joint views in ragdoll instance order followed by unmatched system joints in source order. |
| `PhysicsData` | `public PhysicsCompanionState? GetCompanionState()` | Read the bound companion's authored metadata and world settings, action slots, phantoms, and stored contacts in native units. |
| `PhysicsData` | `public IReadOnlyList<string> Diagnostics { get; }` | Read reported issues such as ambiguous joint matches. |
| `Collider` | `public Shape? Shape { get; }` · `public RigidTransform ModelFromBody { get; }` | Expose the current shape association and authored placement in API units. A body without a shape exposes an absent shape. |
| `NamedCollider` | `public string Name { get; }` | Return the authored name. Rename through `PhysicsData` so linked records can be updated together. |
| `RagdollCollider` | `public IReadOnlyList<RagdollBone> Bones { get; }` | Enumerate the bones mapped to this body in ragdoll skeleton order. |
| `NamedCollider`, `RagdollCollider` | `public Collider AsCollider()` | Return the common collider handle for the same body identity. |
| `JointConstraint` | `public JointColliderEndpoints Endpoints { get; }` · `public Constraint? RagdollDefinition { get; }` · `public Constraint? PhysicsSystemDefinition { get; }` | Expose ordered endpoint colliders and either or both definitions for explicit editing. |
| `RigidBody` | `public RigidTransform GetReferenceModelTransform()` · `public BodyPhysicsState GetPhysicsState()` | Return the stored body pose and snapshot its material, filter, live motion, and optional saved motion. Packed velocity caps retain their native bytes. |
| `Shape` | `public ShapeGeometry GetGeometry()` | Return typed local geometry in metres where the stored field is a known length. Expose wrapper and tree child roles, authored list slots, hulls, and native packed mesh, heightfield, and MOPP data. |
| `Constraint` | `public AuthoredConstraintData GetAuthoredData()` · `public JointLimits GetLimits()` · `public IReadOnlyList<MotorSlotInfo> MotorSlots { get; }` | Snapshot authored definition fields and links, return supported angular limits, and expose native slot positions, assigned motors, and known driven coordinates. |
| `ConstraintInstance` | `public (RigidBody A, RigidBody B) Endpoints { get; }` · `public IReadOnlyList<RigidBody> OrderedBodies { get; }` · `public JointEndpointFrames GetEndpointFrames()` · `public IReadOnlyList<ConstraintModifierData> GetModifiers()` | Return the endpoint pair, the full authored order for a chain, complete body-local frames where stored, and modifiers in link order. |
| `ConstraintMotor` | `public ConstraintMotorDefinition GetDefinition()` · `public NativeConstraintMotorDefinition GetNativeDefinition()` | Return the angular position profile for verified angular position links and native parameter views for other motor uses. |

**Edit the model**

| Owner | Signature | Contract |
| --- | --- | --- |
| `Armature` | `public BoneAppendResult AppendBone(BoneDefinition bone)` | Append one animation bone and update the reverse mapper when applicable. Return the new bone handle and the edit report. |
| `PhysicsData` | `public SkeletonEditResult CreateCompanionFromRagdoll()` | Create the companion if absent. Seed its body references, distinct joint definitions, and private defaults from the materialization contract. |
| `PhysicsData` | `public (NamedCollider Collider, SkeletonEditResult Edit) AddNamedCollider(string name, RigidTransform modelFromBody, ShapeGeometry geometry)` | Add a named collider with the specified placement and shape. Create the companion in the same edit if needed. Return the new collider handle and edit report. |
| `PhysicsData` | `public SkeletonEditResult RenameNamedCollider(NamedCollider collider, string name)` | Set the body name and update its known linked metadata. |
| `PhysicsData` | `public SkeletonEditResult SetNamedColliderPlacement(NamedCollider collider, RigidTransform modelFromBody)` | Update the body's authored placement and linked transform metadata, keeping the shape in body-local coordinates. |
| `PhysicsData` | `public SkeletonEditResult RemoveNamedCollider(NamedCollider collider)` | Remove this collider from the system, handling its linked metadata and checking retained references. |
| `PhysicsData` | `public SkeletonEditResult SetCollisionShapeLink(Collider collider, Shape shape)` | Explicitly assign an existing root shape from the same model. Update the body's shape link and linked shape metadata. |
| `PhysicsData` | `public SkeletonEditResult SetCollisionShape(ShapeLocation target, ShapeGeometry geometry, ShapeEditOptions options)` | Resolve a named or ragdoll collider and an optional compound child. Apply the sharing policy and refresh affected metadata and physical properties. |
| `PhysicsData` | `public SkeletonEditResult EditBodyPhysics(BodyPhysicsEdit edit)` | Apply a patch to one ragdoll body. Keep its identity and links. |
| `PhysicsData` | `public SkeletonEditResult EditJointPhysics(JointPhysicsEdit edit)` | Apply a patch to one joint definition. Keep its identity and links. |
| `PhysicsData` | `public (Constraint Definition, SkeletonEditResult Edit) CopyConstraintAndSetLink(Constraint source, ConstraintInstance joint)` | Copy the authored definition into a new owned record and assign it to the selected instance in the same edit. Initialize motor slots as unassigned and disabled. |
| `PhysicsData` | `public SkeletonEditResult SetConstraintDefinitionLink(ConstraintDefinitionLinkEdit edit)` | Assign an existing definition to one instance after validating endpoint and type compatibility. |
| `PhysicsData` | `public (ConstraintMotor Motor, SkeletonEditResult Edit) CreateMotorAndSetLink(ConstraintMotorDefinition definition, MotorSlot slot)` | Create an owned motor and assign it to the selected slot in the same edit. |
| `PhysicsData` | `public SkeletonEditResult EditMotor(ConstraintMotor motor, ConstraintMotorPatch patch)` | Edit one existing motor definition and report the slots that reference it. |
| `PhysicsData` | `public SkeletonEditResult SetMotorLink(MotorLinkEdit edit)` | Set or clear one slot on a constraint definition. Report the instances affected by the link change. |
| `Armature` | `public SkeletonEditResult SetReferencePose(AnimationReferencePoseEdit edit, ReferencePosePropagation propagation)` | Apply a parent-local pose edit with `LocalOnly` on an armature without associated mappers. |

## Encapsulation hierarchy

The caller holds the strong public reference to `SkeletonModel`. The model owns the private HKX checkpoint, the armature, and the optional ragdoll. Every manipulation record has one strong lifetime owner. Links between those records are weak, including links from the armature to the ragdoll and from a collider or joint to a record owned elsewhere. Collections that group the same record expose weak handles and derive their values from the record's owner.

![Ownership hierarchy with solid ownership arrows and dashed weak references](hkx3-armature-ragdoll-ownership.svg)

[Ownership diagram source](hkx3-armature-ragdoll-ownership.dot)

| Sole owner | Records it creates and owns |
| --- | --- |
| Caller | The strong `SkeletonModel` reference returned by `SkeletonModel.ReadSkeleton`. |
| `SkeletonModel` | One `Armature`, an optional `Ragdoll`, and the private HKX checkpoint. |
| `Armature` | Ordered animation `Bone` records and both directional `SkeletonMap` records when present. Each mapper owns its own offset records. Parent and mapper endpoint links are weak. |
| `Ragdoll` | Ordered `RagdollBone` and ragdoll `RigidBody` records, ragdoll `ConstraintInstance` records, and one `PhysicsData`. Bone-to-body links are weak. |
| `PhysicsData` | System-only body records, the optional companion system and its constraint instances, and the shared `Shape`, `Constraint`, and `ConstraintMotor` definitions used by either graph. Body-to-shape, shape-to-child, joint-to-endpoint, joint-to-definition, and definition-to-motor links are weak. |

`NamedCollider` and `RagdollCollider` are views of the body record that owns the name, placement, and shape link. `JointConstraint` projects one or two existing instances and resolves their definitions. These views own no authored records or values. An imported companion membership is a list of weak links with its own source ordering. Independent fields such as the two mapper offsets and the two joint definitions retain their own records even when their values agree. Derived bounds, swept poses, and linked metadata are updated from the owning values when their inputs change.

| Object | Havok representation | Contract |
| --- | --- | --- |
| `Armature` | Animation `hkaSkeleton` | Owns the ordered animation bones and skeleton metadata, including float slots, reference floats, and local frames. Exposes the associated ragdoll and each direction of mapping when present. [Skeleton model](../HKX3/HKX/Internal/Models/hkaSkeleton.cs) |
| `Bone` | Animation `hkaBone` and corresponding `parentIndices` and `referencePose` entries | Holds the name, translation lock, optional parent in the same armature, and parent-local reference transform. The owning armature determines the serialized bone index. [Bone model](../HKX3/HKX/Internal/Models/hkaBone.cs) |
| `SkeletonMap` | One `hkaSkeletonMapper` with inline `hkaSkeletonMapperData` | References the source and destination skeletons. Keeps individual bone pairs and chain endpoints, their stored transform offsets, unmapped-bone settings, extracted-motion mapping, and mapping type. Each direction has its own data and is backed by a separate mapper. [Mapper data](../HKX3/HKX/Internal/Models/hkaSkeletonMapperData.cs) |
| `Ragdoll` | Ragdoll `hkaSkeleton` and its associated `hkaRagdollInstance` | Owns the physics skeleton's ordered bone records and reference pose, plus membership of the ragdoll bodies and joint instances. The instance references that skeleton and carries the ordered `rigidBodies` and `constraints` arrays. `boneToRigidBodyMap` resolves a ragdoll bone index to a body slot. Keep the ragdoll bone hierarchy even when a bone has no associated body. [Ragdoll instance](../HKX3/HKX/Internal/Models/hkaRagdollInstance.cs) |
| `PhysicsData` | Model aggregate spanning `hkaRagdollInstance` and the optional companion `hkpPhysicsData` and `hkpPhysicsSystem` | Owns shared definitions, system-only bodies, and companion joint instances. Exposes collider and joint views. The adapter maps membership and private fields to HKX arrays and objects. [Physics data](../HKX3/HKX/Internal/Models/hkpPhysicsData.cs) · [Physics system](../HKX3/HKX/Internal/Models/hkpPhysicsSystem.cs) |
| `NamedCollider` | A system-only body and its `collidable.shape` | Exposes the body name, model-space placement, and shape by stable handle. `CharacterBumper` is one example. |
| `RagdollCollider` | A ragdoll body and its `collidable.shape`, associated with bones through `hkaRagdollInstance.boneToRigidBodyMap` | Exposes the mapped ragdoll bones, body placement, and shape. A bone with no body has no collider entry. A shared body and its shape are edited through the same backing object. |
| `JointConstraint` | View of one or two `hkpConstraintInstance` records and their data pointers | Exposes ordered collider endpoints and the available ragdoll and physics-system definitions. The caller chooses a definition when editing. |
| `RigidBody` | `hkpRigidBody` | Holds physical properties, stored motion, and a shape reference through its collidable. A physics system may reference the same body as the ragdoll. [Entity fields](../HKX3/HKX/Internal/Models/hkpEntity.cs) · [Shape reference](../HKX3/HKX/Internal/Models/hkpCdBody.cs) |
| `Shape` | Concrete `hkpShape` subtype | Encapsulates collision geometry. Bodies may share a shape, and a composite shape may reference shared child shapes. Preserve the concrete type and its parameters. [Shape model](../HKX3/HKX/Internal/Models/hkpShape.cs) |
| `Constraint` | Concrete `hkpConstraintData` subtype | Holds joint-local frames, limits, and inline motor controls and reference slots supported by the joint type. Multiple instances may reference one definition. [Ragdoll joint data](../HKX3/HKX/Internal/Models/hkpRagdollConstraintData.cs) · [Hinge joint data](../HKX3/HKX/Internal/Models/hkpLimitedHingeConstraintData.cs) |
| `ConstraintMotor` | Standalone concrete `hkpConstraintMotor` subtype | Holds the motor's authored parameters, such as force limits and recovery settings for a position motor. Multiple constraint definitions and slots may reference the same motor. [Motor base](../HKX3/HKX/Internal/Models/hkpConstraintMotor.cs) · [Position motor](../HKX3/HKX/Internal/Models/hkpPositionConstraintMotor.cs) |
| `ConstraintInstance` | `hkpConstraintInstance` | Binds a definition to body endpoints. A chain instance exposes its full ordered body sequence and the endpoint pair. Endpoint order keeps each joint frame associated with its body. The instance keeps its own priority, modifiers, and other serialized fields. [Constraint instance](../HKX3/HKX/Internal/Models/hkpConstraintInstance.cs) |

The two maps connect poses across the skeletons. Animation → ragdoll supplies a target pose for the physics bodies through the bone-to-body association. Ragdoll → animation transfers the simulated pose back to the armature. The ragdoll's constraint instances connect bodies independently of either skeletal parent hierarchy.

### Public handles and creation

The strong `SkeletonModel` root is the only owning public model reference. All descendant references, including collection entries, edit targets, and results, are typed weak handles. A handle carries weak access to its model and a stable record identity. Resolve it only inside an API operation. Reject stale and foreign handles, and use a nullable handle to represent an absent relationship. Removing a record invalidates its handles immediately. Rename and reorder preserve identity. The lookup index is non-owning, and record identities are never reused within a model. Public collection reads return snapshots of handles. Transforms, geometry, diagnostics, and detached output snapshots contain values or weak handles. When the caller releases its last strong reference, the model and checkpoint can be collected, and retained handles cannot keep them alive.

Only the sole owner creates a record. A creation operation validates the owner and all required attachments before publishing the edit. Publish each new shape reachable from a collider, each new constraint definition linked to a joint instance, and each new motor linked to a constraint slot in the same transaction as its first use. Compound shape links are acyclic. Draft input contains values and weak handles. A failed edit publishes no handles or records. If an explicit removal or relink drops the last attachment of a dependent definition, retire that definition in the same transaction after checking remaining model and private file references. Report the retired identities. The packfile adapter preserves imported disconnected records privately for round-trip fidelity.

In the current implementation, `AppendBone` returns a manipulation handle. A commit or save materializes the HKX bone and initializes its UUID. Physics creation methods initialize UUIDs on the staged graph before returning. Some native snapshots already carry object identities, including `PhysicsCompanionState`. The general handle and inventory APIs are part of the [UUID implementation plan](#uuid-implementation-plan). [Pending bones](../HKX3/HKX/Internal/ArmatureData.cs) · [Physics editing and save](../HKX3/HKX/SkeletonModel.cs) · [Companion snapshot](../HKX3/HKX/PhysicsCompanionState.cs)

## HKX data flow and checkpoints

![Read and restore flow from HKX fields into model owners and commit and write flow from edited public objects into HKX fields](hkx3-armature-ragdoll-data-flow.svg)

[Data flow diagram source](hkx3-armature-ragdoll-data-flow.dot)

The private HKX checkpoint is the last accepted HKX object graph in memory. It is the source of the values used to rebuild the manipulation hierarchy during `Restore`. The manipulation hierarchy owns the current editable values and is the sole target of public edits. The adapter maps editable identities to source records and preserves private format details. Native HKX pointer references stay in the checkpoint and staged file graphs.

- **Read.** Detect Skyrim SE binary HKX or HKX XML by content. On binary input, use the adjacent `.ids.json` whenever it exists and validate it for the exact input snapshot under the version 3 rules. An invalid or stale sidecar fails the read. When the sidecar is absent, assign fresh UUIDs during import. For XML, preserve valid object IDs and assign UUIDs to anonymous legacy inline records. Verify that every standalone and inline HKX object, including disconnected definitions, has a valid model-unique UUID before returning the caller-owned model. [Sidecar validation](hkx3-requirements.md#sidecar-validation-and-replacement)
- **Prepare a candidate.** Both `Commit` and `WriteSkeleton` capture a manipulation revision and synchronize it into a staged copy of the checkpoint. Resolve weak targets, materialize pending armature records and initialize their UUIDs, apply removals, and regenerate affected arrays, indices, and aliases. Preserve the UUIDs and untouched fields of surviving objects. Validate the candidate against the skeleton asset profile before accepting it.
- **Commit.** Apply the current manipulation records to a staged HKX object graph and make the validated graph the in-memory checkpoint. Releasing the model discards in-memory state. Publishing committed values to disk still requires `WriteSkeleton`. If candidate preparation fails, preserve the prior checkpoint and keep the edits pending.
- **Restore.** Rebuild the manipulation hierarchy from the HKX object graph retained by the last successful read, commit, or write. After the rebuild succeeds, discard pending edits and invalidate handles to discarded records. Reuse the checkpoint UUIDs and keep surviving handles. A restored record can require a fresh lifetime handle while retaining its checkpoint UUID.
- **Write.** Select binary HKX for `.hkx` and XML for `.xml`, with case-insensitive extension matching. Reject other extensions before opening output. The current writer stages one output and, for binary HKX, validates any existing destination sidecar against the staged bytes. The approved binary change lets the caller publish HKX alone or request a matching sidecar from the candidate's UUIDs. The checkpoint advances after successful publication of the requested output. [Current and approved output rules](hkx3-requirements.md#file-output-and-publication)

`WriteSkeleton` synchronizes pending edits. Use an explicit `Commit` when the caller needs a separate in-memory restore point.

The HKX writer emits modeled fixups from the new layout. It computes each pointer slot and target offset from what it writes, so an unchanged object can acquire a new offset when another record grows. Source fidelity metadata is a separate concern. Recompute the encoding for edited fields and carry forward original bytes or unusual fixups for unchanged fields or slots when they can be mapped to the new layout. The current writer checks the original layout as a whole when certain preservation records are present and can reject a structural edit that moves them. Supporting such edits requires relocating preservation records by field or slot, or reporting which preservation requirement prevents the save. Stage the output and retain the previous file on failure. [Fixup emission and layout restoration](../HKX3/HKX/Internal/PackFileSerializer.cs)

## Frames and units

Use column-vector composition in the editing API. `modelFromBone` is the result of composing `parentIndices` and parent-local `referencePose` from the root. The bone's `referencePose` entry is its translation, XYZW quaternion, and scale relative to its parent. A rigid body's `motion.motionState.transform` describes the body origin and axes in the authored HKX model placement. Body-local geometry, center of mass, and each end of a joint are defined relative to that body origin. Convert HKX `hkTransform` basis tuples through the codec when passing them to column-vector math. The three stored basis tuples become the three basis columns for this convention. [Skeleton fields](../HKX3/HKX/Internal/Models/hkaSkeleton.cs) · [Body motion state](../HKX3/HKX/Internal/Models/hkMotionState.cs) · [Transform serialization](../HKX3/HKX/Internal/XMLSerializer.cs)

**The public API uses Blender scale 1 distances and degrees.** One distance unit is one metre. This applies to transform translations, bone offsets, collider dimensions, body positions, joint pivots, and linear tolerances. Scalar angles use degrees, angular velocity uses degrees per second, time uses seconds, and mass uses kilograms. Expose rotations as unit XYZW quaternions, axes as unit vectors, and scale as dimensionless. Public getters, edit arguments, diagnostics, and preview snapshots use this contract. The simulation backend receives metres and radians. It converts scalar angles and rates at its boundary using `radians = degrees × π / 180` and `degrees = radians × 180 / π`.

Blender defaults to unitless distance coordinates and displays angles in degrees. A scene set to **Metric** and **Unit Scale 1.0** displays one Blender unit as one metre. Blender's Python rotation API reads and writes Euler and axis-angle values in radians. A Blender integration passes scale-1 coordinates directly as metres and converts Python rotation angles to or from the API's degrees. An imported rig authored at another distance scale needs its declared metres-per-Blender-unit conversion before use in this API. [Blender scene units](https://docs.blender.org/manual/en/3.2/scene_layout/scene/properties.html#units) · [Blender Python rotation API](https://docs.blender.org/api/main/mathutils.html#mathutils.Euler)

The file adapters own the Skyrim SE conversion. Use one shared profile with `S = 69.99125 GU/m`, where GU means Skyrim game units. Decode an ordinary stored HKX length or a NIF scene length with `metres = GU / S`. Encode it with `GU = metres × S`. Read and write ordinary Skyrim NIF `bhk` physics lengths in metres directly. The private file model retains native values. Synchronization converts edited and newly created manipulation values at the file boundary. If a live-game adapter needs a runtime world scale, apply it when bridging to that world. The preview already receives distances in metres. [Skyrim scale used by PyNifly](https://github.com/BadDogSkyrim/PyNifly/blob/main/io_scene_nifly/pyn/nifconstants.py#L11-L15) · [Vanilla HKX and NIF unit observations](https://github.com/bryantmh/tes4skyrim/blob/master/asset_convert/havok/hkx_ragdoll.py#L18-L40) · [SE/AE driver scale conversion](https://github.com/ersh1/Precision/blob/main/src/Hooks.cpp#L1712-L1732)

The HKX column describes the actor file adapter. The NIF column records the target conversion for the [planned NIF exporter](#nif-free-preview-and-generated-skyrim-nif).

| Quantity in the public API | Skyrim SE actor HKX write rule | Skyrim SE NIF write rule |
| --- | --- | --- |
| **Skeleton and scene lengths** in m | Multiply translations by `S` for both `hkaSkeleton.referencePose` arrays, mapper offsets, and supported bone attachments and local frames. Clip translation samples and extracted-motion positions passed to a Skyrim HKX clip encoder also use GU. Keep unrelated float tracks in their own channel units. | Multiply `NiNode` and other scene-transform translations, skin-bind translations, and mesh dimensions by `S`. Keep rotation and supported scene scale independent of length conversion. |
| **Collision lengths** in m | Multiply capsule endpoint XYZ, radii, box half extents, convex vertices, child transforms' translations, and bounds by `S`. For a unit-normal plane `n · x + d = 0`, multiply only the distance term `d`. Rebuild packed hull or acceleration structure data using the target shape codec. | Write `bhk` lengths directly in metres, including shape parameters, physics wrapper offsets, and a unit-normal plane's distance term. Encode any packed shape data with the target's metre-space builder. |
| **Body and joint distances, linear velocity, and acceleration** in m, m/s, and m/s² | Multiply stored body positions, swept COM XYZ, local COM, joint pivots, penetration depths and tolerances, linear velocity XYZ, and gravity by `S` where the field belongs to the GU-space actor profile. Use the declared unit profile for a separately authored physics world. | Write metric values in their corresponding `bhk` fields. For plain body placement derived from a `NiNode`, compose the bind pose in SI and write the body position in metres. The serialized `NiNode` itself still uses GU. |
| **Mass and inertia** in kg and kg·m² | Mass remains in kg. A GU-space inertia tensor is `I_HKX = S² × I_SI`. The motion stores inverse inertia XYZ, so write `I_SI⁻¹ / S²` in the represented axes and read the stored inverse inertia as `invI_HKX × S²`. The W lane is reciprocal mass, independent of `S`. Preserve motion-type sentinels. | Write mass in kg and the body-local tensor in kg·m². Apply any body-basis conversion before encoding the full NIF tensor. |
| **Joint angles and angular velocity** in degrees and degrees/s | Multiply by `π / 180` for ordinary joint angles and angular velocity XYZ stored in radians or rad/s. Decode with `180 / π`. Use the target codec and unit rule for packed caps and angular motor parameters. | Apply the same degree-to-radian conversion to ordinary `bhk` joint angles and angular rates. Use the NIF field codec for caps and solver parameters. |
| **Time and unitless values** in s or dimensionless | Preserve seconds, normalized directions, quaternion values, scale factors, friction coefficients, restitution, and gravity multipliers. Apply component order and packing according to the format. | Preserve the same units and encode the format's rotation, scale, and coefficient representations. |
| **Linear force and impulse** in N and N·s, and **torque and angular impulse** in N·m and N·m·s | Multiply confirmed GU-space linear fields by `S` and confirmed rotational fields by `S²`. This includes joint friction torque for a profile that defines it in GU-space torque. A motor field named `maxForce` uses the driven axis's dimensional meaning. | Write metric values where the target field is defined to store them. Resolver rules for motors and solver gains must establish the units and the encoding for that axis and constraint type. Preserve unsupported raw HKX data and report conversions the preview or NIF target requires but cannot encode. |

Decode packed properties before applying units. HKX3's `HavokHalf` decodes the high 16 bits of a binary32 value. Its raw storage is distinct from the numeric value of an IEEE `System.Half`. Use Havok packing for edited damping and gravity factors, and retain raw bits for untouched fields. Damping coefficients and solver gains keep their solver-specific meaning. Velocity caps require the target `hkUFloat8` lookup and the field's angular or linear unit rule. A legacy Havok SDK documents half-revolutions per second for its angular cap setter. That convention divides API degrees/s by 180 before packing, where a target verifies it. Expose a cap for editing only with the verified target rule, and report any target quantization. [HKX3 Half decoder](../HKX3/HKX/Internal/HavokHalf.cs) · [Havok packed types](https://github.com/nitaigao/engine-showcase/blob/master/etc/vendor/havok/Source/Common/Base/Types/hkBaseTypes.h#L384-L456) · [Havok velocity cap interface](https://github.com/nitaigao/engine-showcase/blob/master/etc/vendor/havok/Source/Physics/Dynamics/Entity/hkpRigidBody.h#L248-L258)

Treat each fourth vector lane by its field semantics. Capsule endpoint W repeats the converted radius. Inverse-mass W is mass data, swept COM W can carry timing, and other W lanes may be padding. Basis changes, length conversion, and binary encoding are separate steps. [Havok motion fields](https://github.com/nitaigao/engine-showcase/blob/master/etc/vendor/havok/Source/Physics/Dynamics/Motion/hkpMotion.h#L280-L302) · [Havok rigid-body properties](https://github.com/nitaigao/engine-showcase/blob/master/etc/vendor/havok/Source/Physics/Dynamics/Entity/hkpRigidBody.h#L47-L91)

Resolve a motor's coordinate from the referring constraint slot. A documented linear spring stiffness in N/m and damping in N·s/m have the same numeric values in the actor HKX profile because the force and displacement scale factors cancel. Direct angular stiffness in N·m/rad and damping in N·m·s/rad would encode with `S²`. Treat that angular scale as provisional until the target solver's normalization is verified. Allow lossless native inspection and field edits where the unit or runtime interpretation is still open. [Motor field evidence and conversion rules](hkx3-skeleton-model-coverage.md#constraint-motors)

### What the vanilla reference poses represent

The animation pose defines the rest frames of the full animation hierarchy. The ragdoll pose defines a smaller hierarchy whose origins and axes fit the physical bodies. They represent the same general stance in the sampled rigs. Their local arrays use different parents and their mapped model-space frames can have different origins and axes. The offset from an animation bone to its ragdoll counterpart is distinct from a rigid body's local center of mass and from the joint frames on that body.

| Measurement from the bundled vanilla assets | Result |
| --- | --- |
| Human animation and ragdoll COM | Animation `NPC COM [COM ]` is index 4, with model Z about 0.984570 m. Ragdoll COM is index 0, with model Z about 0.916268 m. The forward mapper offset is about −0.068302 m and the reverse is +0.068302 m along Z in their respective source frames. |
| Other human mapped frames | The foot orientations differ by about 30° (0.524 rad at the format boundary). The maximum translation difference across the 18 mapped pairs is about 0.06832 m. Composing each source model transform with its stored offset reproduces the destination reference position within 0.75 µm across both mappers. |
| HKX ragdoll bones and stored bodies | Human, dragon, and gargoyle stored body frames align with their ragdoll bone model frames at the reference pose, within about 6.2 µm in translation. Keep the body frame observable as a separate value. |
| NIF geometry and joints | For 18 paired human ragdoll capsules, HKX radii and endpoint coordinates match the metre conversion, accounting for endpoint order. The COM capsule radius is about 0.1306003 m in NIF and stored as 9.140879 GU in HKX. The 17 joint pairs have equivalent ordered local axes and pivots after length conversion, and their limits agree in radians. |
| NIF body placement and physics parameters | All 18 plain human NIF `bhkRigidBody` positions and rotations match the composed bind frames of their target NIF nodes after length conversion. For example, the NIF body COM node placement is about 0.9845702 m. The right hand inertia of about 0.00759863 kg·m² per axis agrees after converting the stored HKX value. Other tensors, including COM, differ. Human HKX joint friction fields are zero in the sampled pairs and the paired NIF fields store 10 for each ragdoll joint and 0.01 for each limited hinge. These are serialized asset comparisons. |

## PhysicsData views and packfile storage

`hkpPhysicsData` is meaningful serialized asset data. It contains optional `hkpWorldCinfo` settings such as gravity, collision filtering, and solver parameters, plus references to `hkpPhysicsSystem` objects. Each system records membership of bodies, constraints, actions, and phantoms, along with the system's name, user data, and active flag. [Physics data](../HKX3/HKX/Internal/Models/hkpPhysicsData.cs) · [World settings](../HKX3/HKX/Internal/Models/hkpWorldCinfo.cs) · [Physics system](../HKX3/HKX/Internal/Models/hkpPhysicsSystem.cs)

The editor works with authored assets and uses their serialized body frames as authored placements. Rigid bodies store transforms and velocities in their own motion records. A contact-bearing physics system can also store contact data. The packfile layer preserves these serialized fields according to their format rules. `GetCompanionState()` returns read-only native-unit snapshots of the bound companion’s world settings, actions, phantoms, and stored contacts. [Motion fields](../HKX3/HKX/Internal/Models/hkpMotion.cs) · [Motion state](../HKX3/HKX/Internal/Models/hkMotionState.cs) · [Serialized contacts](../HKX3/HKX/Internal/Models/hkpPhysicsSystemWithContacts.cs)

The vanilla human physics system shares the ragdoll's 18 bodies, adds `CharacterBumper`, and references 17 distinct joint instances with their own definitions for the same ordered body pairs. The ragdoll joint definitions share one standalone position motor, and the physics-system motor slots are null. The stock corpus includes 280 ragdoll-free skeletons out of 328 readable skeleton packfiles, including the first-person human rig and Witchlight. All 48 stock skeleton packfiles with physics data in that audit share every ragdoll body with their companion. The system-only bodies number zero to three per file and include capsules, convex hulls, lists, and MOPP shapes. The audit found null `worldCinfo` and empty actions and phantoms throughout this sample.

**Named colliders.** Identify a body's system-only membership by object reference. Read and edit its name on the body and its shape through `collidable.shape`. Enforce name uniqueness within the owning system when adding or renaming a named collider. The collider handle survives a rename. Update linked Resource Data labels and `hkpShapeInfo.childShapeNames` entries that refer to this collider. Resolve those records through their references and report any known external consumers for review. The body array is variable length. The stock maximum of three named colliders is an observation, and a target runtime limit remains unverified. [Body fields](../HKX3/HKX/Internal/Models/hkpWorldObject.cs) · [Shape metadata](../HKX3/HKX/Internal/Models/hkpShapeInfo.cs) · [Resource handles](../HKX3/HKX/Internal/Models/hkMemoryResourceContainer.cs)

**Ragdoll colliders.** Resolve a ragdoll bone index through `hkaRagdollInstance.boneToRigidBodyMap`, then through the ragdoll instance's `rigidBodies` array and the body's `collidable.shape`. For example, the vanilla human left foot is ragdoll bone and body slot 7, while its body is at slot 4 in the physics-system array. Match the shared body by object identity across those arrays. Group bone handles that resolve to one body into one collider view. An imported ragdoll body without a mapped bone has an empty `Bones` collection. [Ragdoll body map](../HKX3/HKX/Internal/Models/hkaRagdollInstance.cs) · [Shape reference](../HKX3/HKX/Internal/Models/hkpCdBody.cs)

**Joint constraints.** Match companion and ragdoll joints by their ordered body references and compatible definition type. For a chain, compare its full ordered body sequence. Expose the two definitions through one view when the match is unique. Expose an unmatched joint on its own, and report ambiguous matches for explicit selection. Both definitions remain independently editable. A joint view carries its endpoint references for inspection, while edit operations target an explicit definition or motor link.

**Private materialization.** Opening a rig preserves its optional companion, source layout, private fields, and references. The `PhysicsData` view can still expose ragdoll colliders and ragdoll definitions when the companion is absent. When creating a companion, populate its body array with references to the existing ragdoll bodies plus any named colliders. Create distinct system joint instances and definitions from the ragdoll's joint endpoints, frames, limits, and other authored parameters. Initialize the new system joints with null motor links and disabled motor controls. Initialize `worldCinfo` to null and actions and phantoms to empty. The stock profile names the system `Default Physics System`, sets `active` to true, and sets `userData` to zero. Update membership during explicit topology edits. Preserve imported body and joint order and privately stored settings. Treat companion joint definitions as independent authored data after creation. [Physics data](../HKX3/HKX/Internal/Models/hkpPhysicsData.cs) · [World settings](../HKX3/HKX/Internal/Models/hkpWorldCinfo.cs) · [Physics system](../HKX3/HKX/Internal/Models/hkpPhysicsSystem.cs)

## Editing API operations

Each edit stages and validates the affected manipulation records together, then records the changes for synchronization through `Commit` or `WriteSkeleton`. Changes to shared shapes, motors, or bodies identify their scope before applying. Report the affected identities and downstream outputs. Preserve historical source discrepancies until an edit targets the owning value and its dependent fields. The HKX writer receives the synchronized candidate.

Public methods accept one edit per call. For a sequence of edits, call `Commit` before the first edit, then make the individual calls in dependency order. If any call fails, call `Restore` to discard the entire sequence and rebuild the hierarchy from the committed HKX state. After a successful sequence, call `Commit` to accept it in memory or `WriteSkeleton` to save it. A single edit still updates its dependent records together.

`SkeletonEditResult` reports affected weak handles, retired identities, and downstream assets that need regeneration or review. `BoneAppendResult.Bone` exposes the weak handle to the new bone. Reject invalid edit arguments, ambiguous links, or unsupported HKX values before publishing the edit. The editor reports edit success and write success independently. Read companion pairing diagnostics through `PhysicsData.Diagnostics`.

The armature editing API supports `AppendBone` on armature-only assets and rigs with a ragdoll-to-animation mapper. The reverse map exposes a pending append in its unmapped destination list immediately. Each available mapper exposes its simple pairs, chain endpoints, unmapped destination handles, offsets, and settings in authored order. The two-argument `SetReferencePose` supports `LocalOnly` on armatures without an associated mapper. Coupled pose edits are a later stage.

`Ragdoll.PhysicsData` binds the companion through shared bodies and exposes separate joint views with diagnostics when pairing is ambiguous. Edits stage a private graph and update the live views after validation. `Commit` or `WriteSkeleton` accepts the staged physics together with any pending armature edits. `Restore` rebuilds both from the accepted HKX graph. Creating a companion requires a root level container and at least one ragdoll body that the companion can reference.

Geometry editing supports capsules, spheres, and boxes, including occurrences under supported list and transform wrappers. Primitive mass refits require an inertia tensor representable by the selected motion. Body edits support verified live and saved dynamic fields. Joint edits support authored frame and limit fields for the supported hinge and ragdoll types. Motor edits can patch native position, velocity, spring-damper, and callback parameters, and retain the angular position patch for verified angular links. The motor link editor supports limited hinge, ragdoll, and prismatic slots. Hull, mesh, heightfield, and MOPP geometry edits require a compatible builder. Chain topology edits require validation against the authored ordered body and link sequences.

Shared references retain model-local identity. A selected occurrence edit preserves independent inline records and allocates new identities for inline records in a copied compound path. Where the field dimensions are unresolved, snapshots expose the original packed or solver values. [Public physics coverage and limits](hkx3-skeleton-model-coverage.md#implemented-public-coverage)

### Transform, shape, and pose arguments

```csharp
public readonly record struct BoneTransform(
    Vector3 TranslationMetres, Quaternion Rotation, Vector3 Scale);
public readonly record struct RigidTransform(
    Vector3 TranslationMetres, Quaternion Rotation);
public readonly record struct AnimationReferencePoseEdit(Bone Bone, BoneTransform ParentFromBone);
public sealed record BoneDefinition(
    string Name, Bone? Parent, BoneTransform ParentFromBone, bool LockTranslation);

public readonly record struct ShapeLocation(Collider Collider, IReadOnlyList<int> ChildPath);
public abstract record ShapeGeometry;
public sealed record CapsuleGeometry(
    Vector3 EndpointAMetres, Vector3 EndpointBMetres, float RadiusMetres) : ShapeGeometry;
public sealed record SphereGeometry(float RadiusMetres) : ShapeGeometry;
public sealed record BoxGeometry(
    Vector3 HalfExtentsMetres, float ConvexRadiusMetres) : ShapeGeometry;
public enum ShapeEditScope { ReplaceOccurrence, EditSharedDefinition }
public enum MassPropertyPolicy { Preserve, RefitAtCurrentMass, RefitAtDensity }
public sealed record ShapeEditOptions(
    ShapeEditScope Scope, MassPropertyPolicy MassProperties = MassPropertyPolicy.Preserve,
    float? DensityKilogramsPerCubicMetre = null);

public enum ReferencePosePropagation { LocalOnly, PreserveOffsets, RefitOffsets }
```

- A reference-pose edit targets a weak bone handle owned by the receiving skeleton. In an append, supply a parent handle from the same armature. A null parent selects a root where the target supports one. The adapter assigns the serialized index when synchronizing the append.
- A `ShapeLocation` uses a collider handle from the receiving `PhysicsData`. An empty `ChildPath` selects its root shape. Each path element selects a child of a compound or transform wrapper. `ReplaceOccurrence` copies shared ancestors as needed and redirects that occurrence. `EditSharedDefinition` edits one definition of the same concrete type and validates every referencing body. `RefitAtDensity` requires a positive density. `RefitAtCurrentMass` retains kilograms and recomputes the local COM and tensor from the new geometry.
- The current pose edit accepts `LocalOnly` on an armature without associated skeleton maps. Use `EditBodyPhysics` for an explicit velocity edit. The other propagation modes describe the [planned coupled pose workflow](#editing-either-reference-pose).

### Physics arguments

```csharp
public readonly record struct InertiaTensor(
    float XX, float YY, float ZZ, float XY, float XZ, float YZ);
public sealed record BodyPhysicsEdit(
    RigidBody Body, float? MassKilograms = null,
    InertiaTensor? InertiaAtCenterOfMass = null, Vector3? CenterOfMassMetres = null,
    BodyMaterialEdit? Material = null, BodyMotionEdit? Motion = null,
    CollisionFilterSpec? Filter = null);
public abstract record JointLimits;
public sealed record HingeLimits(float MinDegrees, float MaxDegrees) : JointLimits;
public sealed record RagdollLimits(
    float ConeMaxDegrees, float PlaneMinDegrees, float PlaneMaxDegrees,
    float TwistMinDegrees, float TwistMaxDegrees) : JointLimits;
public readonly record struct JointColliderEndpoints(Collider A, Collider B);
public readonly record struct JointEndpointFrames(RigidTransform A, RigidTransform B);
public sealed record JointPhysicsEdit(
    Constraint Definition, JointEndpointFrames? Frames = null,
    JointLimits? Limits = null, float? MaxFrictionTorqueNewtonMetres = null);
public readonly record struct MotorSlot(Constraint Constraint, int Index);
public sealed record MotorLinkEdit(MotorSlot Slot, ConstraintMotor? Motor);
public sealed record ConstraintDefinitionLinkEdit(ConstraintInstance Joint, Constraint Definition);
```

An omitted patch value preserves the stored field. `InertiaTensor` is symmetric, body-local, and in kg·m² about the authored center of mass. `BodyMaterialEdit` carries friction, restitution, and supported response coefficients. `BodyMotionEdit` carries the motion and quality types, damping, gravity multiplier, and optional authored velocities in metres/s and degrees/s. The motion edit selects the normal authored motion or its saved dynamic state when present. `CollisionFilterSpec` specifies the logical HKX layer and group rules for the supported preview filter profile. `JointEndpointFrames` holds one transform in each ordered body's local frame. Each joint patch names the definition to edit. All instances linked to that definition observe its new values, and the API reports the affected instances. A separate explicit link change is required to split a shared definition.

`ConstraintMotorDefinition` and `ConstraintMotorPatch` carry parameters for the concrete motor subtype using native values or an explicit angular position profile. Limited hinge and prismatic definitions each expose one slot at index zero. A ragdoll exposes three motor slots. Generic and powered-chain definitions expose their stored motor references with unresolved coordinates. `MotorLinkEdit` assigns or clears a slot on a supported owner. A linked motor belongs to the receiving model. The inline motor enable flag, axes, and target values belong to the constraint data. Validate changes so an enabled slot has a motor. To give selected hinges new tuning, create and assign the motor to the first hinge through `CreateMotorAndSetLink`, then make one `SetMotorLink` call per additional hinge. Parameter edits to existing definitions and motors keep their current links.

### Append bones

1. Call `AppendBone` once per bone. Add each new parent first and pass its returned handle in the child's definition. At synchronization, append matching entries to `hkaSkeleton.bones` (`hkaBone.name` and `lockTranslation`), `parentIndices`, and `referencePose`. Keep the three arrays equal in length and preserve the original name, branch order, bone indices, parents, and reference transforms. Use an unlocked translation if clips must translate the new bone. [Bone fields](../HKX3/HKX/Internal/Models/hkaBone.cs) · [Append workflow](https://wiki.beyondskyrim.org/wiki/Arcane_University:Adding_more_bones_for_animation_support_with_3DS_Max#Adding_the_new_bones_to_the_skeleton.hkx_file)
2. If a ragdoll is associated, require its **ragdoll → animation** mapper before appending. At synchronization, write the new bone's animation index to `hkaSkeletonMapperData.unmappedBones`. That list indexes destination `skeletonB`, the armature in this direction. Preserve the original simple and chain entries, offsets, mapping type, and extracted-motion mapping in both directions. Retain the original `keepUnmappedLocal` policy. The vanilla human setting is true, so the helpers keep the supplied local poses while following their parents. The setting applies to the entire list. Carry forward the forward mapper's destination list and the ragdoll and physics object graphs. [Mapper fields](../HKX3/HKX/Internal/Models/hkaSkeletonMapperData.cs) · [Havok unmapped-bone policy](https://github.com/nitaigao/engine-showcase/blob/master/etc/vendor/havok/Source/Animation/Animation/Mapper/hkaSkeletonMapperData.h#L97-L107)
3. The new NIF skeleton nodes take their parent, name, and bind transform from the HKX. Author the new influences separately on each affected mesh. Rebuild that mesh's skin bone references, skin-to-bone bind transform, weights, and partition palettes. The mesh palette indices and weights belong to the mesh. [NIF skin binding and partition reference](pynifly-skyrim-se-nif-implementation-reference.md#skin-bindings-and-bone-weights)
4. Existing animation tracks still target their original indices. Author new tracks for clips that should animate the helpers. Rebuild the clip's transform track payload and `hkaAnimationBinding.transformTrackToBoneIndices` together. A dense clip follows the expanded skeleton order. A sparse clip explicitly targets the helper indices. Preserve the clip's blend mode, events, extracted motion, and float channels when making a bone-only replacement. Review populated mirror pairs and full-animation-skeleton weights or LOD tables in the character and behavior assets that use the new bones. Update only the applicable entries in the animation index domain. [Animation binding](../HKX3/HKX/Internal/Models/hkaAnimationBinding.cs) · [Character mirror pairs](../HKX3/HKX/Internal/Models/hkbMirroredSkeletonInfo.cs) · [SE/AE behavior mask example](https://github.com/Monitor221hz/Skyrim-Skeleton-Auto-Patch/blob/main/src/hook.cpp#L34-L64)

For the vanilla human example, append bones 99 and 100 and change the reverse unmapped list from 81 to 83 entries. Keep 18 ragdoll bones and 18 simple pairs in each direction. HKX3 derives XML array counts from their contents. If `referencePose` has a `wcomponents` attribute, retain its prefix and append the two format-appropriate W lanes per new transform, `0 0` for an ordinary new pose. [HKX3 XML rules](../README.md#xml-reader-and-writer) · [Pose W-lane layout](../HKX3/HKX/Internal/XMLMatrixWLayout.cs)

This example appends a parent and child to an armature-only skeleton, using its first bone as the starting parent.

```csharp
using System.Numerics;
using HKX3;

var model = SkeletonModel.ReadSkeleton("input.hkx");
var armature = model.Armature;
var pose = new BoneTransform(Vector3.Zero, Quaternion.Identity, Vector3.One);
model.Commit();
try
{
    var parent = armature.AppendBone(new BoneDefinition("Helper", armature.Bones[0], pose, false)).Bone;
    armature.AppendBone(new BoneDefinition("HelperEnd", parent, pose, false));
    model.Commit();
}
catch
{
    model.Restore();
    throw;
}
```

### Edit named colliders and collision shapes

Adding a named collider creates a system-only body using the stock fixed-body profile and the supplied model-space placement and body-local shape. Name and placement changes keep its handle and shape link. A placement edit updates the stored body transform, coherent swept state, and linked transform metadata. Assigning an existing shape explicitly can create shared shape references, so report all affected collider views. Removing a collider updates its system membership and associated metadata. Reject a removal that would leave any retained HKX reference dangling, and report known external name references for the editor to resolve.

1. Resolve the body from a named collider handle or through the ragdoll collider's body association. The editable geometry starts at `hkpRigidBody.collidable.shape`. Editing a shared shape definition affects all users. A body-specific replacement redirects that body's collidable and its associated `hkpShapeInfo.shape` where present. A change to one compound child may require copying its parent path when that path is shared. A physics system referencing the same rigid body observes the same replacement. [Shape pointer](../HKX3/HKX/Internal/Models/hkpCdBody.cs) · [Shape metadata](../HKX3/HKX/Internal/Models/hkpShapeInfo.cs)
2. Use a builder for the concrete shape class. For a capsule, convert the local metre values to HKX GU for `hkpConvexShape.radius` and both `hkpCapsuleShape.vertexA` and `vertexB` XYZ values. The verified Skyrim capsule encoding also repeats the encoded radius in both vertex W lanes. A sphere uses the inherited radius and a box uses `halfExtents` and its radius. For a transformed child, pass replacement geometry in the child’s local frame. Its wrapper supplies the child placement. A convex hull edit requires its vertex packing and count, planes, bounds, and applicable connectivity to be rebuilt together. A list edit maintains child transforms and filters, ordering and shape keys, bounds, and enabled-child fields. Editing MOPP geometry requires a matching regenerated tree and code. Other shape graphs remain valid backing data and require a supported builder before a geometry edit. [Capsule fields](../HKX3/HKX/Internal/Models/hkpCapsuleShape.cs) · [Convex fields](../HKX3/HKX/Internal/Models/hkpConvexVerticesShape.cs) · [List fields](../HKX3/HKX/Internal/Models/hkpListShape.cs) · [MOPP wrapper](../HKX3/HKX/Internal/Models/hkpMoppBvTreeShape.cs)
3. Refresh shape-dependent stored metadata. Rebuild any relevant `hkpShapeInfo` shape or child records and the owning body's `motionState.objectRadius` when geometry or local COM changes. In the human capsule fixture the latter is the norm of the furthest per-axis AABB extents measured from the local COM. Apply the target's supported rule for `collidable.allowedPenetrationDepth` and any shape-derived motion fields. Use the original value when it is an explicitly authored override under that rule. Invalidate affected contact snapshots where present. Collision agents and broad-phase state belong to the [planned preview world](#nif-free-preview-and-generated-skyrim-nif). [Motion state](../HKX3/HKX/Internal/Models/hkMotionState.cs) · [Stored contacts](../HKX3/HKX/Internal/Models/hkpPhysicsSystemWithContacts.cs) · [Havok shape-replacement contract](https://github.com/nitaigao/engine-showcase/blob/master/etc/vendor/havok/Source/Physics/Dynamics/Entity/hkpRigidBody.h#L396-L415)
4. Preserve authored mass, COM, and inertia by default. If the request asks for a mass-property refit, use a validated integration for the new geometry with a specified mass or density. Set local COM and inverse inertia and mass together, update dependent swept COM data, and check the inertia representation of the selected motion type. A geometry edit changes shape placement in its local frame. A body-frame or joint change is a separate edit. [Havok mass and COM API](https://github.com/nitaigao/engine-showcase/blob/master/etc/vendor/havok/Source/Physics/Dynamics/Entity/hkpRigidBody.h#L47-L91)

### Edit ragdoll physics data

Apply public patches to their owning model records. The HKX fields below are updated when `Commit` or `WriteSkeleton` synchronizes the model.

| Requested edit | HKX fields and dependent work |
| --- | --- |
| Material response | Set the body's `hkpEntity.material` fields such as friction, restitution, response type, and rolling friction multiplier where supported. Drop affected stored contacts. A preview world would recompute them. |
| Mass, inertia, or COM | Encode the authored mass and inertia via `motion.inertiaAndMassInv`. Write the body-local COM into `motion.motionState.sweptTransform.centerOfMassLocal` and regenerate affected swept COM positions from the stored body pose. The COM edit can leave the body origin, collider placement, and joint frames fixed. Treat fixed, keyframed, and saved dynamic motion as distinct cases. If the operation targets a saved dynamic state, update the corresponding `savedMotion` record explicitly. Zero inverse values have motion-type meaning and are never inverted blindly. |
| Damping, gravity, motion type, or quality | Use `hkMotionState.linearDamping` and `angularDamping`, `hkpMotion.gravityFactor` and `type`, and `collidable.broadPhaseHandle` quality. A motion-type transition requires a consistent live and saved motion representation, inverse mass/inertia, and quality values. Reject the transition if the representation cannot be constructed or validated. |
| Collision filter | Update the appropriate collidable's `broadPhaseHandle.collisionFilterInfo` using the HKX preview filter schema and refresh affected contacts. The NIF projection derives its layer, group, and part flags using its Bethesda filter profile. The vanilla human HKX and NIF packed fields differ. [SE/AE filter tables](https://github.com/CharmedBaryon/CommonLibSSE-NG/blob/main/include/RE/B/bhkCollisionFilter.h#L31-L41) |
| Joint frames, limits, or friction | Update the selected `hkpConstraintData.atoms`, including each endpoint's local transform where needed. Each referring `hkpConstraintInstance` keeps its ordered `entities[0..1]` and its definition link. Ragdoll joints have separate twist, cone, and plane limit atoms. Limited hinges have a hinge limit atom. Validate pivots, axes, ranges, and the stored reference angle. [Ragdoll joint atoms](../HKX3/HKX/Internal/Models/hkpRagdollConstraintDataAtoms.cs) · [Hinge atoms](../HKX3/HKX/Internal/Models/hkpLimitedHingeConstraintDataAtoms.cs) |
| Motor definition or link | Edit the standalone `hkpConstraintMotor` for a parameter change. For an explicit assignment, update the nullable hinge `atoms.angMotor.motor` pointer, a selected `atoms.ragdollMotors.motors` pointer, or the prismatic motor link. Keep the assigned motor and the constraint definition as independent objects. [Hinge motor pointer](../HKX3/HKX/Internal/Models/hkpAngMotorConstraintAtom.cs) · [Ragdoll motor pointers](../HKX3/HKX/Internal/Models/hkpRagdollMotorConstraintAtom.cs) |

To edit both definitions of a matched joint, call `EditJointPhysics` separately for each definition. Each definition keeps its current motor links unless the caller explicitly changes them. If two instances already reference the same definition, one patch applies to both. [Constraint instance](../HKX3/HKX/Internal/Models/hkpConstraintInstance.cs) · [Physics system](../HKX3/HKX/Internal/Models/hkpPhysicsSystem.cs)

## Planned changes

### UUID implementation plan

The owning HKX object model automatically assigns a unique UUID to each newly authored HKX object at creation. The model applies this rule to every new inline or standalone record, including those created indirectly by public API operations. The pending HKX bone created by `AppendBone` already has its UUID when the public handle is returned. `Commit` and `WriteSkeleton` reuse that UUID in the staged graph. A staged copy of a surviving record preserves its UUID, and a clone representing a new logical record receives a fresh UUID. Each inline occurrence is a distinct HKX object, including identical-content siblings and copied compound child slots.

Public handles for individual HKX records expose the backing UUID as a read-only value. Aggregate views use the UUIDs of the underlying records they expose. The model provides the serialized root UUID and a read-only inventory of all current HKX object identities, including private and disconnected records and pending creations. When a standalone skeleton is the root, the armature and the root report the same UUID. Public access resolves existing model IDs. Retired handles cannot be used to access model records. A UUID value already passed to a caller remains a detached value with model-local meaning.

**Planned public identity access**

| Owner | Signature | Contract |
| --- | --- | --- |
| `SkeletonModel` | `public string RootObjectId { get; }` · `public IReadOnlyList<HkxObjectIdentity> GetObjectIdentities()` (planned) | Return the root's UUID and detached, read-only identity values for all HKX objects in the current model. |
| Single-record handles such as `Bone`, `RigidBody`, `Shape`, and `ConstraintMotor` | `public string ObjectId { get; }` (planned) | Return the backing record's `urn:uuid:` value from the model, including immediately after public creation. |

1. **Establish the model identity invariant at creation and import.** Use the HKX object model's registry to make UUID assignment automatic on every creation path, beginning with the pending `hkaBone` created by `AppendBone`. Audit companion creation, named colliders and resources, shape creation and occurrence copies, constraint copying, motor creation, and their inline records. Assign IDs for additional inline occurrences when the model creates them. Verify that new objects already have UUIDs before any public identity lookup, commit, or serialization. Validate unique assigned UUIDs on binary and XML reads before exposing the model. Cover missing, valid, and stale binary sidecars and legacy anonymous inline XML.
2. **Expose read-only identities from the same model.** Add the proposed root, record, and inventory APIs using the existing `HkxObjectIdentity` value format. Verify retrieval before save, immediately after creation, and after commit, failed save, or restore. Test that shared references and a direct-root armature report the same backing UUID, and that distinct inline objects with identical fields report different UUIDs. [Identity values](../HKX3/HKX/PhysicsCompanionState.cs)
3. **Support binary-only saves and optional sidecar publication.** Use preassigned UUIDs in XML. When a binary sidecar is requested, use `Util.WriteStagedHKX` for the pair. In binary-only mode, leave any destination sidecar untouched. Replace the current test that expects a changed binary save to fail against an old sidecar. Test both modes with missing, stale, malformed, and valid destination sidecars, including a valid sidecar for identical HKX bytes with UUIDs that differ from the model's. Reopen XML and paired outputs and compare every emitted UUID to the pre-save model. Reopen a binary-only output at a path with no sidecar and verify fresh, model-unique UUIDs. Exercise failures and retry before checkpoint advancement in both modes. [Staged writer](../HKX3/HKX/Util.cs) · [Original save test](../HKX3.Tests/SkeletonModelTests.cs)
4. **Verify edits and remove collateral UUID changes.** Reset existing inline bounding-volume cache fields in place so a shape edit retains the cache UUID. Run isolated friction and motor scalar edits and compare whole XML and binary output against independently patched baselines. For edits with derived changes, enumerate the exact affected fields or explicitly retired records. Check the complete UUID mapping and reference targets before and after save. For size-changing edits, compare surviving object IDs and values across relocated records. For a scalar edit to an inline object at a stable location, verify that its fingerprint can change while the parent fingerprint stays stable. [Cache refresh](../HKX3/HKX/Internal/SkeletonColliderEdits.cs) · [Fingerprint rules](hkx3-requirements.md#object-digest-inputs)

### Editing either reference pose

The proposed coupled API extends the current `LocalOnly` edit with mapper refitting, pose propagation, and a ragdoll-specific entry point.

| Owner | Signature | Contract |
| --- | --- | --- |
| `Armature` | `public SkeletonEditResult SetReferencePose(AnimationReferencePoseEdit edit, ReferencePosePropagation propagation, RagdollPoseOptions? physics = null)` | Apply one animation bone's parent-local edit and perform the chosen mapper update. Require physical options when moving the ragdoll's reference frames. |
| `Ragdoll` | `public SkeletonEditResult SetReferencePose(RagdollReferencePoseEdit edit, ReferencePosePropagation propagation, RagdollPoseOptions physics)` | Apply one ragdoll bone's parent-local edit and the selected body and joint policy, then update the armature or refit the maps. |

```csharp
public readonly record struct RagdollReferencePoseEdit(RagdollBone Bone, BoneTransform ParentFromBone);
public enum RagdollBodyPlacement { MoveWithBones, KeepBodyPlacement, RebaseBodyFrames }
public sealed record RagdollPoseOptions(RagdollBodyPlacement Placement);
```

The proposed editing API distinguishes **moving the same anatomy in both rigs** from **refitting the relationship between the two existing rigs**. Take a snapshot of both reference poses and mapper records at the start. Compose all affected model transforms, including descendants of an edited parent whose local records have no edits. Recompute destination parent-local values in parent-first order. Leave an undriven destination bone's old local transform in place under the vanilla local policy. A profile that retains the old model-space pose for unmapped bones reconstructs their locals from that model target. [Havok pose mapping interface](https://github.com/nitaigao/engine-showcase/blob/master/etc/vendor/havok/Source/Animation/Animation/Mapper/hkaSkeletonMapper.h#L41-L52)

```text
A = modelFromSourceBone
B = modelFromDestinationBone
C = aFromBTransform = inverse(A) × B

Propagate with the existing offset:  B_new = A_new × C
Refit using the two new frames:      C_new = inverse(A_new) × B_new
Store a local pose:                 L_new = inverse(parentModel_new) × model_new
```

- **Animation → ragdoll.** Apply the edited animation local transform and evaluate its model-space effects. For coupled propagation, use the forward relationships to place the corresponding ragdoll frames and write the affected ragdoll locals. Apply the selected physical relocation policy below. A change confined to an unmapped leaf of the armature has no mapped ragdoll target. For a mapper refit, keep the ragdoll pose and bodies in place and recompute the affected offsets in each direction against the new animation frames.
- **Ragdoll → animation.** Apply the edited ragdoll local transform and evaluate its model-space effects. For coupled propagation, use the reverse relationships to place the corresponding animation frames. This updates the mapped animation COM for a human COM edit. The animation root is its own unmapped destination. Apply physical relocation to match the edited ragdoll unless the operation is intentionally keeping the physical bodies fixed. For a mapper refit, hold the animation pose fixed and recompute affected offsets in both directions against the new ragdoll frames.
- **Correspondence and limits.** Use the real source and destination for each record. During propagation retain stored directional offsets that still express the new reference relationship within tolerance. Refit an affected simple mapping using its ordered endpoints. For a chain record, use start A and start B for the start offset, and end A and end B for the end offset. This end-to-end convention was verified against the authored dragon and gargoyle files. Preserve separate simple and chain records and the order of both skeletons. Validate the effects on the opposite direction and reject conflicting target placements or a propagation that needs an unsupported solve for a chain interior. A chain may have fewer physical bones than animation bones, so independent editing of its interior requires a pose policy beyond two endpoint offsets. Preserve translation-lock flags, mapping type, and extracted-motion metadata. [Simple mapping](../HKX3/HKX/Internal/Models/hkaSkeletonMapperDataSimpleMapping.cs) · [Chain records](../HKX3/HKX/Internal/Models/hkaSkeletonMapperDataChainMapping.cs)

For example, moving the vanilla animation COM up about 0.028575 m moves the coupled ragdoll COM from about 0.916268 m to 0.944843 m while maintaining the forward offset near −0.068302 m. Editing the ragdoll COM by the same amount and propagating with the reverse mapper puts the animation COM near 1.013145 m. If only the animation COM moves, preserve the ragdoll COM at 0.916268 m and refit the offset to about −0.096877 m. These are model-space examples. Write each new pose back in its own hierarchy's parent frame.

#### Keeping physics coherent after a ragdoll pose edit

Let `R` be the model-from-ragdoll-bone reference and `P` the saved model-from-body transform, in the same length units. Capture `K = inverse(R_old) × P_old` for each affected body before editing. The common vanilla case has `K` near identity. A NIF-free preview can apply `K` when setting a body target from a bone, and its inverse when recovering the bone pose from a simulated body.

| Physical intent | Fields and rules |
| --- | --- |
| `MoveWithBones` | Use `P_new = R_new × K`. Keep body-local shape points, COM, and mass properties. Write `motionState.transform`, sweep rotations, and world COMs coherently, and synchronize any associated `hkpShapeInfo.transform` that records the body placement. Initialize moved bodies at rest. Both sweep poses start at the same transform, and swept COM XYZ is the body transform applied to `centerOfMassLocal`. Initialize timing lanes, delta angles, and deactivation state using the target motion codec. |
| `KeepBodyPlacement` | Keep the body frames and body-local physics fields. Derive the new `K` from the edited ragdoll pose and the retained body transform. This is a frame or mapping calibration. Report when the export profile cannot represent the resulting bone-to-body relationship. |
| `RebaseBodyFrames` | Use `P_new = R_new × K` for the new body frame and preserve model-space collider placement. Transform local geometry, local COM, and each local joint frame by `inverse(P_new) × P_old`. Rotate the inertia tensor about the same COM into the new axes. Require a supported shape builder and an inertia representation that can encode the transformed tensor. Where users of a shared shape or constraint definition require different local values, require explicit reassignment before rebasing. Update the stored rest motion and shape metadata to the new frame. |

For each moved body, visit **all** constraints that reference it, including separate physics-system instances. With retained body-local anchors, test whether both transformed pivots still meet at the same model-space joint. If the pose change needs new anchors, choose a common model-space pivot and intended endpoint axes. Convert each to its planned endpoint's local frame with `inverse(P_endpoint_new) × modelFromJointEndpoint`. The two frames can intentionally have different orientations. Stage each set of endpoint-local frames through a separate `EditJointPhysics` call, including any explicitly paired variant that needs matching geometry. Keep each variant's motor policy. These anchors are authored for the intended pose, so their model-space pivots can differ while the edits are pending. Check both pivots and the relative angle against the limits for the new pose and validate the synchronized candidate at `Commit` or `WriteSkeleton`. [Swept state](../HKX3/HKX/Internal/Models/hkSweptTransform.cs) · [Joint transform fields](../HKX3/HKX/Internal/Models/hkpSetLocalTransformsConstraintAtom.cs)

Rigid-body placement uses rigid transforms. If composed animation transforms introduce scale or shear that the physics or NIF target cannot represent, report the affected bones and use a separate supported bake of geometry, anchors, and mass properties. An animation reference-pose change can also affect neutral skinning or clips whose local samples assumed the old parent frames. Regenerate mesh bind transforms when retaining the existing neutral mesh geometry, and retarget or rebake affected clip tracks when their intended motion must survive the change.

### NIF-free preview and generated Skyrim NIF

A simulation adapter and Skyrim NIF exporter are proposed consumers of the typed model.

| Owner | Signature | Contract |
| --- | --- | --- |
| `RagdollPreview` | `public static RagdollPreviewInput BuildInput(Armature armature, PhysicsPreviewOptions options, ReadOnlyMemory<byte>? animationHkx = null)` | Build detached input from the manipulation model in public API units. Decode any supplied clip and resolve its binding. The simulation backend translates degree values to radians. |
| `SkyrimNifExporter` | `public static NifExportResult Build(Armature armature, SkyrimNifExportOptions options, ReadOnlyMemory<byte>? template = null)` | Generate and validate the NIF projection in memory. Return the serialized NIF and diagnostics. The exporter lives at the NIF integration boundary. |

`PhysicsPreviewOptions` selects the joint variant, the named colliders to include, the preview filter, and detached world overrides. `SkyrimNifExportOptions` selects the target body's wrapper and filter profile and supplies Bethesda-only metadata where needed. The NIF template parameter provides optional scene structure and metadata for the target profile. Shared shape, body, and joint values come from the selected manipulation revision.

**Preview.** Resolve the manipulation model's armature, both mappers, and one selected physics graph into detached simulation input. Use the ragdoll bodies and the selected constraint variant. Include the named colliders selected in the preview options. Insert a shared body once and choose one definition per joint. Read any selected stored world settings through the private packfile adapter and apply preview gravity, collision tolerance, and solver overrides only to the detached input. The input uses API metres and physical units. The solver adapter converts angles and angular rates to radians and rad/s. Test from rest and from a sampled clip, including animation → ragdoll targets, release to dynamics, and ragdoll → animation readback. A separate simulation and pose-mapping backend implements the preview contract. [Physics data model](../HKX3/HKX/Internal/Models/hkpPhysicsData.cs)

**Skyrim output.** Generate the NIF node hierarchy from the animation reference pose, then project collision and constraint data from the HKX ragdoll and `boneToRigidBodyMap`. Resolve each collision attachment to its explicit animation node. A matched wrapper convention determines where its authored body pose is stored and which frame the game uses when driving and extracting physics. The vanilla plain-body profile has two placement conventions. Its saved NIF body position and rotation come from the target animation node's composed bind frame. Its capsule and joint-local payloads use the same body-local basis as the HKX data after scaling. Keep that basis when projecting the local geometry, COM, inertia tensor, and anchors. A deliberate simulation body-frame change re-expresses all four together. A `bhkRigidBodyT` local offset uses a separate convention. Verify the frames through the runtime handoff before supporting such offsets. [Body and shape NIF reference](pynifly-skyrim-se-nif-implementation-reference.md#object-attachment-rigid-bodies-and-constraints) · [VR rigid-body offset hooks](https://github.com/adamhynek/activeragdoll/blob/master/src/RE/havok.cpp#L311-L328)

Generate the corresponding `NiNode`, blend collision object, rigid body, concrete shape, and joint records using a supported target profile. For a uniform capsule, convert both endpoint positions and write the converted radius to the inherited radius field and to `bhkCapsuleShape.radius1` and `radius2`. Convert body tensor and mass into the NIF body representation, and convert the ordered local frames to the equivalent hinge or ragdoll descriptor. Keep the body-to-joint association in each file's ordering. The documented GOG/AE attachment code finds NIF bodies by name and replaces joints using indexed slots. The sampled vanilla assets can use different nonroot body orders in HKX and NIF. [GOG/AE attachment trace](https://github.com/bryantmh/tes4skyrim/blob/master/docs/commentary/asset_convert_creature.md#L1789-L1820) · [NIF shape and rigid-body layouts](pynifly-skyrim-se-nif-implementation-reference.md#collision-buffer-formats)

Use the generation profile, or an optional NIF template, for Bethesda-only details such as wrapper flags and gains, material IDs, layer and part encodings, and extra scene nodes. When producing a pair, take shared authored values and the synchronized HKX candidate from the same manipulation revision. A user who wants an existing NIF parameter to become a starting value can deliberately import it into the manipulation model and save it to HKX. A failed or unsupported projection leaves the edit available for preview and marks the current NIF output stale. Publish generated files only after validating their references, units, and supported semantics. Skin weights, behavior graphs, and animation clips are external inputs with their own edit and validation paths.

**Editor validation.** Validate the candidate NIF against the HKX as a separate Skyrim output step. Under the selected runtime profile, check the target node matches, root body, joint slots, and ordered endpoints after applying the runtime's traversal and matching rules. Validate named colliders against the profile's named consumers and wrapper conventions, including consumer references affected by a rename. Report mismatches against the HKX/NIF pair. This check belongs to NIF compatibility and publication.

## Verification

### Automated coverage for the current API

| Area | Regression coverage |
| --- | --- |
| Supported file profile and publication | Tests read XML and binary by content, write both encodings, reject invalid parents and unrelated payloads, and check destination preservation and retry on failure. The binary save regression exercises the current destination-sidecar validation. [Skeleton model tests](../HKX3.Tests/SkeletonModelTests.cs) |
| Bone edits, lifetime, and checkpoints | Tests exercise append order, untouched source records, metre conversion, local pose edits, weak handle lifetime, checkpoint advancement, restore after a failed edit, and recovery from a failed layout restoration. [Armature tests](../HKX3.Tests/ArmatureTests.cs) |
| Mappers and companion ownership | Tests exercise both mapper directions, a reverse unmapped-list append, malformed or ambiguous links, shared body and shape references, independent joint definitions, and companion creation and restore. Authored companion snapshots cover shared and inline identities across both encodings. [Ragdoll tests](../HKX3.Tests/RagdollTests.cs) · [Companion tests](../HKX3.Tests/RagdollCompanionTests.cs) |
| Physics inspection and edits | Tests exercise native reads, primitive occurrence and density refits, body material and motion patches, ordered constraint chains, and native motor edits and link scope. [Shape tests](../HKX3.Tests/RagdollShapeTests.cs) · [Body tests](../HKX3.Tests/RagdollBodyPhysicsTests.cs) · [Constraint tests](../HKX3.Tests/RagdollConstraintDataTests.cs) · [Motor tests](../HKX3.Tests/RagdollMotorTests.cs) |
| Binary layout fidelity | Tests exercise regenerated fixups and rejection when an edited array leaves an original empty-array fixup that the writer cannot restore. [Fixup order tests](../HKX3.Tests/PackFileFixupOrderTests.cs) · [Fixup fidelity tests](../HKX3.Tests/PackFileFixupFidelityTests.cs) |

### Planned acceptance checks

| Area | Expected result |
| --- | --- |
| UUIDs and publication | Capture the model's UUIDs before save, including a newly appended bone. Reopen the XML output and the HKX with its new sidecar. Match the persisted IDs to that inventory. Verify that binary-only saves leave adjacent sidecars untouched and retain UUIDs in the open model. Verify sharing, independent definitions, and exact field scope for isolated edits. Check that publication failure preserves the previous output, checkpoint, and pending UUIDs. [UUID plan](#uuid-implementation-plan) |
| Appended bones and consumers | Confirm the original animation names, UUIDs, parents, poses, and indices are an exact prefix in both encodings. The three bone arrays agree in size. The reverse unmapped list adds each intended helper once, and the mapper pointers and original physics graph resolve. Check the treatment of original layout records. Use an old clip and a clip with helper tracks to verify their bindings. |
| Pose propagation in both directions | Check parent-local reconstruction, both simple-map residuals, matched chain endpoints, body attachment offsets, and both endpoint pivots expressed in a common space. The reference pose lies within the intended joint limits. A one-sided refit keeps the other rig fixed. |
| Standalone preview | Check capsule dimensions, joint pivots, mass, inverse inertia, and a 90° angle entering the metric solver as `π / 2` against a known fixture. Check starting conditions and joint selection after edits that change bounds or invalidate contacts. Simulate the edited graph without a NIF through driven pose, free dynamics, and mapping back to the armature. |
| Generated NIF | Check that 1 m projects to 69.99125 GU in scene translations and 1 m in NIF physics records, and that 90° writes `π / 2` to ordinary joint angle fields. Reopen and compare the node transforms, body geometry and mass parameters, and ordered joint endpoints in common frames. Verify body setup, collision, and deformation through animation, ragdoll, and recovery on the intended Skyrim runtime. |

### Serialized fixture evidence

Earlier codec checks used disposable copies or in-memory edits of the existing packfile records. A direct binary-open → edit → save → reopen on the vanilla human HKX kept one new bone at index 99 in all three bone arrays and increased the reverse unmapped list from 81 to 82. A separate direct round trip saved a new standalone motor and two explicitly reassigned hinge links. The other six hinges retained their original motor.

Two appended deformation bones survived an HKX3 binary → XML → binary round trip on the human asset with 101 animation bones, 83 reverse unmapped entries, and the other 322 named objects unchanged by decoded value. A COM capsule radius edit of about 5.715 mm (0.4 GU in storage) round-tripped with all three radius fields and the body radius updated, while preserving mass, inertia, body placement, and the shape-reference aliases. Offline calculations checked the COM example in both propagation directions and in the one-sided refit. Offset and body-frame measurements used the human, dragon, and gargoyle HKXs. The capsule and joint unit comparison used the paired human HKX and NIF. The vanilla binary also verified the metre conversion for the COM capsule, the degree round trip for the left knee limits (about −110° and 0°), and the inverse-inertia conversion for the right hand.
