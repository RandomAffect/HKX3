using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

public partial class RagdollTests
{
    [TestMethod]
    [DataRow(".hkx")]
    [DataRow(".xml")]
    public void ShapeGeometryInspectsAuthoredWrappersHullListAndMopp(string extension) => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var hull = new hkpConvexVerticesShape
        {
            m_numVertices = 5,
            m_rotatedVertices =
            [
                new() { m_x = new(0, 1, 0, 0), m_y = new(0, 0, 2, 0), m_z = new(0, 0, 0, 3) },
                new() { m_x = new(4, 1000, 1000, 1000), m_y = new(5, 1000, 1000, 1000), m_z = new(6, 1000, 1000, 1000) }
            ],
            m_aabbCenter = new(GameUnitsPerMetre, 0, 0, 900),
            m_aabbHalfExtents = new(0, 2 * GameUnitsPerMetre, 0, 901),
            m_radius = GameUnitsPerMetre / 2,
            m_planeEquations = [new(0, 1, 0, -2 * GameUnitsPerMetre)],
            m_connectivity = new() { m_vertexIndices = [0, 2, 3], m_numVerticesPerFace = [3] }
        };
        var rotateThenTranslate = Matrix4x4.CreateRotationZ(MathF.PI / 2);
        rotateThenTranslate.Translation = new(2 * GameUnitsPerMetre, 0, 0);
        var convexTransform = new hkpConvexTransformShape
        {
            m_transform = rotateThenTranslate,
            m_childShape = new() { m_childShape = hull }
        };
        var translation = new hkpConvexTranslateShape
        {
            m_translation = new(0, 3 * GameUnitsPerMetre, 0, 123),
            m_childShape = new() { m_childShape = convexTransform }
        };
        var rigidTransform = new hkpTransformShape
        {
            m_transform = Matrix4x4.Identity,
            m_rotation = Quaternion.Identity,
            m_childShape = new() { m_childShape = hull }
        };
        var list = new hkpListShape
        {
            m_childInfo =
            [
                new() { m_shape = translation }, new() { m_shape = translation },
                new() { m_collisionFilterInfo = 17 }, new() { m_shape = rigidTransform, m_collisionFilterInfo = 27 }
            ],
            m_numDisabledChildren = 1,
            m_aabbHalfExtents = new(GameUnitsPerMetre)
        };
        list.m_enabledChildren.Storage[0] = 0b1011;
        var tree = new hkpMoppBvTreeShape
        {
            m_child = new() { m_childShape = list },
            m_code = new() { m_info = new() { m_offset = new(7, 8, 9, 10) }, m_data = [1, 21, 255], m_buildType = 1 }
        };
        fixture.Rig.m_rigidBodies[0]!.m_collidable.m_shape = tree;
        fixture.Rig.m_rigidBodies[2]!.m_collidable.m_shape = list;
        string source = Path.Combine(directory, "shape-source" + extension);
        var pack = new PackFile(HKXHeader.SkyrimSE(), fixture.Root, []);
        WriteInitialShapeFixture(source, pack);
        var model = SkeletonModel.ReadSkeleton(source, out var opened, out _);
        AssertGeometry(model);
        AssertInlineSlots(opened);

        string destination = Path.Combine(directory, "shape-copy" + extension);
        if (extension == ".hkx")
            File.Copy(source + ".ids.json", destination + ".ids.json");
        SkeletonModel.WriteSkeleton(destination, model);
        var reread = SkeletonModel.ReadSkeleton(destination, out var saved, out _);
        AssertGeometry(reread);
        AssertInlineSlots(saved);
        string[] openedSlotIds = NativeList(opened).m_childInfo.Select(opened.GetObjectId).ToArray();
        string[] savedSlotIds = NativeList(saved).m_childInfo.Select(saved.GetObjectId).ToArray();
        CollectionAssert.AreEqual(openedSlotIds, savedSlotIds);

        static hkpListShape NativeList(PackFile pack) => pack.SortedObjects.OfType<hkpListShape>().Single();

