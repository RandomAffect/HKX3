using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpMoppCodeReindexedTerminal Signature: 0x6ed8ac06 size: 8 flags: FLAGS_NONE

    // m_origShapeKey m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_reindexedShapeKey m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    internal partial class hkpMoppCodeReindexedTerminal : IHavokObject, IEquatable<hkpMoppCodeReindexedTerminal?>
    {
        [field: HavokValueMember]
        public uint m_origShapeKey { set; get; }
        [field: HavokValueMember]
        public uint m_reindexedShapeKey { set; get; }

        public virtual uint Signature { get; internal set; } = 0x6ed8ac06;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_origShapeKey = br.ReadUInt32();
            m_reindexedShapeKey = br.ReadUInt32();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteUInt32(m_origShapeKey);
            bw.WriteUInt32(m_reindexedShapeKey);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_origShapeKey = xd.ReadUInt32(xe, nameof(m_origShapeKey));
            m_reindexedShapeKey = xd.ReadUInt32(xe, nameof(m_reindexedShapeKey));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_origShapeKey), m_origShapeKey);
            xs.WriteNumber(xe, nameof(m_reindexedShapeKey), m_reindexedShapeKey);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpMoppCodeReindexedTerminal);
        }

        public bool Equals(hkpMoppCodeReindexedTerminal? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

