using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Xml.Linq;

namespace HKX3.Tests;

[TestClass]
public partial class FixedArrayTests
{
    [TestMethod]
    public void ConstraintEntitySlotsAllowOnlyInRangeIndexedAccess()
    {
        var constraint = new hkpConstraintInstance();
        var body = new hkpRigidBody();
        var otherBody = new hkpRigidBody();

        Assert.IsNull(constraint[0]);
        Assert.IsNull(constraint[1]);
        Assert.AreEqual(0, typeof(hkpConstraintInstance).GetMember("m_entities").Length);
        constraint[0] = body;
        constraint[1] = otherBody;
        Assert.AreSame(body, constraint[0]);
        Assert.AreSame(otherBody, constraint[1]);
        Assert.ThrowsExactly<IndexOutOfRangeException>(() => _ = constraint[-1]);
        Assert.ThrowsExactly<IndexOutOfRangeException>(() => _ = constraint[2]);
        Assert.ThrowsExactly<IndexOutOfRangeException>(() => constraint[-1] = body);
        Assert.ThrowsExactly<IndexOutOfRangeException>(() => constraint[2] = body);
    }

    public static IEnumerable<object[]> PublicFixedArrays() => CoreFixedArrayFields().Concat(PhysicsFixedArrayFields())
        .Select(field => new object[] { field.Model, field.Member, field.Length });

    [TestMethod]
    public void EveryPublicFixedArrayIsInTheBoundsTestInventory()
    {
        var modelTypes = typeof(IHavokObject).Assembly.GetTypes().Where(typeof(IHavokObject).IsAssignableFrom);
        var members = modelTypes.SelectMany(model => model.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Where(property => property.PropertyType.IsGenericType && property.PropertyType.GetGenericTypeDefinition() == typeof(FixedArray<>))
            .Select(property => (Model: model, Member: property.Name)));
        var expected = CoreFixedArrayFields().Concat(PhysicsFixedArrayFields()).Select(field => (field.Model, field.Member));

        CollectionAssert.AreEquivalent(expected.ToArray(), members.ToArray());
    }

    [TestMethod]
    [DynamicData(nameof(PublicFixedArrays))]
    public void PublicFixedArrayChecksBothBoundsAndSupportsIndexedUpdates(System.Type model, string member, int length)
    {
        var property = model.GetProperty(member)!;
        var instance = Activator.CreateInstance(model)!;
        dynamic slots = property.GetValue(instance)!;
        System.Type itemType = property.PropertyType.GetGenericArguments()[0];
        dynamic replacement = CreateSlotValue(itemType);

        Assert.IsNull(property.SetMethod);
        Assert.AreSame((object)slots, property.GetValue(instance));
        Assert.AreEqual(length, (int)slots.Count);

        foreach (int index in new[] { -1, length })
        {
            Assert.ThrowsExactly<IndexOutOfRangeException>(() => _ = slots[index]);
            Assert.ThrowsExactly<IndexOutOfRangeException>(() => slots[index] = replacement);
        }

        foreach (int index in new[] { 0, length - 1 }.Distinct())
        {
            object? original = slots[index];
            slots[index] = replacement;
            if (itemType.IsValueType)
                Assert.AreEqual((object)replacement, (object)slots[index]);
            else
                Assert.AreSame((object)replacement, (object)slots[index]);
            slots[index] = (dynamic)original!;
            Assert.AreEqual(original, (object?)slots[index]);
        }

        Assert.AreEqual(length, (int)slots.Count);
    }

    private static object CreateSlotValue(System.Type type)
    {
        if (type == typeof(Half)) return (Half)1;
        if (type == typeof(Vector4)) return Vector4.One;
        if (type == typeof(Matrix4x4)) return Matrix4x4.Identity;
        return type.IsValueType ? Convert.ChangeType(1, type, CultureInfo.InvariantCulture)! : Activator.CreateInstance(type)!;
    }

