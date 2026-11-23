using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Reflection;

namespace HKX3.Tests
{
    [TestClass]
    public class HKXBinaryMemberTests
    {
        private const BindingFlags DeclaredFields = BindingFlags.Instance | BindingFlags.Public
            | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        [TestMethod]
        public void HavokObjectFieldsHaveExplicitBinaryRoles()
        {
            var havokObjectType = typeof(IHavokObject);
            foreach (var type in havokObjectType.Assembly.GetTypes().Where(havokObjectType.IsAssignableFrom))
            {
                foreach (var field in type.GetFields(DeclaredFields))
                {
                    var fieldType = field.FieldType;
                    var carriesHavokObjects = havokObjectType.IsAssignableFrom(fieldType)
                        || typeof(IEnumerable<IHavokObject>).IsAssignableFrom(fieldType);
                    var attribute = field.GetCustomAttribute<HKXBinaryMemberAttribute>();
                    var memberName = $"{type.Name}.{field.Name}";
                    Assert.AreEqual(carriesHavokObjects, attribute is not null, $"Binary role presence for {memberName}.");
                    if (attribute is not null)
                        Assert.IsTrue(Enum.IsDefined(attribute.Kind), $"Invalid binary role for {memberName}.");
                }
            }
        }

        [TestMethod]
        public void ScalarRolesFollowHowEachMemberIsWritten()
        {
            AssertKind<hkbEvaluateHandleModifier>(nameof(hkbEvaluateHandleModifier.m_handle),
                HKXBinaryMemberKind.Pointer);
            AssertKind<hkbEvaluateHandleModifier>(nameof(hkbEvaluateHandleModifier.m_oldHandle),
                HKXBinaryMemberKind.Inline);
            AssertKind<hkMemoryResourceContainer>("m_parent", HKXBinaryMemberKind.Pointer);
            AssertKind<hkRootLevelContainerNamedVariant>(nameof(hkRootLevelContainerNamedVariant.m_variant),
                HKXBinaryMemberKind.Pointer);
            AssertKind<hkaSkeletonMapper>(nameof(hkaSkeletonMapper.m_mapping), HKXBinaryMemberKind.Inline);
            AssertKind<hkaSkeletonMapperData>(nameof(hkaSkeletonMapperData.m_skeletonA), HKXBinaryMemberKind.Pointer);
        }

        [TestMethod]
        public void ArrayRolesDescribeTheSerializedElements()
        {
            AssertKind<hkaAnimationContainer>(nameof(hkaAnimationContainer.m_animations), HKXBinaryMemberKind.Pointer);
            AssertKind<hkRootLevelContainer>(nameof(hkRootLevelContainer.m_namedVariants), HKXBinaryMemberKind.Inline);
            AssertKind<hkpConstraintInstance>(nameof(hkpConstraintInstance.m_entities), HKXBinaryMemberKind.Pointer);
            AssertKind<hkbGeneratorSyncInfo>(nameof(hkbGeneratorSyncInfo.m_syncPoints), HKXBinaryMemberKind.Inline);
        }

        [TestMethod]
        public void BinaryRolesAreDeclaredOnTheOwningBaseType()
        {
            var declaringType = typeof(hkaSplineCompressedAnimation)
                .GetProperty(nameof(hkaAnimation.m_extractedMotion))!.DeclaringType;

            Assert.AreEqual(typeof(hkaAnimation), declaringType);
            AssertKind<hkaAnimation>(nameof(hkaAnimation.m_extractedMotion), HKXBinaryMemberKind.Pointer);
        }

        [TestMethod]
        public void TypedObjectMembersSkippedByTheWriterArePrivateAndIgnored()
        {
            const string memberName = "m_constraintsSlave";
            var property = typeof(hkpEntity).GetProperty(memberName, DeclaredFields);

            Assert.IsNotNull(property);
            Assert.IsTrue(property.GetMethod?.IsPrivate == true);
            Assert.IsTrue(property.SetMethod?.IsPrivate == true);
            AssertKind<hkpEntity>(memberName, HKXBinaryMemberKind.Ignored);
        }

        private static void AssertKind<T>(string memberName, HKXBinaryMemberKind expected)
        {
            var attribute = FindField<T>(memberName).GetCustomAttribute<HKXBinaryMemberAttribute>();
            Assert.IsNotNull(attribute, $"Missing binary role for {typeof(T).Name}.{memberName}.");
            Assert.AreEqual(expected, attribute!.Kind, $"Binary role for {typeof(T).Name}.{memberName}.");
        }

        private static FieldInfo FindField<T>(string memberName)
        {
            var field = typeof(T).GetField(memberName, DeclaredFields)
                ?? typeof(T).GetField($"<{memberName}>k__BackingField", DeclaredFields);
            Assert.IsNotNull(field, $"Missing field {typeof(T).Name}.{memberName}.");
            return field!;
        }
    }
}
