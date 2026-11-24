using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkPostFinishAttribute Signature: 0x903abb2c size: 8 flags: FLAGS_NONE

    // m_postFinishFunction m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 0 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkPostFinishAttribute : IHavokObject, IEquatable<hkPostFinishAttribute?>
    {
        private object? m_postFinishFunction { set; get; }

        public virtual uint Signature { set; get; } = 0x903abb2c;

        public virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadEmptyPointer(br);
        }

        public virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteVoidPointer(bw);
        }

        public virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            xd.ReadEmptyPointer(xe, nameof(m_postFinishFunction));
        }

        public virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteEmptyPointer(xe, nameof(m_postFinishFunction));
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkPostFinishAttribute);
        }

        public bool Equals(hkPostFinishAttribute? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

