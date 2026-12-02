using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkaSkeletonMapper Signature: 0x12df42a5 size: 144 flags: FLAGS_NONE

    // m_mapping m_class: hkaSkeletonMapperData Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkaSkeletonMapper : hkReferencedObject, IEquatable<hkaSkeletonMapper?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkaSkeletonMapperData m_mapping { set; get; } = new();

        public override uint Signature { get; internal set; } = 0x12df42a5;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_mapping.Read(des, br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            m_mapping.Write(s, bw);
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

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkaSkeletonMapper);
        }

        public bool Equals(hkaSkeletonMapper? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

