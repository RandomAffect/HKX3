using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpGenericConstraintDataScheme Signature: 0x11fd6f6c size: 80 flags: FLAGS_NONE

    // m_info m_class: hkpGenericConstraintDataSchemeConstraintInfo Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 0 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_data m_class:  Type.TYPE_ARRAY Type.TYPE_VECTOR4 arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_commands m_class:  Type.TYPE_ARRAY Type.TYPE_INT32 arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_modifiers m_class:  Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 48 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_motors m_class: hkpConstraintMotor Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 64 flags: FLAGS_NONE enum: 
    internal partial class hkpGenericConstraintDataScheme : IHavokObject, IEquatable<hkpGenericConstraintDataScheme?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpGenericConstraintDataSchemeConstraintInfo m_info { set; get; } = new();
        [field: HavokValueMember]
        public IList<Vector4> m_data { set; get; } = Array.Empty<Vector4>();
        [field: HavokValueMember]
        public IList<int> m_commands { set; get; } = Array.Empty<int>();
        private IList<object> m_modifiers { set; get; } = Array.Empty<object>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkpConstraintMotor?> m_motors { set; get; } = Array.Empty<hkpConstraintMotor?>();

        public virtual uint Signature { get; internal set; } = 0x11fd6f6c;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadInlineObject(br, m_info, nameof(m_info));
            m_data = des.ReadVector4Array(br);
            m_commands = des.ReadInt32Array(br);
            des.ReadEmptyArray(br);
            m_motors = des.ReadClassPointerArray<hkpConstraintMotor>(br);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteInlineObject(bw, m_info, nameof(m_info));
            s.WriteVector4Array(bw, m_data);
            s.WriteInt32Array(bw, m_commands);
            s.WriteVoidArray(bw);
            s.WriteClassPointerArray(bw, m_motors);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_info = xd.ReadClass<hkpGenericConstraintDataSchemeConstraintInfo>(xe, nameof(m_info));
            m_data = xd.ReadVector4Array(xe, nameof(m_data));
            m_commands = xd.ReadInt32Array(xe, nameof(m_commands));
            xd.ReadEmptyArray(xe, nameof(m_modifiers));
            m_motors = xd.ReadClassPointerArray<hkpConstraintMotor>(xe, nameof(m_motors));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClass(xe, nameof(m_info), m_info);
            xs.WriteVector4Array(xe, nameof(m_data), m_data);
            xs.WriteNumberArray(xe, nameof(m_commands), m_commands);
            xs.WriteEmptyArray(xe, nameof(m_modifiers));
            xs.WriteClassPointerArray(xe, nameof(m_motors), m_motors);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpGenericConstraintDataScheme);
        }

        public bool Equals(hkpGenericConstraintDataScheme? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

