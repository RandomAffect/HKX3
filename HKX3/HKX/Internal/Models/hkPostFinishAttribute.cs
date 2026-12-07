using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkPostFinishAttribute Signature: 0x903abb2c size: 8 flags: FLAGS_NONE

    // m_postFinishFunction m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 0 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    internal partial class hkPostFinishAttribute : IHavokObject, IEquatable<hkPostFinishAttribute?>
    {
        private object? m_postFinishFunction { set; get; }

        public virtual uint Signature { get; internal set; } = 0x903abb2c;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadEmptyPointer(br);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteVoidPointer(bw);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            xd.ReadEmptyPointer(xe, nameof(m_postFinishFunction));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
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

