using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Reflection;

namespace HKX3.Tests;

[TestClass]
public class HavokModelApiTests
{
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
