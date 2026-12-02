using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpBvTreeShape Signature: 0xa823d623 size: 40 flags: FLAGS_NONE

    // m_bvTreeType m_class:  Type.TYPE_ENUM Type.TYPE_UINT8 arrSize: 0 offset: 32 flags: FLAGS_NONE enum: BvTreeType
    public partial class hkpBvTreeShape : hkpShape, IEquatable<hkpBvTreeShape?>
    {
        [field: HavokValueMember]
        public byte m_bvTreeType { set; get; }

        public override uint Signature { get; internal set; } = 0xa823d623;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_bvTreeType = br.ReadByte();
            br.Position += 7;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteByte(m_bvTreeType);
            bw.Position += 7;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_bvTreeType = xd.ReadFlag<BvTreeType, byte>(xe, nameof(m_bvTreeType));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteEnum<BvTreeType, byte>(xe, nameof(m_bvTreeType), m_bvTreeType);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpBvTreeShape);
        }

        public bool Equals(hkpBvTreeShape? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

