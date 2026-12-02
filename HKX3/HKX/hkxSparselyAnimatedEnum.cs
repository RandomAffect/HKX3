using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkxSparselyAnimatedEnum Signature: 0x68a47b64 size: 56 flags: FLAGS_NONE

    // m_enum m_class: hkxEnum Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    public partial class hkxSparselyAnimatedEnum : hkxSparselyAnimatedInt, IEquatable<hkxSparselyAnimatedEnum?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkxEnum? m_enum { set; get; }

        public override uint Signature { get; internal set; } = 0x68a47b64;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_enum = des.ReadClassPointer<hkxEnum>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointer(bw, m_enum);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_enum = xd.ReadClassPointer<hkxEnum>(xe, nameof(m_enum));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_enum), m_enum);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkxSparselyAnimatedEnum);
        }

        public bool Equals(hkxSparselyAnimatedEnum? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

