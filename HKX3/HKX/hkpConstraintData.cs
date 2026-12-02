using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpConstraintData Signature: 0x80559a4e size: 24 flags: FLAGS_NONE

    // m_userData m_class:  Type.TYPE_ULONG Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkpConstraintData : hkReferencedObject, IEquatable<hkpConstraintData?>
    {
        [field: HavokValueMember]
        public ulong m_userData { set; get; }

        public override uint Signature { get; internal set; } = 0x80559a4e;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_userData = br.ReadUInt64();
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteUInt64(m_userData);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_userData = xd.ReadUInt64(xe, nameof(m_userData));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_userData), m_userData);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpConstraintData);
        }

        public bool Equals(hkpConstraintData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

