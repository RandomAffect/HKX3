using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpBinaryAction Signature: 0xc00f3403 size: 64 flags: FLAGS_NONE

    // m_entityA m_class: hkpEntity Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    // m_entityB m_class: hkpEntity Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 56 flags: FLAGS_NONE enum: 
    public partial class hkpBinaryAction : hkpAction, IEquatable<hkpBinaryAction?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpEntity? m_entityA { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpEntity? m_entityB { set; get; }

        public override uint Signature { get; internal set; } = 0xc00f3403;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_entityA = des.ReadClassPointer<hkpEntity>(br);
            m_entityB = des.ReadClassPointer<hkpEntity>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointer(bw, m_entityA);
            s.WriteClassPointer(bw, m_entityB);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_entityA = xd.ReadClassPointer<hkpEntity>(xe, nameof(m_entityA));
            m_entityB = xd.ReadClassPointer<hkpEntity>(xe, nameof(m_entityB));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_entityA), m_entityA);
            xs.WriteClassPointer(xe, nameof(m_entityB), m_entityB);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpBinaryAction);
        }

        public bool Equals(hkpBinaryAction? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

