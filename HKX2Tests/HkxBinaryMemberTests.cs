using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Reflection;

namespace HKX2.Tests
{
    [TestClass]
    public class HkxBinaryMemberTests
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
                    var attribute = field.GetCustomAttribute<HkxBinaryMemberAttribute>();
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
                HkxBinaryMemberKind.Pointer);
            AssertKind<hkbEvaluateHandleModifier>(nameof(hkbEvaluateHandleModifier.m_oldHandle),
                HkxBinaryMemberKind.Inline);
            AssertKind<hkMemoryResourceContainer>("m_parent", HkxBinaryMemberKind.Pointer);
            AssertKind<hkRootLevelContainerNamedVariant>(nameof(hkRootLevelContainerNamedVariant.m_variant),
                HkxBinaryMemberKind.Pointer);
            AssertKind<hkaSkeletonMapper>(nameof(hkaSkeletonMapper.m_mapping), HkxBinaryMemberKind.Inline);
            AssertKind<hkaSkeletonMapperData>(nameof(hkaSkeletonMapperData.m_skeletonA), HkxBinaryMemberKind.Pointer);
        }

        [TestMethod]
        public void ArrayRolesDescribeTheSerializedElements()
        {
            AssertKind<hkaAnimationContainer>(nameof(hkaAnimationContainer.m_animations), HkxBinaryMemberKind.Pointer);
            AssertKind<hkRootLevelContainer>(nameof(hkRootLevelContainer.m_namedVariants), HkxBinaryMemberKind.Inline);
            AssertKind<hkpConstraintInstance>(nameof(hkpConstraintInstance.m_entities), HkxBinaryMemberKind.Pointer);
            AssertKind<hkbGeneratorSyncInfo>(nameof(hkbGeneratorSyncInfo.m_syncPoints), HkxBinaryMemberKind.Inline);
        }

        [TestMethod]
        public void BinaryRolesAreDeclaredOnTheOwningBaseType()
        {
            var declaringType = typeof(hkaSplineCompressedAnimation)
                .GetProperty(nameof(hkaAnimation.m_extractedMotion))!.DeclaringType;

            Assert.AreEqual(typeof(hkaAnimation), declaringType);
            AssertKind<hkaAnimation>(nameof(hkaAnimation.m_extractedMotion), HkxBinaryMemberKind.Pointer);
        }

        [TestMethod]
        public void TypedObjectMembersSkippedByTheWriterAreIgnored()
        {
            AssertKind<hkpEntity>(nameof(hkpEntity.m_constraintsSlave), HkxBinaryMemberKind.Ignored);
        }

        private static void AssertKind<T>(string memberName, HkxBinaryMemberKind expected)
        {
            var attribute = FindField<T>(memberName).GetCustomAttribute<HkxBinaryMemberAttribute>();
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
