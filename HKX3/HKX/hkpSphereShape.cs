using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpSphereShape Signature: 0x795d9fa size: 56 flags: FLAGS_NONE

    // m_pad16 m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 3 offset: 40 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkpSphereShape : hkpConvexShape, IEquatable<hkpSphereShape?>
    {
        [field: HavokValueMember]
        public FixedArray<uint> m_pad16 { get; } = new(3);

        public override uint Signature { set; get; } = 0x795d9fa;

        public override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_pad16.CopyFrom(des.ReadUInt32CStyleArray(br, 3), nameof(m_pad16));
            br.Position += 4;
        }

        public override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteUInt32CStyleArray(bw, m_pad16.Storage);
            bw.Position += 4;
        }

        public override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_pad16.CopyFrom(xd.ReadUInt32CStyleArray(xe, nameof(m_pad16), 3, allowOmitted: true), nameof(m_pad16));
        }

        public override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumberArray(xe, nameof(m_pad16), m_pad16.Storage, fixedLength: 3);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpSphereShape);
        }

        public bool Equals(hkpSphereShape? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

