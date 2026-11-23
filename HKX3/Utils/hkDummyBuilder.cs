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
            AssemblyBuilder ab = AssemblyBuilder.DefineDynamicAssembly(aName, AssemblyBuilderAccess.Run);
            ModuleBuilder mb = ab.DefineDynamicModule(aName.Name);
            TypeBuilder tb = mb.DefineType(aName.Name, TypeAttributes.Public, dummyType);

            FieldBuilder fbIsDummy = tb.DefineField("m_IsDummy", typeof(bool), FieldAttributes.Public);
            FieldBuilder fbValue = tb.DefineField("m_ConflictValue", typeof(IHavokObject), FieldAttributes.Public);
            var memberAttribute = typeof(HKXBinaryMemberAttribute);
            var constructor = memberAttribute.GetConstructor(new[] { typeof(HKXBinaryMemberKind) })!;
            var replacesBaseFields = memberAttribute.GetProperty(nameof(HKXBinaryMemberAttribute.ReplacesBaseFields))!;
            fbValue.SetCustomAttribute(new CustomAttributeBuilder(constructor, new object[] { HKXBinaryMemberKind.Inline },
                new[] { replacesBaseFields }, new object[] { true }));

            // proxy methods
            var targetReadHKX = targetType.GetMethod("Read");
            var targetWriteHKX = targetType.GetMethod("Write");
            var targetReadXML = targetType.GetMethod(nameof(IHavokObject.ReadXML));
            var targetWriteXML = targetType.GetMethod(nameof(IHavokObject.WriteXML));


            var mReadHKXInfo = dummyType.GetMethod("Read");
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

            var mWriteHKXInfo = dummyType.GetMethod("Write");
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

            var mReadXMLInfo = dummyType.GetMethod(nameof(IHavokObject.ReadXML));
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

            var mWriteXMLInfo = dummyType.GetMethod(nameof(IHavokObject.WriteXML));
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

        public static dynamic CreateDummy<T>(T targetObject, System.Type dummyType) where T : IHavokObject
        {
            var type = CreateDummyType(targetObject.GetType(), dummyType);
            var dummy = (dynamic)Activator.CreateInstance(type);
            dummy.m_ConflictValue = targetObject;
            dummy.m_IsDummy = true;
            dummy.Signature = targetObject.Signature;
            return dummy;
        }
    }
}
