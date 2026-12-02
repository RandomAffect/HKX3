using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbSimulationControlCommand Signature: 0x2a241367 size: 24 flags: FLAGS_NONE

    // m_command m_class:  Type.TYPE_ENUM Type.TYPE_UINT8 arrSize: 0 offset: 16 flags: FLAGS_NONE enum: SimulationControlCommand
    public partial class hkbSimulationControlCommand : hkReferencedObject, IEquatable<hkbSimulationControlCommand?>
    {
        [field: HavokValueMember]
        public byte m_command { set; get; }

        public override uint Signature { get; internal set; } = 0x2a241367;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_command = br.ReadByte();
            br.Position += 7;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteByte(m_command);
            bw.Position += 7;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_command = xd.ReadFlag<SimulationControlCommand, byte>(xe, nameof(m_command));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteEnum<SimulationControlCommand, byte>(xe, nameof(m_command), m_command);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbSimulationControlCommand);
        }

        public bool Equals(hkbSimulationControlCommand? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

