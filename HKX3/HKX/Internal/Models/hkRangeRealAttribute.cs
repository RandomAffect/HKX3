using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkRangeRealAttribute Signature: 0x949db24f size: 16 flags: FLAGS_NONE

    // m_absmin m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_absmax m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    // m_softmin m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_softmax m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 12 flags: FLAGS_NONE enum: 
    internal partial class hkRangeRealAttribute : IHavokObject, IEquatable<hkRangeRealAttribute?>
    {
        [field: HavokValueMember]
        public float m_absmin { set; get; }
        [field: HavokValueMember]
        public float m_absmax { set; get; }
        [field: HavokValueMember]
        public float m_softmin { set; get; }
        [field: HavokValueMember]
        public float m_softmax { set; get; }

        public virtual uint Signature { get; internal set; } = 0x949db24f;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_absmin = br.ReadSingle();
            m_absmax = br.ReadSingle();
            m_softmin = br.ReadSingle();
            m_softmax = br.ReadSingle();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteSingle(m_absmin);
            bw.WriteSingle(m_absmax);
            bw.WriteSingle(m_softmin);
            bw.WriteSingle(m_softmax);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_absmin = xd.ReadSingle(xe, nameof(m_absmin));
            m_absmax = xd.ReadSingle(xe, nameof(m_absmax));
            m_softmin = xd.ReadSingle(xe, nameof(m_softmin));
            m_softmax = xd.ReadSingle(xe, nameof(m_softmax));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteFloat(xe, nameof(m_absmin), m_absmin);
            xs.WriteFloat(xe, nameof(m_absmax), m_absmax);
            xs.WriteFloat(xe, nameof(m_softmin), m_softmin);
            xs.WriteFloat(xe, nameof(m_softmax), m_softmax);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkRangeRealAttribute);
        }

        public bool Equals(hkRangeRealAttribute? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

