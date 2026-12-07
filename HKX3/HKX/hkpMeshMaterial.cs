using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpMeshMaterial Signature: 0x886cde0c size: 4 flags: FLAGS_NONE

    // m_filterInfo m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    internal partial class hkpMeshMaterial : IHavokObject, IEquatable<hkpMeshMaterial?>
    {
        [field: HavokValueMember]
        public uint m_filterInfo { set; get; }

        public virtual uint Signature { get; internal set; } = 0x886cde0c;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_filterInfo = br.ReadUInt32();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteUInt32(m_filterInfo);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_filterInfo = xd.ReadUInt32(xe, nameof(m_filterInfo));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_filterInfo), m_filterInfo);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpMeshMaterial);
        }

        public bool Equals(hkpMeshMaterial? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

