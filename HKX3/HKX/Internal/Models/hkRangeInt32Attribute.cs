using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkRangeInt32Attribute Signature: 0x4846be29 size: 16 flags: FLAGS_NONE

    // m_absmin m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_absmax m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    // m_softmin m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_softmax m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 12 flags: FLAGS_NONE enum: 
    internal partial class hkRangeInt32Attribute : IHavokObject, IEquatable<hkRangeInt32Attribute?>
    {
        [field: HavokValueMember]
        public int m_absmin { set; get; }
        [field: HavokValueMember]
        public int m_absmax { set; get; }
        [field: HavokValueMember]
        public int m_softmin { set; get; }
        [field: HavokValueMember]
        public int m_softmax { set; get; }

        public virtual uint Signature { get; internal set; } = 0x4846be29;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_absmin = br.ReadInt32();
            m_absmax = br.ReadInt32();
            m_softmin = br.ReadInt32();
            m_softmax = br.ReadInt32();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteInt32(m_absmin);
            bw.WriteInt32(m_absmax);
            bw.WriteInt32(m_softmin);
            bw.WriteInt32(m_softmax);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_absmin = xd.ReadInt32(xe, nameof(m_absmin));
            m_absmax = xd.ReadInt32(xe, nameof(m_absmax));
            m_softmin = xd.ReadInt32(xe, nameof(m_softmin));
            m_softmax = xd.ReadInt32(xe, nameof(m_softmax));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_absmin), m_absmin);
            xs.WriteNumber(xe, nameof(m_absmax), m_absmax);
            xs.WriteNumber(xe, nameof(m_softmin), m_softmin);
            xs.WriteNumber(xe, nameof(m_softmax), m_softmax);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkRangeInt32Attribute);
        }

        public bool Equals(hkRangeInt32Attribute? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