    [TestMethod]
    public void FixedPointerArrayWritesBothDefaultSlotsAndRoundTrips()
    {
        var header = HKXHeader.SkyrimSE();
        var constraint = new hkpConstraintInstance();
        using var xml = new MemoryStream();
        Util.WriteXML(PackFileFixture.Create(constraint, header), xml);
        xml.Position = 0;
        var field = XDocument.Load(xml).Descendants("hkparam").Single(parameter =>
            (string?)parameter.Attribute("name") == "entities");

        Assert.AreEqual("hkFixedArray2", (string?)field.Attribute("type"));
        Assert.IsNull(field.Attribute("numelements"));
        Assert.AreEqual("null null", field.Value.Trim());

        xml.Position = 0;
        using var binary = new MemoryStream();
        Util.WriteHKX(Util.ReadXML(xml, header), binary);
        CollectionAssert.AreEqual(PackFileFixture.WriteHKX(constraint, header), binary.ToArray());
        binary.Position = 0;
        var restored = (hkpConstraintInstance)Util.ReadHKX(binary).Root;
        Assert.IsNull(restored[0]);
        Assert.IsNull(restored[1]);
    }

    [TestMethod]
    [DataRow("", "entities")]
    [DataRow("<hkparam name=\"entities\" type=\"hkFixedArray4\">null null</hkparam>", "hkFixedArray4")]
    [DataRow("<hkparam name=\"entities\" type=\"hkFixedArray4\">null null null null</hkparam>", "hkFixedArray4")]
    [DataRow("<hkparam name=\"entities\" type=\"hkFixedArray2\">null</hkparam>", "entities")]
    [DataRow("<hkparam name=\"entities\" type=\"hkFixedArray2\">null null null</hkparam>", "entities")]
    [DataRow("<hkparam name=\"entities\">null null</hkparam>", "hkFixedArray2")]
    public void ConstraintXMLRejectsMissingOrInconsistentFixedArrays(string parameter, string diagnostic)
    {
        var node = XElement.Parse($"<hkobject>{parameter}</hkobject>");
        var error = Assert.ThrowsExactly<FormatException>(() =>
            new hkpConstraintInstance().ReadXML(new XMLDeserializer(), node));

        StringAssert.Contains(error.Message, "entities");
        StringAssert.Contains(error.Message, diagnostic);
    }

    [TestMethod]
    public void ConstraintXMLIgnoresDeclaredCount()
    {
        var node = XElement.Parse("""
            <hkobject><hkparam name="entities" type="hkFixedArray2" numelements="0">null null</hkparam></hkobject>
            """);
        var constraint = new hkpConstraintInstance();

        constraint.ReadXML(new XMLDeserializer(), node);

        Assert.IsNull(constraint[0]);
        Assert.IsNull(constraint[1]);
    }

    [TestMethod]
    public void FixedInlineArrayWritesPopulatedAndDefaultSlotsInOrder()
    {
        var syncInfo = new hkbGeneratorSyncInfo
        {
            m_syncPoints = { [0] = new() { m_id = 17 }, [7] = new() { m_id = -3 } },
        };

        var field = AssertFixedArray(RoundTripFixedArrayXML(syncInfo), "syncPoints", "hkFixedArray8");
        CollectionAssert.AreEqual(new[] { "17", "0", "0", "0", "0", "0", "0", "-3" },
            field.Elements("hkobject").Select(point => point.Elements("hkparam")
                .Single(parameter => (string?)parameter.Attribute("name") == "id").Value).ToArray());
    }

    [TestMethod]
    public void FixedMotorPointerArrayWritesReferenceAndNullSlotsInOrder()
    {
        var constraint = new hkpPoweredChainDataConstraintInfo
        {
            m_motors = { [0] = new hkpPositionConstraintMotor(), [2] = new hkpVelocityConstraintMotor() },
        };

        var document = RoundTripFixedArrayXML(constraint);
        var field = AssertFixedArray(document, "motors", "hkFixedArray3");
        string? positionMotor = GetDefinitionId(nameof(hkpPositionConstraintMotor));
        string? velocityMotor = GetDefinitionId(nameof(hkpVelocityConstraintMotor));
        Assert.AreEqual($"{positionMotor} null {velocityMotor}", field.Value);

        string? GetDefinitionId(string className) => (string?)document.Descendants("hkobject")
            .Single(definition => (string?)definition.Attribute("class") == className).Attribute("name");
    }