        static void AssertInlineSlots(PackFile pack)
        {
            var slots = NativeList(pack).m_childInfo;
            Assert.AreNotSame(slots[0], slots[1]);
            Assert.AreEqual(slots[0], slots[1]);
            Assert.AreNotEqual(pack.GetObjectId(slots[0]), pack.GetObjectId(slots[1]));
            Assert.AreSame(slots[0].m_shape, slots[1].m_shape);
        }

        static void AssertGeometry(SkeletonModel model)
        {
            var colliders = model.Armature.Ragdoll!.PhysicsData.RagdollColliders.Select(view => view.AsCollider()).ToArray();
            var tree = (MoppTreeGeometry)colliders[0].Shape!.GetGeometry();
            Assert.AreSame(colliders[2].Shape, tree.Collection);
            CollectionAssert.AreEqual(new byte[] { 1, 21, 255 }, tree.Code!.Bytes.ToArray());
            Assert.AreEqual((sbyte)1, tree.Code.NativeBuildType);
            Assert.AreEqual(new Vector4(7, 8, 9, 10), tree.Code.NativeOffset);
            var list = (ListShapeGeometry)tree.Collection!.GetGeometry();
            Assert.HasCount(4, list.Slots);
            Assert.AreSame(list.Slots[0].Shape, list.Slots[1].Shape);
            Assert.AreEqual(new ShapeChildSlot(2, null, false, 17), list.Slots[2]);
            Assert.AreEqual(27u, list.Slots[3].CollisionFilterInfo);
            Assert.IsTrue(list.Slots[3].IsEnabled);
            var translation = (TransformedShapeGeometry)list.Slots[0].Shape!.GetGeometry();
            Assert.AreEqual(Vector3.UnitY * 3, translation.ShapeFromChild.TranslationMetres);
            Assert.AreEqual(Quaternion.Identity, translation.ShapeFromChild.Rotation);
            var convex = (TransformedShapeGeometry)translation.Child!.GetGeometry();
            Assert.AreEqual(Vector3.UnitX * 2, convex.ShapeFromChild.TranslationMetres);
            Assert.IsTrue(Vector3.Distance(Vector3.UnitY, Vector3.Transform(Vector3.UnitX, convex.ShapeFromChild.Rotation)) < 1e-6f);
            var rigid = (TransformedShapeGeometry)list.Slots[3].Shape!.GetGeometry();
            Assert.AreSame(convex.Child, rigid.Child);
            var hull = (ConvexHullGeometry)convex.Child!.GetGeometry();
            Assert.HasCount(5, hull.VerticesMetres);
            Assert.IsTrue(Vector3.Distance(new Vector3(4, 5, 6) / GameUnitsPerMetre, hull.VerticesMetres[^1]) < 1e-6f);
            Assert.AreEqual(new ShapePlane(Vector3.UnitY, -2), hull.Planes.Single());
            Assert.AreEqual(new ShapeBounds(Vector3.UnitX, 2 * Vector3.UnitY), hull.LocalBounds);
            Assert.AreEqual(0.5f, hull.ConvexRadiusMetres);
            CollectionAssert.AreEqual(new ushort[] { 0, 2, 3 }, hull.Connectivity!.VertexIndices.ToArray());
        }
    });

    [TestMethod]
    public void MalformedHullCountIsReportedOnlyWhenInspectingGeometry() => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        fixture.Rig.m_rigidBodies[0]!.m_collidable.m_shape = new hkpConvexVerticesShape { m_numVertices = 5, m_rotatedVertices = [new()] };
        var model = OpenRig(directory, fixture);
        var hull = model.Armature.Ragdoll!.PhysicsData.RagdollColliders[0].AsCollider().Shape!;
        var error = Assert.ThrowsExactly<InvalidDataException>(() => hull.GetGeometry());
        StringAssert.Contains(error.Message, "vertex count 5");
        Assert.AreEqual(nameof(hkpConvexVerticesShape), hull.TypeName);
    });

    [TestMethod]
    public void ShapeOccurrenceCopiesSharedCompoundPathAndRefreshesBounds() => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var system = ((hkpPhysicsData)fixture.Root.m_namedVariants[4].m_variant!).m_systems.Single()!;
        var child = new hkpSphereShape { m_radius = 0.5f * GameUnitsPerMetre };
        var list = new hkpListShape
        {
            m_childInfo = [new() { m_shape = child }, new() { m_shape = child, m_collisionFilterInfo = 27 }],
            m_aabbHalfExtents = new Vector4(0.5f * GameUnitsPerMetre)
        };
        fixture.Rig.m_rigidBodies[2]!.m_collidable.m_shape = list;
        var namedBody = CreateBody("Compound", Matrix4x4.Identity);
        namedBody.m_collidable.m_shape = list;
        system.m_rigidBodies = [.. system.m_rigidBodies, namedBody];

        var model = OpenRig(directory, fixture);
        var physics = model.Armature.Ragdoll!.PhysicsData;
        var named = physics.NamedColliders.Single().AsCollider();
        var ragdoll = physics.RagdollColliders[2].AsCollider();
        var original = ragdoll.Shape!;
        Assert.AreSame(original, named.Shape);
        Assert.AreSame(original.Children[0], original.Children[1]);
        var originalSlots = model.GetObjectIdentities().Where(item => item.TypeName == nameof(hkpListShapeChildInfo)).ToArray();
        Assert.HasCount(2, originalSlots);

        var report = physics.SetCollisionShape(new ShapeLocation(named, [1]), new SphereGeometry(0.75f),
            new ShapeEditOptions(ShapeEditScope.ReplaceOccurrence));
        Assert.AreSame(named, report.AffectedColliders.Single());
        Assert.AreSame(original, ragdoll.Shape);
        var replacement = named.Shape!;
        Assert.AreNotSame(original, replacement);
        Assert.AreSame(original.Children[0], replacement.Children[0]);
        Assert.AreNotSame(original.Children[1], replacement.Children[1]);
        Assert.AreNotEqual(original.ObjectId, replacement.ObjectId);
        Assert.AreEqual(original.Children[0].ObjectId, replacement.Children[0].ObjectId);
        var allSlots = model.GetObjectIdentities().Where(item => item.TypeName == nameof(hkpListShapeChildInfo)).ToArray();
        Assert.HasCount(4, allSlots);
        Assert.AreEqual(2, allSlots.Except(originalSlots).Count());
        Assert.AreEqual(0.5f, ((SphereGeometry)original.Children[1].GetGeometry()).RadiusMetres, 1e-6f);
        Assert.AreEqual(0.75f, ((SphereGeometry)replacement.Children[1].GetGeometry()).RadiusMetres, 1e-6f);
        var current = model.GetPhysicsData();
        var originalSlot = ((hkpListShape)current.GetNative(original)).m_childInfo[0];
        var replacementSlot = ((hkpListShape)current.GetNative(replacement)).m_childInfo[0];
        Assert.AreNotSame(originalSlot, replacementSlot);
        Assert.AreSame(originalSlot.m_shape, replacementSlot.m_shape);

        string destination = Path.Combine(directory, "compound.hkx");
        SkeletonModel.WriteSkeleton(destination, model);
        var native = (hkRootLevelContainer)Util.ReadHKX(destination).Root;
        var writtenSystem = ((hkpPhysicsData)native.m_namedVariants[4].m_variant!).m_systems.Single()!;
        var writtenNamed = writtenSystem.m_rigidBodies.Single(body => body?.m_name == "Compound")!;
        var writtenList = (hkpListShape)writtenNamed.m_collidable.m_shape!;
        var writtenOriginal = (hkpListShape)writtenSystem.m_rigidBodies[0]!.m_collidable.m_shape!;
        Assert.AreNotSame(writtenOriginal.m_childInfo[0], writtenList.m_childInfo[0]);
        Assert.AreSame(writtenOriginal.m_childInfo[0].m_shape, writtenList.m_childInfo[0].m_shape);
        Assert.AreEqual(27u, writtenList.m_childInfo[1].m_collisionFilterInfo);
        Assert.AreEqual(0.75f * GameUnitsPerMetre, writtenList.m_aabbHalfExtents.X, 1e-5f);
        Assert.AreEqual(MathF.Sqrt(3f) * 0.75f * GameUnitsPerMetre, writtenNamed.m_motion.m_motionState.m_objectRadius, 1e-4f);
    });

    [TestMethod]
    public void ShapeDensityRefitUpdatesStoredSphereMassAndInertia() => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var source = fixture.Rig.m_rigidBodies[2]!;
        source.m_collidable.m_shape = new hkpSphereShape { m_radius = GameUnitsPerMetre };
        source.m_motion.m_type = (byte)MotionType.MOTION_SPHERE_INERTIA;
        source.m_motion.m_inertiaAndMassInv = Vector4.One;
        var model = OpenRig(directory, fixture);
        var physics = model.Armature.Ragdoll!.PhysicsData;
        var collider = physics.RagdollColliders[2].AsCollider();
        const float radius = 0.25f;
        const float density = 120f;
        physics.SetCollisionShape(new ShapeLocation(collider, []), new SphereGeometry(radius),
            new ShapeEditOptions(ShapeEditScope.EditSharedDefinition, MassPropertyPolicy.RefitAtDensity, density));

        string destination = Path.Combine(directory, "density.xml");
        SkeletonModel.WriteSkeleton(destination, model);
        var native = (hkRootLevelContainer)Util.ReadXML(destination).Root;
        var writtenBody = ((hkaRagdollInstance)native.m_namedVariants[1].m_variant!).m_rigidBodies[2]!;
        var writtenMotion = writtenBody.m_motion;
        double mass = 4.0 / 3.0 * Math.PI * radius * radius * radius * density;
        double inertia = 0.4 * mass * radius * radius * GameUnitsPerMetre * GameUnitsPerMetre;
        var inverse = writtenMotion.m_inertiaAndMassInv;
        Assert.AreEqual(1 / mass, inverse.W, 1e-7);
        Assert.AreEqual(1 / inertia, inverse.X, 1e-8);
        Assert.AreEqual(inverse.X, inverse.Y);
        Assert.AreEqual(inverse.X, inverse.Z);
        Assert.AreEqual(writtenMotion.m_motionState.m_transform.Translation,
            new Vector3(writtenMotion.m_motionState.m_sweptTransform.m_centerOfMass0.X,
                writtenMotion.m_motionState.m_sweptTransform.m_centerOfMass0.Y,
                writtenMotion.m_motionState.m_sweptTransform.m_centerOfMass0.Z));
    });

    [TestMethod]
    [DataRow(".hkx")]
    [DataRow(".xml")]
    public void ShapeRefitAtCurrentMassPreservesMassAndRecomputesBoxInertia(string extension) => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var source = fixture.Rig.m_rigidBodies[2]!;
        source.m_collidable.m_shape = new hkpBoxShape { m_halfExtents = new Vector4(GameUnitsPerMetre) };
        source.m_motion.m_type = (byte)MotionType.MOTION_BOX_INERTIA;
        source.m_motion.m_inertiaAndMassInv = new Vector4(1f, 1f, 1f, 0.25f);
        source.m_motion.m_motionState.m_sweptTransform.m_centerOfMassLocal = new Vector4(GameUnitsPerMetre, 0, 0, 0);

        var model = OpenConstraintFixture(directory, fixture, extension);
        var physics = model.Armature.Ragdoll!.PhysicsData;
        var collider = physics.RagdollColliders[2].AsCollider();
        var shape = collider.Shape!;
        var placement = collider.ModelFromBody;
        var target = new ShapeLocation(collider, []);
        var geometry = new BoxGeometry(new Vector3(0.5f, 1f, 2f), 0.125f);
        physics.SetCollisionShape(target, geometry,
            new ShapeEditOptions(ShapeEditScope.EditSharedDefinition, MassPropertyPolicy.RefitAtCurrentMass));

        var refit = collider.Body.GetPhysicsState().LiveMotion;
        var inertia = refit.InertiaAtCenterOfMass!.Value;
        Assert.AreEqual(4f, refit.MassKilograms);
        Assert.AreEqual(Vector3.Zero, refit.CenterOfMassMetres);
        Assert.AreEqual(20f / 3f, inertia.XX, 1e-6f);
        Assert.AreEqual(17f / 3f, inertia.YY, 1e-6f);
        Assert.AreEqual(5f / 3f, inertia.ZZ, 1e-6f);
        Assert.AreEqual(placement, collider.ModelFromBody);
        Assert.AreSame(shape, collider.Shape);

        Assert.ThrowsExactly<NotSupportedException>(() => physics.SetCollisionShape(target,
            new CapsuleGeometry(Vector3.Zero, Vector3.One, 0.5f),
            new ShapeEditOptions(ShapeEditScope.ReplaceOccurrence, MassPropertyPolicy.RefitAtCurrentMass)));
        Assert.AreSame(shape, collider.Shape);
        Assert.AreEqual(geometry, shape.GetGeometry());
        Assert.AreEqual(refit, collider.Body.GetPhysicsState().LiveMotion);

        string destination = Path.Combine(directory, "current-mass" + extension);
        SkeletonModel.WriteSkeleton(destination, model, writeSidecar: extension == ".hkx");
        var reopened = SkeletonModel.ReadSkeleton(destination);
        var saved = reopened.Armature.Ragdoll!.PhysicsData.RagdollColliders[2].AsCollider();
        Assert.AreEqual(refit, saved.Body.GetPhysicsState().LiveMotion);
        Assert.AreEqual(geometry, saved.Shape!.GetGeometry());
        Assert.AreEqual(shape.ObjectId, saved.Shape.ObjectId);
        GC.KeepAlive(reopened);
        GC.KeepAlive(model);
    });

    [TestMethod]
    public void ShapeInPlaceOccurrenceEditRetainsInlineSlotIdentity() => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var list = new hkpListShape { m_childInfo = [new() { m_shape = new hkpSphereShape { m_radius = GameUnitsPerMetre } }] };
        fixture.Rig.m_rigidBodies[2]!.m_collidable.m_shape = list;
        var source = new PackFile(HKXHeader.SkyrimSE(), fixture.Root, []);
        string slotId = source.GetObjectId(list.m_childInfo[0]);
        string path = Path.Combine(directory, "edit-slot.xml");
        Util.WriteXML(source, path);
        var model = SkeletonModel.ReadSkeleton(path);
        var physics = model.Armature.Ragdoll!.PhysicsData;
        var collider = physics.RagdollColliders[2].AsCollider();
        physics.SetCollisionShape(new ShapeLocation(collider, [0]), new SphereGeometry(0.75f),
            new ShapeEditOptions(ShapeEditScope.ReplaceOccurrence));
        SkeletonModel.WriteSkeleton(path, model);
        var saved = Util.ReadXML(path);
        var savedList = saved.SortedObjects.OfType<hkpListShape>().Single();
        Assert.AreEqual(slotId, saved.GetObjectId(savedList.m_childInfo[0]));
        var listGeometry = (ListShapeGeometry)collider.Shape!.GetGeometry();
        var sphere = (SphereGeometry)listGeometry.Slots[0].Shape!.GetGeometry();
        Assert.AreEqual(0.75f, sphere.RadiusMetres, 1e-6f);
    });

    [TestMethod]
    public void ShapeEditClearsExistingBoundingVolumeCacheWithoutReplacingItsIdentity() => WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var body = fixture.Rig.m_rigidBodies[2]!;
        var shape = new hkpSphereShape { m_radius = GameUnitsPerMetre };
        body.m_collidable.m_shape = shape;
        body.m_collidable.m_forceCollideOntoPpu = 7;
        var pack = new PackFile(HKXHeader.SkyrimSE(), fixture.Root, []);
        string source = Path.Combine(directory, "cached-rig.xml");
        Util.WriteXML(pack, source);

        var expected = XDocument.Load(source);
        var bodyXml = FindXmlObject(expected, pack.GetObjectId(body));
        var collidable = FindXmlField(bodyXml, "collidable").Element("hkobject")!;
        var cache = FindXmlField(collidable, "boundingVolumeData").Element("hkobject")!;
        string cacheId = (string)cache.Attribute("name")!;
        string[] cacheArrays = ["min", "max", "expansionMin", "expansionMax"];
        string[] cacheScalars = ["expansionShift", "padding", "numChildShapeAabbs", "capacityChildShapeAabbs"];
        foreach (string field in cacheArrays)
            FindXmlField(cache, field).Value = "7 11 13";
        foreach (string field in cacheScalars)
            FindXmlField(cache, field).Value = "17";
        FindXmlField(collidable, "shapeSizeOnSpu").Value = "29";
        expected.Save(source);

        var model = SkeletonModel.ReadSkeleton(source);
        var originalIds = model.GetObjectIdentities().ToArray();
        CollectionAssert.Contains(originalIds, new HkxObjectIdentity(cacheId, nameof(hkpCollidableBoundingVolumeData)));
        var physics = model.Armature.Ragdoll!.PhysicsData;
        var collider = physics.RagdollColliders[2].AsCollider();
        physics.SetCollisionShape(new ShapeLocation(collider, []), new SphereGeometry(0.5f),
            new ShapeEditOptions(ShapeEditScope.EditSharedDefinition));
        CollectionAssert.AreEquivalent(originalIds, model.GetObjectIdentities().ToArray());

        foreach (string field in cacheArrays)
            FindXmlField(cache, field).Value = "0 0 0";
        foreach (string field in cacheScalars)
            FindXmlField(cache, field).Value = "0";
        FindXmlField(collidable, "shapeSizeOnSpu").Value = "0";
        float nativeRadius = GameUnitsPerMetre / 2f;
        FindXmlField(FindXmlObject(expected, pack.GetObjectId(shape)), "radius").Value =
            nativeRadius.ToString(CultureInfo.InvariantCulture);
        var motion = FindXmlField(bodyXml, "motion").Element("hkobject")!;
        var motionState = FindXmlField(motion, "motionState").Element("hkobject")!;
        FindXmlField(motionState, "objectRadius").Value = ((float)(Math.Sqrt(3) * nativeRadius)).ToString(CultureInfo.InvariantCulture);

        string xml = Path.Combine(directory, "edited.xml");
        SkeletonModel.WriteSkeleton(xml, model);
        Assert.IsTrue(XNode.DeepEquals(expected.Root, XDocument.Load(xml).Root));

        string hkx = Path.Combine(directory, "edited.hkx");
        SkeletonModel.WriteSkeleton(hkx, model, writeSidecar: true);
        var reopened = SkeletonModel.ReadSkeleton(hkx);
        CollectionAssert.AreEquivalent(originalIds, reopened.GetObjectIdentities().ToArray());
        SkeletonModel.WriteSkeleton(xml, reopened);
        var reencoded = XDocument.Load(xml);
        Assert.IsTrue(XNode.DeepEquals(cache, FindXmlObject(reencoded, cacheId)));
    });

    [TestMethod]
    [DataRow(".hkx")]
    [DataRow(".xml")]
    public void ShapeGeometryExposesMetricPrimitivesAndNativeMeshAndHeightFieldStorage(string extension) =>
        WithScratchDirectory(directory =>
    {
        var fixture = CreateRig();
        var cylinder = new hkpCylinderShape
        {
            m_vertexA = new(0, 0, -GameUnitsPerMetre, 31),
            m_vertexB = new(0, 0, GameUnitsPerMetre, 31),
            m_cylRadius = GameUnitsPerMetre / 2,
            m_radius = GameUnitsPerMetre / 4
        };
        var triangle = new hkpTriangleShape
        {
            m_vertexB = new(GameUnitsPerMetre, 0, 0, 0),
            m_vertexC = new(0, GameUnitsPerMetre, 0, 0),
            m_extrusion = new(0, 0, GameUnitsPerMetre, 0),
            m_isExtruded = 1
        };
        var mesh = new hkpStorageMeshShape
        {
            m_subparts = [new() { m_numVertices = 3, m_vertexStriding = 16, m_numTriangles = 1 }],
            m_storage = [new() { m_vertices = [1, 2, 3, 19, 4, 5, 6, 29, 7, 8, 9, 39], m_indices16 = [0, 1, 2] }]
        };
        var compressedMesh = new hkpCompressedMeshShape
        {
            m_bigVertices = [new(GameUnitsPerMetre, 0, 0, 0)],
            m_chunks = [new() { m_offset = new(1, 2, 3, 4), m_vertices = [7, 8, 9] }]
        };
        var field = new hkpCompressedSampledHeightFieldShape
        {
            m_xRes = 2, m_zRes = 2, m_triangleFlip = true, m_scale = 0.25f, m_offset = -3.5f,
            m_storage = [0, 100, 200, ushort.MaxValue]
        };
        var collection = new hkpTriSampledHeightFieldCollection { m_heightfield = field };
        var tree = new hkpTriSampledHeightFieldBvTreeShape
        {
            m_childContainer = new() { m_childShape = collection },
            m_wantAabbRejectionTest = true
        };
        fixture.Rig.m_rigidBodies[0]!.m_collidable.m_shape = new hkpListShape
        {
            m_childInfo = [new() { m_shape = cylinder }, new() { m_shape = triangle }, new() { m_shape = mesh },
                new() { m_shape = compressedMesh }, new() { m_shape = tree }]
        };
        string path = Path.Combine(directory, "more-shapes" + extension);
        WriteInitialShapeFixture(path, new PackFile(HKXHeader.SkyrimSE(), fixture.Root, []));
        var model = SkeletonModel.ReadSkeleton(path);
        var root = model.Armature.Ragdoll!.PhysicsData.RagdollColliders[0].AsCollider().Shape!;
        var slots = ((ListShapeGeometry)root.GetGeometry()).Slots;
        var cylinderGeometry = (CylinderGeometry)slots[0].Shape!.GetGeometry();
        Assert.AreEqual(-Vector3.UnitZ, cylinderGeometry.EndpointAMetres);
        Assert.AreEqual(0.5f, cylinderGeometry.RadiusMetres);
        Assert.AreEqual(0.25f, cylinderGeometry.ConvexRadiusMetres);
        var triangleGeometry = (TriangleGeometry)slots[1].Shape!.GetGeometry();
        Assert.IsTrue(triangleGeometry.IsExtruded);
        Assert.AreEqual(Vector3.UnitZ, triangleGeometry.ExtrusionMetres);
        var meshGeometry = (MeshGeometry)slots[2].Shape!.GetGeometry();
        Assert.AreEqual(16, meshGeometry.Subparts.Single().VertexStride);
        CollectionAssert.AreEqual(new float[] { 1, 2, 3, 19, 4, 5, 6, 29, 7, 8, 9, 39 },
            meshGeometry.Storage.Single()!.NativeVertexBuffer.ToArray());
        var compressedGeometry = (CompressedMeshGeometry)slots[3].Shape!.GetGeometry();
        Assert.AreEqual(Vector3.UnitX, compressedGeometry.ExplicitVerticesMetres.Single());
        var chunk = compressedGeometry.Chunks.Single();
        Assert.AreEqual(new Vector4(1, 2, 3, 4), chunk.NativeOffset);
        CollectionAssert.AreEqual(new ushort[] { 7, 8, 9 }, chunk.NativeVertices.ToArray());
        var treeGeometry = (HeightFieldTreeGeometry)slots[4].Shape!.GetGeometry();
        Assert.IsTrue(treeGeometry.UsesAabbRejection);
        var collectionGeometry = (HeightFieldCollectionGeometry)treeGeometry.Collection!.GetGeometry();
        var fieldGeometry = (CompressedHeightFieldGeometry)collectionGeometry.HeightField!.GetGeometry();
        Assert.AreEqual(2, fieldGeometry.Grid.XResolution);
        Assert.AreEqual(0.25f, fieldGeometry.NativeSampleScale);
        Assert.AreEqual(-3.5f, fieldGeometry.NativeSampleOffset);
        CollectionAssert.AreEqual(new ushort[] { 0, 100, 200, ushort.MaxValue }, fieldGeometry.NativeSamples.ToArray());
    });

    private static void WriteInitialShapeFixture(string path, PackFile pack)
    {
        if (Path.GetExtension(path) == ".hkx")
        {
            using var binary = File.Create(path);
            using var sidecar = File.Create(path + ".ids.json");
            Util.WriteHKX(pack, binary, sidecar);
            return;
        }
        Util.WriteXML(pack, path);
    }
}
