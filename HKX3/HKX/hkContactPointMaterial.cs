using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkContactPointMaterial Signature: 0x4e32287c size: 16 flags: FLAGS_NONE

    // m_userData m_class:  Type.TYPE_ULONG Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_friction m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_restitution m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 9 flags: FLAGS_NONE enum: 
    // m_maxImpulse m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 10 flags: FLAGS_NONE enum: 
    // m_flags m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 11 flags: FLAGS_NONE enum: 
    internal partial class hkContactPointMaterial : IHavokObject, IEquatable<hkContactPointMaterial?>
    {
        [field: HavokValueMember]
        public ulong m_userData { set; get; }
        [field: HavokValueMember]
        public byte m_friction { set; get; }
        [field: HavokValueMember]
        public byte m_restitution { set; get; }
        [field: HavokValueMember]
        public byte m_maxImpulse { set; get; }
        [field: HavokValueMember]
        public byte m_flags { set; get; }

        public virtual uint Signature { get; internal set; } = 0x4e32287c;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_userData = br.ReadUInt64();
            m_friction = br.ReadByte();
            m_restitution = br.ReadByte();
            m_maxImpulse = br.ReadByte();
            m_flags = br.ReadByte();
            br.Position += 4;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteUInt64(m_userData);
            bw.WriteByte(m_friction);
            bw.WriteByte(m_restitution);
            bw.WriteByte(m_maxImpulse);
            bw.WriteByte(m_flags);
            bw.Position += 4;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_userData = xd.ReadUInt64(xe, nameof(m_userData));
            m_friction = xd.ReadByte(xe, nameof(m_friction));
            m_restitution = xd.ReadByte(xe, nameof(m_restitution));
            m_maxImpulse = xd.ReadByte(xe, nameof(m_maxImpulse));
            m_flags = xd.ReadByte(xe, nameof(m_flags));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_userData), m_userData);
            xs.WriteNumber(xe, nameof(m_friction), m_friction);
            xs.WriteNumber(xe, nameof(m_restitution), m_restitution);
            xs.WriteNumber(xe, nameof(m_maxImpulse), m_maxImpulse);
            xs.WriteNumber(xe, nameof(m_flags), m_flags);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkContactPointMaterial);
        }

        public bool Equals(hkContactPointMaterial? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