    [TestMethod]
    public void FixedBooleanArraysWriteExactSlotText()
    {
        var modifier = new hkbModifier();
        modifier.ReadXML(new XMLDeserializer(), XElement.Parse("""
            <hkobject>
              <hkparam name="padNode" type="hkFixedArray1">true</hkparam>
              <hkparam name="padModifier" type="hkFixedArray3">false true true</hkparam>
            </hkobject>
            """));

        var document = RoundTripFixedArrayXML(modifier);
        Assert.AreEqual("true", AssertFixedArray(document, "padNode", "hkFixedArray1").Value);
        Assert.AreEqual("false true true", AssertFixedArray(document, "padModifier", "hkFixedArray3").Value);
    }

    [TestMethod]
    public void FixedVectorArrayWritesExactTupleTextInSlotOrder()
    {
        var action = new hkpDashpotAction { m_point = { [0] = new Vector4(1, 2, 3, 4) } };

        var field = AssertFixedArray(RoundTripFixedArrayXML(action), "point", "hkFixedArray2");
        Assert.AreEqual("(1 2 3 4)(0 0 0 0)", field.Value);
    }

    [TestMethod]
    public void FixedTransformArrayWritesExactTupleTextAndWComponentBits()
    {
        var second = Matrix4x4.CreateTranslation(5, 6, 7);
        second.M14 = BitConverter.Int32BitsToSingle(int.MinValue);
        second.M24 = BitConverter.Int32BitsToSingle(0x7FC1_2345);
        var constraint = new hkpPointToPathConstraintData
        {
            m_transform_OS_KS = { [0] = Matrix4x4.CreateTranslation(2, 3, 4), [1] = second },
        };

        var field = AssertFixedArray(RoundTripFixedArrayXML(constraint), "transform_OS_KS", "hkFixedArray2");
        Assert.AreEqual("(1 0 0)(0 1 0)(0 0 1)(2 3 4)(1 0 0)(0 1 0)(0 0 1)(5 6 7)", field.Value);
        Assert.AreEqual("0 0 0 1 -0 NaN:7FC12345 0 1", (string?)field.Attribute("wcomponents"));
    }

    private static XDocument RoundTripFixedArrayXML(IHavokObject root)
    {
        byte[] input = PackFileFixture.WriteHKX(root, HKXHeader.SkyrimSE());
        var packFile = Util.ReadHKX(input);
        using var xml = new MemoryStream();
        Util.WriteXML(packFile, xml);
        xml.Position = 0;
        var document = XDocument.Load(xml);

        xml.Position = 0;
        using var output = new MemoryStream();
        Util.WriteHKX(Util.ReadXML(xml, packFile.Header), output);
        CollectionAssert.AreEqual(input, output.ToArray());
        return document;
    }

    private static XElement AssertFixedArray(XDocument document, string name, string expectedType)
    {
        var field = document.Descendants("hkparam").Single(parameter => (string?)parameter.Attribute("name") == name);
        Assert.AreEqual(expectedType, (string?)field.Attribute("type"));
        Assert.IsNull(field.Attribute("numelements"));
        return field;
    }

