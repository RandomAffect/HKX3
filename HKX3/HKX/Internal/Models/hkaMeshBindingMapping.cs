using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkaMeshBindingMapping Signature: 0x48aceb75 size: 16 flags: FLAGS_NONE

    // m_mapping m_class:  Type.TYPE_ARRAY Type.TYPE_INT16 arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    internal partial class hkaMeshBindingMapping : IHavokObject, IEquatable<hkaMeshBindingMapping?>
    {
        [field: HavokValueMember]
        public IList<short> m_mapping { set; get; } = Array.Empty<short>();

        public virtual uint Signature { get; internal set; } = 0x48aceb75;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_mapping = des.ReadInt16Array(br);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteInt16Array(bw, m_mapping);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_mapping = xd.ReadInt16Array(xe, nameof(m_mapping));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumberArray(xe, nameof(m_mapping), m_mapping);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkaMeshBindingMapping);
        }

        public bool Equals(hkaMeshBindingMapping? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

