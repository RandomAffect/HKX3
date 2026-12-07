using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpBroadPhaseHandle Signature: 0x940569dc size: 4 flags: FLAGS_NONE

    // m_id m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 0 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    internal partial class hkpBroadPhaseHandle : IHavokObject, IEquatable<hkpBroadPhaseHandle?>
    {
        [field: HavokValueMember]
        private uint m_id { set; get; }

        public virtual uint Signature { get; internal set; } = 0x940569dc;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_id = br.ReadUInt32();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteUInt32(m_id);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_id = xd.ReadUInt32(xe, nameof(m_id));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_id), m_id);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpBroadPhaseHandle);
        }

        public bool Equals(hkpBroadPhaseHandle? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