    [TestMethod]
    public void FixedIntegerArraysWriteTheirMarkersAndSlotsAndRoundTrip()
    {
        var header = HKXHeader.SkyrimSE();
        var bounds = new hkAabbUint32
        {
            m_min = { [0] = uint.MaxValue, [2] = 17 },
            m_expansionMin = { [1] = byte.MaxValue, [2] = 5 },
        };

        using var xml = new MemoryStream();
        Util.WriteXML(PackFileFixture.Create(bounds, header), xml);
        xml.Position = 0;
        var fields = XDocument.Load(xml).Descendants("hkparam")
            .Where(field => (string?)field.Attribute("name") is "min" or "expansionMin" or "max" or "expansionMax")
            .ToArray();

        CollectionAssert.AreEqual(new[] { "min", "expansionMin", "max", "expansionMax" },
            fields.Select(field => (string?)field.Attribute("name")).ToArray());
        foreach (var field in fields)
        {
            Assert.AreEqual("hkFixedArray3", (string?)field.Attribute("type"));
            Assert.IsNull(field.Attribute("numelements"));
        }
        CollectionAssert.AreEqual(new[] { "4294967295 0 17", "0 255 5", "0 0 0", "0 0 0" },
            fields.Select(field => field.Value).ToArray());

        xml.Position = 0;
        using var binary = new MemoryStream();
        Util.WriteHKX(Util.ReadXML(xml, header), binary);
        CollectionAssert.AreEqual(PackFileFixture.WriteHKX(bounds, header), binary.ToArray());
    }

    [TestMethod]
    public void FixedArrayPropertyExposesOnlyExistingSlotsAndKeepsThemThroughRoundTrips()
    {
        var header = HKXHeader.SkyrimSE();
        var value = new hkHalf8 { m_quad = { [0] = (Half)1, [7] = (Half)(-2) } };
        var slots = value.m_quad;

        Assert.AreEqual(8, slots.Count);
        Assert.IsNull(typeof(hkHalf8).GetProperty(nameof(hkHalf8.m_quad))!.SetMethod);
        Assert.ThrowsExactly<IndexOutOfRangeException>(() => _ = slots[-1]);
        Assert.ThrowsExactly<IndexOutOfRangeException>(() => slots[8] = (Half)3);

        byte[] input = PackFileFixture.WriteHKX(value, header);
        var binary = Util.ReadHKX(input);
        CollectionAssert.AreEqual(slots.ToArray(), ((hkHalf8)binary.Root).m_quad.ToArray());
        using var xml = new MemoryStream();
        Util.WriteXML(binary, xml);
        xml.Position = 0;
        var field = AssertFixedArray(XDocument.Load(xml), "quad", "hkFixedArray8");
        Assert.AreEqual("1 0 0 0 0 0 0 -2", field.Value);

        xml.Position = 0;
        var restored = Util.ReadXML(xml, header);
        CollectionAssert.AreEqual(slots.ToArray(), ((hkHalf8)restored.Root).m_quad.ToArray());
        PackFileAssert.AreEqual(binary, restored, "Fixed array round trip");
        using var output = new MemoryStream();
        Util.WriteHKX(restored, output);
        CollectionAssert.AreEqual(input, output.ToArray());
    }

    [TestMethod]
    public void RereadingXmlWithOmittedFixedFieldsRestoresDefaults()
    {
        var node = new hkbModifier();
        var sphere = new hkpSphereShape();
        var opaque = new hkpShapeContainer();
        var reader = new XMLDeserializer();
        var empty = new XElement("hkobject");
        node.ReadXML(reader, XElement.Parse("""
            <hkobject>
              <hkparam name="padNode" type="hkFixedArray1">true</hkparam>
              <hkparam name="padModifier" type="hkFixedArray3">true false true</hkparam>
            </hkobject>
            """));
        sphere.ReadXML(reader, XElement.Parse("""
            <hkobject><hkparam name="pad16" type="hkFixedArray3">1 0 2</hkparam></hkobject>
            """));
        opaque.ReadXML(reader, XElement.Parse("""
            <hkobject><hkparam name="unk0" type="hkFixedArray8">FE FD FC FB FA F9 F8 F7</hkparam></hkobject>
            """));

        node.ReadXML(reader, empty);
        sphere.ReadXML(reader, empty);
        opaque.ReadXML(reader, empty);

        var xmlWriter = new XMLSerializer();
        var writtenNode = new XElement("hkobject");
        var writtenSphere = new XElement("hkobject");
        node.WriteXML(xmlWriter, writtenNode);
        sphere.WriteXML(xmlWriter, writtenSphere);
        CollectionAssert.AreEqual(new bool[1], reader.ReadBooleanCStyleArray(writtenNode, "padNode", 1));
        CollectionAssert.AreEqual(new bool[3], reader.ReadBooleanCStyleArray(writtenNode, "padModifier", 3));
        CollectionAssert.AreEqual(new uint[3], reader.ReadUInt32CStyleArray(writtenSphere, "pad16", 3));
        using var binary = new MemoryStream();
        opaque.Write(new PackFileSerializer(), new BinaryWriterEx(binary));
        CollectionAssert.AreEqual(new byte[8], binary.ToArray());
    }

