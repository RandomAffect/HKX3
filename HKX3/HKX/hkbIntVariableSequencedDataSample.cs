using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbIntVariableSequencedDataSample Signature: 0xbe7ac63c size: 8 flags: FLAGS_NONE

    // m_time m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_value m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    public partial class hkbIntVariableSequencedDataSample : IHavokObject, IEquatable<hkbIntVariableSequencedDataSample?>
    {
        [field: HavokValueMember]
        public float m_time { set; get; }
        [field: HavokValueMember]
        public int m_value { set; get; }

        public virtual uint Signature { set; get; } = 0xbe7ac63c;

        public virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_time = br.ReadSingle();
            m_value = br.ReadInt32();
        }

        public virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteSingle(m_time);
            bw.WriteInt32(m_value);
        }

        public virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_time = xd.ReadSingle(xe, nameof(m_time));
            m_value = xd.ReadInt32(xe, nameof(m_value));
        }

        public virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteFloat(xe, nameof(m_time), m_time);
            xs.WriteNumber(xe, nameof(m_value), m_value);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbIntVariableSequencedDataSample);
        }

        public bool Equals(hkbIntVariableSequencedDataSample? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

