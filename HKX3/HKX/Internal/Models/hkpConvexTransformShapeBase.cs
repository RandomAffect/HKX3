using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpConvexTransformShapeBase Signature: 0xfbd72f9 size: 64 flags: FLAGS_NONE

    // m_childShape m_class: hkpSingleShapeContainer Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 40 flags: FLAGS_NONE enum: 
    // m_childShapeSize m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 56 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    internal partial class hkpConvexTransformShapeBase : hkpConvexShape, IEquatable<hkpConvexTransformShapeBase?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpSingleShapeContainer m_childShape { set; get; } = new();
        [field: HavokValueMember]
        private int m_childShapeSize { set; get; }

        public override uint Signature { get; internal set; } = 0xfbd72f9;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            des.ReadInlineObject(br, m_childShape, nameof(m_childShape));
            m_childShapeSize = br.ReadInt32();
            br.Position += 4;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteInlineObject(bw, m_childShape, nameof(m_childShape));
            bw.WriteInt32(m_childShapeSize);
            bw.Position += 4;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_childShape = xd.ReadClass<hkpSingleShapeContainer>(xe, nameof(m_childShape));
            m_childShapeSize = xd.ReadInt32(xe, nameof(m_childShapeSize));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClass<hkpSingleShapeContainer>(xe, nameof(m_childShape), m_childShape);
            xs.WriteNumber(xe, nameof(m_childShapeSize), m_childShapeSize);
        }

        public bool Equals(hkpConvexTransformShapeBase? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