    [TestMethod]
    [DataRow("(1 0 0)(0 1 0)(0 0 1)(2 3 4) (1 0 0)(0 1 0)(0 0 1)(5 6 7)")]
    [DataRow("1 0 0  0 1 0  0 0 1  2 3 4  1 0 0  0 1 0  0 0 1  5 6 7")]
    [DataRow("(1,,\t0 \u00A0 0)(0 1 0)(0 0 1)(2 3 4),,\n(1 0 0)(0 1 0)(0 0 1)(5 6 7)")]
    [DataRow("1,,\t0 \u00A0 0, 0 1 0  0 0 1  2 3 4\n1 0 0  0 1 0  0 0 1  5 6 7")]
    public void FixedTransformsKeepTupleGroupingAndExplicitWValues(string payload)
    {
        var xml = XElement.Parse($"""
            <hkobject><hkparam name="transform_OS_KS" type="hkFixedArray2" wcomponents="2,, -0, &#xA0; ,4 5,6,,7 8  9">{payload}</hkparam></hkobject>
            """);
        var constraint = new hkpPointToPathConstraintData();
        constraint.ReadXML(new XMLDeserializer(), xml);

        var first = constraint.m_transform_OS_KS[0];
        Assert.AreEqual(new Matrix4x4(1, 0, 0, 2, 0, 1, 0, -0.0f, 0, 0, 1, 4, 2, 3, 4, 5), first);
        Assert.AreEqual(int.MinValue, BitConverter.SingleToInt32Bits(first.M24));
        Assert.AreEqual(new Matrix4x4(1, 0, 0, 6, 0, 1, 0, 7, 0, 0, 1, 8, 5, 6, 7, 9),
            constraint.m_transform_OS_KS[1]);
    }

