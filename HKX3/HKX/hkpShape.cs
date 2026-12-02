using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpShape Signature: 0x666490a1 size: 32 flags: FLAGS_NONE

    // m_userData m_class:  Type.TYPE_ULONG Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_type m_class:  Type.TYPE_ENUM Type.TYPE_UINT32 arrSize: 0 offset: 24 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkpShape : hkReferencedObject, IEquatable<hkpShape?>
    {
        [field: HavokValueMember]
        public ulong m_userData { set; get; }
        [field: HavokValueMember]
        private uint m_type { set; get; }

        public override uint Signature { get; internal set; } = 0x666490a1;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_userData = br.ReadUInt64();
            m_type = br.ReadUInt32();
            br.Position += 4;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteUInt64(m_userData);
            bw.WriteUInt32(m_type);
            bw.Position += 4;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_userData = xd.ReadUInt64(xe, nameof(m_userData));
            m_type = xd.ReadUInt32(xe, nameof(m_type));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_userData), m_userData);
            xs.WriteNumber(xe, nameof(m_type), m_type);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpShape);
        }

        public bool Equals(hkpShape? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

