using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpSerializedSubTrack1nInfo Signature: 0x10155a size: 40 flags: FLAGS_NONE

    // m_sectorIndex m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_offsetInSector m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 36 flags: FLAGS_NONE enum: 
    public partial class hkpSerializedSubTrack1nInfo : hkpSerializedTrack1nInfo, IEquatable<hkpSerializedSubTrack1nInfo?>
    {
        [field: HavokValueMember]
        public int m_sectorIndex { set; get; }
        [field: HavokValueMember]
        public int m_offsetInSector { set; get; }

        public override uint Signature { get; internal set; } = 0x10155a;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_sectorIndex = br.ReadInt32();
            m_offsetInSector = br.ReadInt32();
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteInt32(m_sectorIndex);
            bw.WriteInt32(m_offsetInSector);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_sectorIndex = xd.ReadInt32(xe, nameof(m_sectorIndex));
            m_offsetInSector = xd.ReadInt32(xe, nameof(m_offsetInSector));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_sectorIndex), m_sectorIndex);
            xs.WriteNumber(xe, nameof(m_offsetInSector), m_offsetInSector);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpSerializedSubTrack1nInfo);
        }

        public bool Equals(hkpSerializedSubTrack1nInfo? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

