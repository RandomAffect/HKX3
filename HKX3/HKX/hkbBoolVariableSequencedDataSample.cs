using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbBoolVariableSequencedDataSample Signature: 0x514763dc size: 8 flags: FLAGS_NONE

    // m_time m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_value m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    internal partial class hkbBoolVariableSequencedDataSample : IHavokObject, IEquatable<hkbBoolVariableSequencedDataSample?>
    {
        [field: HavokValueMember]
        public float m_time { set; get; }
        [field: HavokValueMember]
        public bool m_value { set; get; }

        public virtual uint Signature { get; internal set; } = 0x514763dc;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_time = br.ReadSingle();
            m_value = br.ReadBoolean();
            br.Position += 3;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteSingle(m_time);
            bw.WriteBoolean(m_value);
            bw.Position += 3;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_time = xd.ReadSingle(xe, nameof(m_time));
            m_value = xd.ReadBoolean(xe, nameof(m_value));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteFloat(xe, nameof(m_time), m_time);
            xs.WriteBoolean(xe, nameof(m_value), m_value);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbBoolVariableSequencedDataSample);
        }

        public bool Equals(hkbBoolVariableSequencedDataSample? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

