using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbSimulationStateInfo Signature: 0xa40822b4 size: 24 flags: FLAGS_NONE

    // m_simulationState m_class:  Type.TYPE_ENUM Type.TYPE_UINT8 arrSize: 0 offset: 16 flags: FLAGS_NONE enum: SimulationState
    public partial class hkbSimulationStateInfo : hkReferencedObject, IEquatable<hkbSimulationStateInfo?>
    {
        [field: HavokValueMember]
        public byte m_simulationState { set; get; }

        public override uint Signature { get; internal set; } = 0xa40822b4;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_simulationState = br.ReadByte();
            br.Position += 7;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteByte(m_simulationState);
            bw.Position += 7;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_simulationState = xd.ReadFlag<SimulationState, byte>(xe, nameof(m_simulationState));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteEnum<SimulationState, byte>(xe, nameof(m_simulationState), m_simulationState);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbSimulationStateInfo);
        }

        public bool Equals(hkbSimulationStateInfo? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

