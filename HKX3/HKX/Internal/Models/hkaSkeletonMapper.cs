using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkaSkeletonMapper Signature: 0x12df42a5 size: 144 flags: FLAGS_NONE

    // m_mapping m_class: hkaSkeletonMapperData Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    internal partial class hkaSkeletonMapper : hkReferencedObject, IEquatable<hkaSkeletonMapper?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkaSkeletonMapperData m_mapping { set; get; } = new();

        public override uint Signature { get; internal set; } = 0x12df42a5;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            des.ReadInlineObject(br, m_mapping, nameof(m_mapping));
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteInlineObject(bw, m_mapping, nameof(m_mapping));
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_mapping = xd.ReadClass<hkaSkeletonMapperData>(xe, nameof(m_mapping));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClass<hkaSkeletonMapperData>(xe, nameof(m_mapping), m_mapping);
        }

        public bool Equals(hkaSkeletonMapper? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

