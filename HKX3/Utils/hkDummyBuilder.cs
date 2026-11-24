using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

namespace HKX3.Utils
{
    public static class hkDummyBuilder
    {
        public static Dictionary<(System.Type, System.Type), System.Type> ClassCache { get; set; } = new();
        public static System.Type CreateDummyType(System.Type targetType, System.Type dummyType)
        {
            if (ClassCache.TryGetValue((targetType, dummyType), out var cachedDummy))
                return cachedDummy;

            AssemblyName aName = new(targetType.Name);
            string name = aName.Name ??
                throw new NotSupportedException($"Havok type '{targetType}' has no proxy assembly name.");
            AssemblyBuilder ab = AssemblyBuilder.DefineDynamicAssembly(aName, AssemblyBuilderAccess.Run);
            ModuleBuilder mb = ab.DefineDynamicModule(name);
            TypeBuilder tb = mb.DefineType(name, TypeAttributes.Public, dummyType);

            FieldBuilder fbIsDummy = tb.DefineField("m_IsDummy", typeof(bool), FieldAttributes.Public);
            FieldBuilder fbValue = tb.DefineField("m_ConflictValue", typeof(IHavokObject), FieldAttributes.Public);
            var memberAttribute = typeof(HKXBinaryMemberAttribute);
            var constructor = memberAttribute.GetConstructor(new[] { typeof(HKXBinaryMemberKind) })!;
            var replacesBaseFields = memberAttribute.GetProperty(nameof(HKXBinaryMemberAttribute.ReplacesBaseFields))!;
            fbValue.SetCustomAttribute(new CustomAttributeBuilder(constructor, new object[] { HKXBinaryMemberKind.Inline },
                new[] { replacesBaseFields }, new object[] { true }));

            // proxy methods
            var targetReadHKX = RequireProxyMethod(targetType, nameof(IHavokObject.Read));
            var targetWriteHKX = RequireProxyMethod(targetType, nameof(IHavokObject.Write));
            var targetReadXML = RequireProxyMethod(targetType, nameof(IHavokObject.ReadXML));
            var targetWriteXML = RequireProxyMethod(targetType, nameof(IHavokObject.WriteXML));

            var mReadHKXInfo = RequireProxyMethod(dummyType, nameof(IHavokObject.Read));
            var mReadHKXBody = tb.DefineMethod(mReadHKXInfo.Name,
                MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.ReuseSlot | MethodAttributes.HideBySig, mReadHKXInfo.ReturnType, mReadHKXInfo.GetParameters().Select(t => t.ParameterType).ToArray());

            var readHKXIl = mReadHKXBody.GetILGenerator();
            readHKXIl.Emit(OpCodes.Nop);
            readHKXIl.Emit(OpCodes.Ldarg_0);
            readHKXIl.Emit(OpCodes.Ldfld, fbValue);
            readHKXIl.Emit(OpCodes.Ldarg_1);
            readHKXIl.Emit(OpCodes.Ldarg_2);
            readHKXIl.Emit(OpCodes.Callvirt, targetReadHKX);
            readHKXIl.Emit(OpCodes.Nop);
            readHKXIl.Emit(OpCodes.Ret);

            var mWriteHKXInfo = RequireProxyMethod(dummyType, nameof(IHavokObject.Write));
            var mWriteHKXBody = tb.DefineMethod(mWriteHKXInfo.Name,
                MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.ReuseSlot | MethodAttributes.HideBySig, mWriteHKXInfo.ReturnType, mWriteHKXInfo.GetParameters().Select(t => t.ParameterType).ToArray());

            var writeHKXIl = mWriteHKXBody.GetILGenerator();
            writeHKXIl.Emit(OpCodes.Nop);
            writeHKXIl.Emit(OpCodes.Ldarg_0);
            writeHKXIl.Emit(OpCodes.Ldfld, fbValue);
            writeHKXIl.Emit(OpCodes.Ldarg_1);
            writeHKXIl.Emit(OpCodes.Ldarg_2);
            writeHKXIl.Emit(OpCodes.Callvirt, targetWriteHKX);
            writeHKXIl.Emit(OpCodes.Nop);
            writeHKXIl.Emit(OpCodes.Ret);

            var mReadXMLInfo = RequireProxyMethod(dummyType, nameof(IHavokObject.ReadXML));
            var mReadXMLBody = tb.DefineMethod(mReadXMLInfo.Name,
                MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.ReuseSlot | MethodAttributes.HideBySig, mReadXMLInfo.ReturnType, mReadXMLInfo.GetParameters().Select(t => t.ParameterType).ToArray());

            var readXMLIl = mReadXMLBody.GetILGenerator();
            readXMLIl.Emit(OpCodes.Nop);
            readXMLIl.Emit(OpCodes.Ldarg_0);
            readXMLIl.Emit(OpCodes.Ldfld, fbValue);
            readXMLIl.Emit(OpCodes.Ldarg_1);
            readXMLIl.Emit(OpCodes.Ldarg_2);
            readXMLIl.Emit(OpCodes.Callvirt, targetReadXML);
            readXMLIl.Emit(OpCodes.Nop);
            readXMLIl.Emit(OpCodes.Ret);

            var mWriteXMLInfo = RequireProxyMethod(dummyType, nameof(IHavokObject.WriteXML));
            var mWriteXMLBody = tb.DefineMethod(mWriteXMLInfo.Name,
                MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.ReuseSlot | MethodAttributes.HideBySig, mWriteXMLInfo.ReturnType, mWriteXMLInfo.GetParameters().Select(t => t.ParameterType).ToArray());

            var writeXMLIl = mWriteXMLBody.GetILGenerator();
            writeXMLIl.Emit(OpCodes.Nop);
            writeXMLIl.Emit(OpCodes.Ldarg_0);
            writeXMLIl.Emit(OpCodes.Ldfld, fbValue);
            writeXMLIl.Emit(OpCodes.Ldarg_1);
            writeXMLIl.Emit(OpCodes.Ldarg_2);
            writeXMLIl.Emit(OpCodes.Callvirt, targetWriteXML);
            writeXMLIl.Emit(OpCodes.Nop);
            writeXMLIl.Emit(OpCodes.Ret);


            System.Type dummy = tb.CreateType();
            ClassCache.Add((targetType, dummyType), dummy);
            return dummy;
        }

        /// \brief Resolves the public method needed by a Havok proxy.
        private static MethodInfo RequireProxyMethod(System.Type type, string name)
        {
            return type.GetMethod(name) ??
                throw new NotSupportedException($"Havok type '{type}' does not expose the '{name}' method required by its proxy.");
        }

        public static dynamic CreateDummy<T>(T targetObject, System.Type dummyType) where T : IHavokObject
        {
            var type = CreateDummyType(targetObject.GetType(), dummyType);
            dynamic dummy = Activator.CreateInstance(type) ??
                throw new NotSupportedException($"Havok proxy '{type}' could not be instantiated.");
            dummy.m_ConflictValue = targetObject;
            dummy.m_IsDummy = true;
            dummy.Signature = targetObject.Signature;
            return dummy;
        }
    }
}
