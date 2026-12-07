using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkCustomAttributes Signature: 0xbff19005 size: 16 flags: FLAGS_NONE

    // m_attributes m_class: hkCustomAttributesAttribute Type.TYPE_SIMPLEARRAY Type.TYPE_STRUCT arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    internal partial class hkCustomAttributes : IHavokObject, IEquatable<hkCustomAttributes?>
    {
        private object? m_attributes { set; get; }

        public virtual uint Signature { get; internal set; } = 0xbff19005;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            throw new NotImplementedException("TYPE_SIMPLEARRAY");
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            throw new NotImplementedException("TYPE_SIMPLEARRAY");
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            throw new NotImplementedException("TYPE_SIMPLEARRAY");
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            throw new NotImplementedException("TYPE_SIMPLEARRAY");
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkCustomAttributes);
        }

        public bool Equals(hkCustomAttributes? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

