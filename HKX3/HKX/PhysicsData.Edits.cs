using System;
using System.Linq;

namespace HKX3;

public sealed partial class PhysicsData
{
    /// \brief Creates a companion system with shared bodies and independent motor-free joints.
    public SkeletonEditResult CreateCompanionFromRagdoll() => GetModel().EditPhysics(this, edit =>
    {
        edit.EnsureCompanion();
    });

    /// \brief Creates a named fixed body and attaches its shape, creating the companion if needed.
    public (NamedCollider Collider, SkeletonEditResult Edit) AddNamedCollider(string name, RigidTransform modelFromBody,
        ShapeGeometry geometry) => GetModel().EditPhysics(this, edit =>
    {
        var body = SkeletonColliderEdits.Add(edit.Pack, edit.EnsureCompanion(), name, modelFromBody, geometry);
        edit.Affect(body);
        return body;
    }, static (state, body, result) => (state.GetNamedCollider(body), result));

    /// \brief Changes a named collider's name and linked authored labels.
    public SkeletonEditResult RenameNamedCollider(NamedCollider collider, string name) => GetModel().EditPhysics(this, edit =>
    {
        var body = ResolveNamed(edit, collider);
        SkeletonColliderEdits.Rename(edit.Pack, edit.RequireCompanion(), body, name);
        edit.Affect(body);
        edit.ReviewNamedConsumers = true;
    });

    /// \brief Changes a named collider's body placement and dependent metadata.
    public SkeletonEditResult SetNamedColliderPlacement(NamedCollider collider, RigidTransform modelFromBody) =>
        GetModel().EditPhysics(this, edit =>
        {
            var body = ResolveNamed(edit, collider);
            SkeletonColliderEdits.Place(edit.Pack, body, modelFromBody);
            edit.Affect(body);
        });

    /// \brief Removes a named collider after checking retained references.
    public SkeletonEditResult RemoveNamedCollider(NamedCollider collider) => GetModel().EditPhysics(this, edit =>
    {
        var body = ResolveNamed(edit, collider);
        SkeletonColliderEdits.Remove(edit.Pack, edit.RequireCompanion(), body);
        edit.Remove(body);
        edit.ReviewNamedConsumers = true;
    });

    /// \brief Assigns an existing shape to a collider in the same model.
    public SkeletonEditResult SetCollisionShapeLink(Collider collider, Shape shape) => GetModel().EditPhysics(this, edit =>
    {
        var body = edit.Resolve(edit.Current.GetNative(collider));
        var definition = edit.Resolve(edit.Current.GetNative(shape));
        edit.Affect(SkeletonColliderEdits.SetShapeLink(edit.Pack, body, definition));
    });

    /// \brief Edits the selected shape occurrence or shared definition.
    public SkeletonEditResult SetCollisionShape(ShapeLocation target, ShapeGeometry geometry, ShapeEditOptions options)
    {
        ArgumentNullException.ThrowIfNull(target.ChildPath);
        var path = target.ChildPath.ToArray();
        return GetModel().EditPhysics(this, edit =>
        {
            var body = edit.Resolve(edit.Current.GetNative(target.Collider));
            edit.Affect(SkeletonColliderEdits.SetShape(edit.Pack, body, path, geometry, options));
        });
    }

    /// \brief Applies one patch to a body and refreshes its dependent stored state.
    public SkeletonEditResult EditBodyPhysics(BodyPhysicsEdit edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        return GetModel().EditPhysics(this, context =>
        {
            var body = context.Resolve(context.Current.GetNative(edit.Body));
            SkeletonPhysicsEdits.EditBody(body, edit);
            if (edit.CenterOfMassMetres is not null)
                SkeletonColliderEdits.RefreshBodyShape(context.Pack, body, SkeletonPhysicsEdits.GetEditedMotion(body, edit.Motion));
            else if (edit.Material is not null || edit.Motion is not null || edit.Filter is not null
                || edit.MassKilograms.HasValue || edit.InertiaAtCenterOfMass.HasValue)
                SkeletonColliderEdits.InvalidateContacts(context.Pack, body);
            context.Affect(body);
        });
    }

