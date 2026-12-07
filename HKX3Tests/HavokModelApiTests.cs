using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Reflection;

namespace HKX3.Tests;

[TestClass]
public class HavokModelApiTests
{
    [TestMethod]
    public void RawHavokTypesAreNotExported()
    {
        System.Type[] rawTypes =
        [
            typeof(HKXBinaryMemberAttribute), typeof(HKXBinaryMemberKind), typeof(FixedArray<>),
            typeof(AnimationType), typeof(ScalarQuantization), typeof(RotationQuantization),
            typeof(BinaryReaderEx), typeof(BinaryWriterEx), typeof(PackFileSerializer), typeof(PackFileDeserializer),
            typeof(XMLSerializer), typeof(XMLDeserializer), typeof(HKXHeader), typeof(HKXSection), typeof(HKXClassName),
            typeof(Fixup), typeof(LocalFixup), typeof(GlobalFixup), typeof(VirtualFixup),
            typeof(SplineTransformCodec), typeof(SplineRecordLayout), typeof(SplineTrackEncoding), typeof(SplineCompressionOptions)
        ];

        foreach (var type in typeof(PackFile).Assembly.GetExportedTypes())
            Assert.IsFalse(typeof(IHavokObject).IsAssignableFrom(type) || rawTypes.Contains(type), $"{type.FullName} is exported.");
    }

    [TestMethod]
    public void PackFileAndUtilHideTheRawGraph()
    {
        var document = typeof(PackFile);
        Assert.IsTrue(document.IsVisible);
        Assert.IsEmpty(document.GetConstructors());
        foreach (string name in new[] { nameof(PackFile.Header), nameof(PackFile.Root), nameof(PackFile.SortedObjects) })
            Assert.IsNull(document.GetProperty(name), $"PackFile.{name} is public.");

        var operations = typeof(Util);
        Assert.IsNull(operations.GetMethod(nameof(Util.TraverseDepthFirst)));
        foreach (var input in new[] { typeof(Stream), typeof(string) })
        {
            Assert.IsNotNull(operations.GetMethod(nameof(Util.ReadXML), [input]));
            Assert.IsNull(operations.GetMethod(nameof(Util.ReadXML), [input, typeof(HKXHeader)]));
        }
    }

    [TestMethod]
    public void ModelCodecHooksAndSignatureWritesAreInternal()
    {
        const BindingFlags members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        string[] codecMethods =
        [
            nameof(IHavokObject.Read), nameof(IHavokObject.Write),
            nameof(IHavokObject.ReadXML), nameof(IHavokObject.WriteXML)
        ];
        foreach (var type in new[] { typeof(IHavokObject), typeof(hkRootLevelContainer), typeof(hkBaseObject), typeof(hkbNode) })
        {
            foreach (string method in codecMethods)
                Assert.IsTrue(type.GetMethod(method, members)?.IsAssembly == true, $"{type.Name}.{method}");

            var signature = type.GetProperty(nameof(IHavokObject.Signature), members);
            Assert.IsTrue(signature?.GetMethod?.IsPublic == true, $"{type.Name}.Signature getter");
            Assert.IsTrue(signature?.SetMethod?.IsAssembly == true, $"{type.Name}.Signature setter");
        }
    }

    [TestMethod]
    [DataRow(typeof(hkReferencedObject), "m_memSizeAndFlags")]
    [DataRow(typeof(hkReferencedObject), "m_referenceCount")]
    [DataRow(typeof(hkpProperty), "m_alignmentPadding")]
    public void ModelBookkeepingIsPrivate(System.Type modelType, string name)
    {
        const BindingFlags members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var property = modelType.GetProperty(name, members);
        Assert.IsTrue(property?.GetMethod?.IsPrivate == true, $"{name} getter");
        Assert.IsTrue(property?.SetMethod?.IsPrivate == true, $"{name} setter");
    }
}
