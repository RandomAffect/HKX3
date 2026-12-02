using System;
using System.Xml.Linq;

namespace HKX3
{
    // BSSpeedSamplerModifier Signature: 0xd297fda9 size: 96 flags: FLAGS_NONE

    // m_state m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_direction m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 84 flags: FLAGS_NONE enum: 
    // m_goalSpeed m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 88 flags: FLAGS_NONE enum: 
    // m_speedOut m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 92 flags: FLAGS_NONE enum: 
    public partial class BSSpeedSamplerModifier : hkbModifier, IEquatable<BSSpeedSamplerModifier?>
    {
        [field: HavokValueMember]
        public int m_state { set; get; }
        [field: HavokValueMember]
        public float m_direction { set; get; }
        [field: HavokValueMember]
        public float m_goalSpeed { set; get; }
        [field: HavokValueMember]
        public float m_speedOut { set; get; }

        public override uint Signature { get; internal set; } = 0xd297fda9;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_state = br.ReadInt32();
            m_direction = br.ReadSingle();
            m_goalSpeed = br.ReadSingle();
            m_speedOut = br.ReadSingle();
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteInt32(m_state);
            bw.WriteSingle(m_direction);
            bw.WriteSingle(m_goalSpeed);
            bw.WriteSingle(m_speedOut);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_state = xd.ReadInt32(xe, nameof(m_state));
            m_direction = xd.ReadSingle(xe, nameof(m_direction));
            m_goalSpeed = xd.ReadSingle(xe, nameof(m_goalSpeed));
            m_speedOut = xd.ReadSingle(xe, nameof(m_speedOut));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_state), m_state);
            xs.WriteFloat(xe, nameof(m_direction), m_direction);
            xs.WriteFloat(xe, nameof(m_goalSpeed), m_goalSpeed);
            xs.WriteFloat(xe, nameof(m_speedOut), m_speedOut);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as BSSpeedSamplerModifier);
        }

        public bool Equals(BSSpeedSamplerModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

