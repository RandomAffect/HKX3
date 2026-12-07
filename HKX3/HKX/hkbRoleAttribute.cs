using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbRoleAttribute Signature: 0x3eb2e082 size: 4 flags: FLAGS_NONE

    // m_role m_class:  Type.TYPE_ENUM Type.TYPE_INT16 arrSize: 0 offset: 0 flags: FLAGS_NONE enum: Role
    // m_flags m_class:  Type.TYPE_FLAGS Type.TYPE_INT16 arrSize: 0 offset: 2 flags: FLAGS_NONE enum: RoleFlags
    internal partial class hkbRoleAttribute : IHavokObject, IEquatable<hkbRoleAttribute?>
    {
        [field: HavokValueMember]
        public short m_role { set; get; }
        [field: HavokValueMember]
        public short m_flags { set; get; }

        public virtual uint Signature { get; internal set; } = 0x3eb2e082;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_role = br.ReadInt16();
            m_flags = br.ReadInt16();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteInt16(m_role);
            bw.WriteInt16(m_flags);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_role = xd.ReadFlag<Role, short>(xe, nameof(m_role));
            m_flags = xd.ReadFlag<RoleFlags, short>(xe, nameof(m_flags));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteEnum<Role, short>(xe, nameof(m_role), m_role);
            xs.WriteFlag<RoleFlags, short>(xe, nameof(m_flags), m_flags);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbRoleAttribute);
        }

        public bool Equals(hkbRoleAttribute? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }


        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