    /// \brief Applies one patch to an explicit joint definition.
    public SkeletonEditResult EditJointPhysics(JointPhysicsEdit edit) => EditJointPhysics(edit, preserveUnchangedComponents: false);

    /// \brief Applies a patch assembled from the decoded baseline while preserving untouched native components.
    internal SkeletonEditResult EditJointPhysics(JointPhysicsEdit edit, bool preserveUnchangedComponents)
    {
        ArgumentNullException.ThrowIfNull(edit);
        return GetModel().EditPhysics(this, context =>
        {
            var definition = context.Resolve(context.Current.GetNative(edit.Definition));
            SkeletonPhysicsEdits.EditJoint(definition, edit, preserveUnchangedComponents);
            context.Affect(definition);
        });
    }

    /// \brief Copies a constraint definition and links it to the selected joint in the same edit.
    public (Constraint Definition, SkeletonEditResult Edit) CopyConstraintAndSetLink(Constraint source, ConstraintInstance joint) =>
        GetModel().EditPhysics(this, edit =>
        {
            var definition = edit.Resolve(edit.Current.GetNative(source));
            var instance = edit.Resolve(edit.Current.GetNative(joint));
            edit.Affect(instance);
            return SkeletonPhysicsEdits.CopyConstraintAndSetLink(definition, instance);
        }, static (state, definition, result) => (state.GetConstraint(definition), result));

    /// \brief Assigns an existing constraint definition to a joint with compatible ordered endpoints.
    public SkeletonEditResult SetConstraintDefinitionLink(ConstraintDefinitionLinkEdit edit) => GetModel().EditPhysics(this, context =>
    {
        var instance = context.Resolve(context.Current.GetNative(edit.Joint));
        var definition = context.Resolve(context.Current.GetNative(edit.Definition));
        SkeletonPhysicsEdits.SetConstraintDefinitionLink(instance, definition);
        context.Affect(instance);
    });

    /// \brief Creates a motor and links it to the selected slot in the same edit.
    public (ConstraintMotor Motor, SkeletonEditResult Edit) CreateMotorAndSetLink(ConstraintMotorDefinition definition, MotorSlot slot) =>
        GetModel().EditPhysics(this, edit =>
        {
            var joint = edit.Resolve(edit.Current.GetNative(slot.Constraint));
            var motor = SkeletonPhysicsEdits.CreateMotorAndSetLink(definition, joint, slot.Index);
            edit.Affect(joint);
            return motor;
        }, static (state, motor, result) => (state.GetMotor(motor), result));

    /// \brief Edits an authored motor definition and reports the public slots and joint instances using it.
    public SkeletonEditResult EditMotor(ConstraintMotor motor, ConstraintMotorPatch patch) => GetModel().EditPhysics(this, edit =>
    {
        var definition = edit.Resolve(edit.Current.GetNative(motor));
        if (patch is PositionConstraintMotorPatch)
            PhysicsDataState.RequireAngularMotor(edit.Pack, definition);
        SkeletonPhysicsEdits.EditMotor(definition, patch);
        edit.Affect(definition);
    });

    /// \brief Sets or clears a motor link on an existing joint definition.
    public SkeletonEditResult SetMotorLink(MotorLinkEdit edit) => GetModel().EditPhysics(this, context =>
    {
        var definition = context.Resolve(context.Current.GetNative(edit.Slot.Constraint));
        var motor = edit.Motor is { } handle ? context.Resolve(context.Current.GetNative(handle)) : null;
        SkeletonPhysicsEdits.SetMotorLink(definition, edit.Slot.Index, motor);
        context.Affect(definition);
    });

    private static hkpRigidBody ResolveNamed(PhysicsEditContext edit, NamedCollider collider)
    {
        ArgumentNullException.ThrowIfNull(collider);
        if (!ReferenceEquals(edit.Current.GetNamedCollider(collider.Handle), collider))
            throw new InvalidOperationException("The named collider is no longer available in this model.");
        return edit.Resolve(edit.Current.GetNative(collider.Handle));
    }
}
