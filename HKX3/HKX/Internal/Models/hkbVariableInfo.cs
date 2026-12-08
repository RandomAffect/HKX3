using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbVariableInfo Signature: 0x9e746ba2 size: 6 flags: FLAGS_NONE

    // m_role m_class: hkbRoleAttribute Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_type m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 4 flags: FLAGS_NONE enum: VariableType
    internal partial class hkbVariableInfo : IHavokObject, IEquatable<hkbVariableInfo?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbRoleAttribute m_role { set; get; } = new();
        [field: HavokValueMember]
        public sbyte m_type { set; get; } = default;

        public virtual uint Signature { get; internal set; } = 0x9e746ba2;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_role = new hkbRoleAttribute();
            des.ReadInlineObject(br, m_role, nameof(m_role));
            m_type = br.ReadSByte();
            br.Position += 1;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteInlineObject(bw, m_role, nameof(m_role));
            s.WriteSByte(bw, m_type);
            bw.Position += 1;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_role = xd.ReadClass<hkbRoleAttribute>(xe, nameof(m_role));
            m_type = xd.ReadFlag<VariableType, sbyte>(xe, nameof(m_type));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClass(xe, nameof(m_role), m_role);
            xs.WriteEnum<VariableType, sbyte>(xe, nameof(m_type), m_type);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbVariableInfo);
        }

        public bool Equals(hkbVariableInfo? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

