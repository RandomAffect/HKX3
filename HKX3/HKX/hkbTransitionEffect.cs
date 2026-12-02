using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbTransitionEffect Signature: 0x945da157 size: 80 flags: FLAGS_NONE

    // m_selfTransitionMode m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 72 flags: FLAGS_NONE enum: SelfTransitionMode
    // m_eventMode m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 73 flags: FLAGS_NONE enum: EventMode
    // m_defaultEventMode m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 74 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkbTransitionEffect : hkbGenerator, IEquatable<hkbTransitionEffect?>
    {
        [field: HavokValueMember]
        public sbyte m_selfTransitionMode { set; get; }
        [field: HavokValueMember]
        public sbyte m_eventMode { set; get; }
        [field: HavokValueMember]
        private sbyte m_defaultEventMode { set; get; }

        public override uint Signature { get; internal set; } = 0x945da157;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_selfTransitionMode = br.ReadSByte();
            m_eventMode = br.ReadSByte();
            m_defaultEventMode = br.ReadSByte();
            br.Position += 5;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteSByte(m_selfTransitionMode);
            bw.WriteSByte(m_eventMode);
            bw.WriteSByte(m_defaultEventMode);
            bw.Position += 5;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_selfTransitionMode = xd.ReadFlag<SelfTransitionMode, sbyte>(xe, nameof(m_selfTransitionMode));
            m_eventMode = xd.ReadFlag<EventMode, sbyte>(xe, nameof(m_eventMode));
            m_defaultEventMode = xd.ReadSByte(xe, nameof(m_defaultEventMode));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteEnum<SelfTransitionMode, sbyte>(xe, nameof(m_selfTransitionMode), m_selfTransitionMode);
            xs.WriteEnum<EventMode, sbyte>(xe, nameof(m_eventMode), m_eventMode);
            xs.WriteNumber(xe, nameof(m_defaultEventMode), m_defaultEventMode);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbTransitionEffect);
        }

        public bool Equals(hkbTransitionEffect? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

