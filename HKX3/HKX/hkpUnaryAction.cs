using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpUnaryAction Signature: 0x895532c0 size: 56 flags: FLAGS_NONE

    // m_entity m_class: hkpEntity Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    public partial class hkpUnaryAction : hkpAction, IEquatable<hkpUnaryAction?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpEntity? m_entity { set; get; }

        public override uint Signature { get; internal set; } = 0x895532c0;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_entity = des.ReadClassPointer<hkpEntity>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointer(bw, m_entity);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_entity = xd.ReadClassPointer<hkpEntity>(xe, nameof(m_entity));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_entity), m_entity);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpUnaryAction);
        }

        public bool Equals(hkpUnaryAction? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