    [TestMethod]
    [DataRow("(1 2 3 4) (5 6 7)", "Expected a tuple of 4 components in element 2")]
    [DataRow("(1 2 3 4)", "Expected 2 elements, found 1")]
    [DataRow("not-a-number 2 3 4", "Expected 2 elements, found 1")]
    public void InvalidFixedTupleShapeOrCountLeavesSlotsUntouched(string payload, string diagnostic)
    {
        var xml = XElement.Parse($"""
            <hkobject><hkparam name="point" type="hkFixedArray2">{payload}</hkparam></hkobject>
            """);
        var first = new Vector4(10, 11, 12, 13);
        var second = new Vector4(20, 21, 22, 23);
        var action = new hkpDashpotAction { m_point = { [0] = first, [1] = second } };

        var error = Assert.ThrowsExactly<FormatException>(() => action.ReadXML(new XMLDeserializer(), xml));

        StringAssert.Contains(error.Message, diagnostic);
        Assert.AreEqual(first, action.m_point[0]);
        Assert.AreEqual(second, action.m_point[1]);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void XMLMatrixReadersPreserveComponentPositionsAcrossScalarAndArrayForms(bool flat)
    {
        var xml = XElement.Parse("""
            <hkobject>
              <hkparam name="matrix3" wcomponents="4 8 12">(1 2 3)(5 6 7)(9 10 11)</hkparam>
              <hkparam name="matrix4">(1 2 3 4)(5 6 7 8)(9 10 11 12)(13 14 15 16)</hkparam>
              <hkparam name="transform">(1 2 3)(5 6 7)(9 10 11)(13 14 15)</hkparam>
              <hkparam name="qsTransform" wcomponents="4 12">(1 2 3)(5 6 7 18)(9 10 11)</hkparam>
            </hkobject>
            """);
        if (flat)
        {
            foreach (var parameter in xml.Elements("hkparam"))
                parameter.Value = parameter.Value.Replace('(', ' ').Replace(')', ' ');
        }
        var matrix3 = new Matrix4x4(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 0, 0, 0, 0);
        var matrix4 = new Matrix4x4(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16);
        var transform = new Matrix4x4(1, 2, 3, 0, 5, 6, 7, 0, 9, 10, 11, 0, 13, 14, 15, 1);
        var qsTransform = new Matrix4x4(1, 2, 3, 4, 5, 6, 7, 18, 9, 10, 11, 12, 0, 0, 0, 0);
        var reader = new XMLDeserializer();

        Assert.AreEqual(matrix3, reader.ReadMatrix3(xml, "matrix3"));
        Assert.AreEqual(matrix4, reader.ReadMatrix4(xml, "matrix4"));
        Assert.AreEqual(transform, reader.ReadTransform(xml, "transform"));
        Assert.AreEqual(qsTransform, reader.ReadQSTransform(xml, "qsTransform"));

        Assert.AreEqual(matrix3, reader.ReadMatrix3Array(xml, "matrix3").Single());
        Assert.AreEqual(matrix4, reader.ReadMatrix4Array(xml, "matrix4").Single());
        Assert.AreEqual(transform, reader.ReadTransformArray(xml, "transform").Single());
        Assert.AreEqual(qsTransform, reader.ReadQSTransformArray(xml, "qsTransform").Single());

        foreach (var parameter in xml.Elements("hkparam"))
            parameter.SetAttributeValue("type", "hkFixedArray1");

        Assert.AreEqual(matrix3, reader.ReadMatrix3CStyleArray(xml, "matrix3", 1).Single());
        Assert.AreEqual(matrix4, reader.ReadMatrix4CStyleArray(xml, "matrix4", 1).Single());
        Assert.AreEqual(transform, reader.ReadTransformCStyleArray(xml, "transform", 1).Single());
        Assert.AreEqual(qsTransform, reader.ReadQSTransformCStyleArray(xml, "qsTransform", 1).Single());
    }

    [TestMethod]
    public void XMLScalarMatrixRetainsLegacyGroupingAndExplicitWBits()
    {
        var xml = XElement.Parse("""
            <hkobject>
              <hkparam name="matrix" wcomponents="(-0, NaN:7FC12345, 12)">(1 2)(3 5 6 7)(9 10 11)</hkparam>
            </hkobject>
            """);
        var reader = new XMLDeserializer();

        Assert.AreEqual(default(Matrix4x4), reader.ReadTransform(xml, "omitted"));
        var matrix = reader.ReadMatrix3(xml, "matrix");
        Assert.AreEqual(3f, matrix.M13);
        Assert.AreEqual(5f, matrix.M21);
        Assert.AreEqual(12f, matrix.M34);
        Assert.AreEqual(0x8000_0000u, BitConverter.SingleToUInt32Bits(matrix.M14));
        Assert.AreEqual(0x7FC1_2345u, BitConverter.SingleToUInt32Bits(matrix.M24));

        xml.Element("hkparam")!.SetAttributeValue("wcomponents", "invalid 0");
        var error = Assert.ThrowsExactly<FormatException>(() => reader.ReadMatrix3(xml, "matrix"));
        Assert.AreEqual("Invalid W component count for 'matrix'.", error.Message);
    }

    [TestMethod]
    [DataRow("(-0 NaN:FFC12345 1.40129846e-45 2.5)")]
    [DataRow("(-0,,\tNaN:FFC12345)\n(\u00A0 1.40129846e-45,2.5) 42")]
    public void XMLScalarVectorAndQuaternionPreserveLegacyTupleBits(string payload)
    {
        var xml = new XElement("hkobject", new XElement("hkparam", new XAttribute("name", "value"), payload));
        var reader = new XMLDeserializer();

        Assert.AreEqual(default(Vector4), reader.ReadVector4(xml, "omitted"));
        Assert.AreEqual(default(Quaternion), reader.ReadQuaternion(xml, "omitted"));

        var vector = reader.ReadVector4(xml, "value");
        var quaternion = reader.ReadQuaternion(xml, "value");
        uint[] expectedBits = [0x8000_0000u, 0xFFC1_2345u, 0x0000_0001u, 0x4020_0000u];
        CollectionAssert.AreEqual(expectedBits, new[] { vector.X, vector.Y, vector.Z, vector.W }
            .Select(BitConverter.SingleToUInt32Bits).ToArray());
        CollectionAssert.AreEqual(expectedBits, new[] { quaternion.X, quaternion.Y, quaternion.Z, quaternion.W }
            .Select(BitConverter.SingleToUInt32Bits).ToArray());
    }

    [TestMethod]
    public void XMLScalarVectorAndQuaternionRetainMalformedTupleErrors()
    {
        var parameter = new XElement("hkparam", new XAttribute("name", "value"), "(1 2 3)");
        var xml = new XElement("hkobject", parameter);
        var reader = new XMLDeserializer();

        Assert.ThrowsExactly<IndexOutOfRangeException>(() => reader.ReadVector4(xml, "value"));
        Assert.ThrowsExactly<IndexOutOfRangeException>(() => reader.ReadQuaternion(xml, "value"));

        parameter.Value = "(1 2 3 4) invalid";
        Assert.ThrowsExactly<FormatException>(() => reader.ReadVector4(xml, "value"));
        Assert.ThrowsExactly<FormatException>(() => reader.ReadQuaternion(xml, "value"));
    }

    [TestMethod]
    public void FixedBinaryBytesReadAcrossShortChunksAndRejectATruncatedBuffer()
    {
        var value = new hkpAgent1nSector();
        byte[] record = new byte[16 + value.m_data.Count];
        record[16] = 0xA5;
        record[^1] = 0x7C;
        using var chunked = new SmallChunkStream(record);
        var deserializer = new PackFileDeserializer();

        value.Read(deserializer, new BinaryReaderEx(chunked));

        Assert.AreEqual((byte)0xA5, value.m_data[0]);
        Assert.AreEqual((byte)0x7C, value.m_data[^1]);
        using var truncated = new MemoryStream(new byte[record.Length - 1]);
        Assert.ThrowsExactly<EndOfStreamException>(() => value.Read(deserializer, new BinaryReaderEx(truncated)));
        Assert.AreEqual((byte)0xA5, value.m_data[0]);
        Assert.AreEqual((byte)0x7C, value.m_data[^1]);
    }

    [TestMethod]
    public void FixedBinaryBytesReadWithoutASecondBufferAllocation()
    {
        const int reads = 1000;
        var value = new hkpAgent1nSector();
        using var stream = new MemoryStream(new byte[16 + value.m_data.Count]);
        var reader = new BinaryReaderEx(stream);
        var deserializer = new PackFileDeserializer();
        value.Read(deserializer, reader);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int index = 0; index < reads; index++)
        {
            stream.Position = 0;
            value.Read(deserializer, reader);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.IsLessThan((long)reads * value.m_data.Count, allocated,
            $"Reading {reads} records allocated {allocated:N0} bytes.");
    }

    private sealed class SmallChunkStream(byte[] record) : MemoryStream(record)
    {
        public override int Read(Span<byte> buffer) => base.Read(buffer[..Math.Min(buffer.Length, 7)]);
    }
}
