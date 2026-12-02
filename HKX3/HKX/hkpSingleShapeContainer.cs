using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpSingleShapeContainer Signature: 0x73aa1d38 size: 16 flags: FLAGS_NONE

    // m_childShape m_class: hkpShape Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    public partial class hkpSingleShapeContainer : hkpShapeContainer, IEquatable<hkpSingleShapeContainer?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpShape? m_childShape { set; get; }

        public override uint Signature { get; internal set; } = 0x73aa1d38;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_childShape = des.ReadClassPointer<hkpShape>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointer(bw, m_childShape);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_childShape = xd.ReadClassPointer<hkpShape>(xe, nameof(m_childShape));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_childShape), m_childShape);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpSingleShapeContainer);
        }

        public bool Equals(hkpSingleShapeContainer? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

