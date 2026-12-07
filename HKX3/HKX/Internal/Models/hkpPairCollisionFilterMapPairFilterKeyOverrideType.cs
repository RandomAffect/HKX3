using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpPairCollisionFilterMapPairFilterKeyOverrideType Signature: 0x36195969 size: 16 flags: FLAGS_NONE

    // m_elem m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 0 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_numElems m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_hashMod m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 12 flags: FLAGS_NONE enum: 
    internal partial class hkpPairCollisionFilterMapPairFilterKeyOverrideType : IHavokObject, IEquatable<hkpPairCollisionFilterMapPairFilterKeyOverrideType?>
    {
        private object? m_elem { set; get; }
        [field: HavokValueMember]
        private int m_numElems { set; get; }
        [field: HavokValueMember]
        private int m_hashMod { set; get; }

        public virtual uint Signature { get; internal set; } = 0x36195969;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadEmptyPointer(br);
            m_numElems = br.ReadInt32();
            m_hashMod = br.ReadInt32();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteVoidPointer(bw);
            bw.WriteInt32(m_numElems);
            bw.WriteInt32(m_hashMod);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            xd.ReadEmptyPointer(xe, nameof(m_elem));
            m_numElems = xd.ReadInt32(xe, nameof(m_numElems));
            m_hashMod = xd.ReadInt32(xe, nameof(m_hashMod));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteEmptyPointer(xe, nameof(m_elem));
            xs.WriteNumber(xe, nameof(m_numElems), m_numElems);
            xs.WriteNumber(xe, nameof(m_hashMod), m_hashMod);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpPairCollisionFilterMapPairFilterKeyOverrideType);
        }

        public bool Equals(hkpPairCollisionFilterMapPairFilterKeyOverrideType? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

