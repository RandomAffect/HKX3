using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkReferencedObject Signature: 0x3b1c1113 size: 16 flags: FLAGS_NONE

    // m_memSizeAndFlags m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 8 flags: SERIALIZE_IGNORED enum: 
    // m_referenceCount m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 10 flags: SERIALIZE_IGNORED enum: 

    public partial class hkReferencedObject : hkBaseObject, IEquatable<hkReferencedObject?>
    {

        [field: HavokValueMember]
        private ushort m_memSizeAndFlags { set; get; } = default;
        [field: HavokValueMember]
        private short m_referenceCount { set; get; } = default;

        public override uint Signature { get; internal set; } = 0x3b1c1113;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {

            base.Read(des, br);
            m_memSizeAndFlags = br.ReadUInt16();
            m_referenceCount = br.ReadInt16();

            if (des.Header.PointerSize == 8) br.Pad(8);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {

            base.Write(s, bw);
            bw.WriteUInt16(m_memSizeAndFlags);
            bw.WriteInt16(m_referenceCount);

            if (s.Header.PointerSize == 8) bw.Pad(8);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_memSizeAndFlags = xd.ReadUInt16(xe, nameof(m_memSizeAndFlags));
            m_referenceCount = xd.ReadInt16(xe, nameof(m_referenceCount));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_memSizeAndFlags), m_memSizeAndFlags);
            xs.WriteNumber(xe, nameof(m_referenceCount), m_referenceCount);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkReferencedObject);
        }

        public bool Equals(hkReferencedObject? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

