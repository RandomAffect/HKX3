using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkBitField Signature: 0xda41bd9b size: 24 flags: FLAGS_NONE

    // m_words m_class:  Type.TYPE_ARRAY Type.TYPE_UINT32 arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_numBits m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    internal partial class hkBitField : IHavokObject, IEquatable<hkBitField?>
    {
        [field: HavokValueMember]
        public IList<uint> m_words { set; get; } = Array.Empty<uint>();
        [field: HavokValueMember]
        public int m_numBits { set; get; }

        public virtual uint Signature { get; internal set; } = 0xda41bd9b;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_words = des.ReadUInt32Array(br);
            m_numBits = br.ReadInt32();
            br.Position += 4;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteUInt32Array(bw, m_words);
            bw.WriteInt32(m_numBits);
            bw.Position += 4;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_words = xd.ReadUInt32Array(xe, nameof(m_words));
            m_numBits = xd.ReadInt32(xe, nameof(m_numBits));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumberArray(xe, nameof(m_words), m_words);
            xs.WriteNumber(xe, nameof(m_numBits), m_numBits);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkBitField);
        }

        public bool Equals(hkBitField? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

