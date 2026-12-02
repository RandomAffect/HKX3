using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkbRotateCharacterModifier Signature: 0x877ebc0b size: 128 flags: FLAGS_NONE

    // m_degreesPerSecond m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_speedMultiplier m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 84 flags: FLAGS_NONE enum: 
    // m_axisOfRotation m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 96 flags: FLAGS_NONE enum: 
    // m_angle m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 112 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkbRotateCharacterModifier : hkbModifier, IEquatable<hkbRotateCharacterModifier?>
    {
        [field: HavokValueMember]
        public float m_degreesPerSecond { set; get; }
        [field: HavokValueMember]
        public float m_speedMultiplier { set; get; }
        [field: HavokValueMember]
        public Vector4 m_axisOfRotation { set; get; }
        [field: HavokValueMember]
        private float m_angle { set; get; }

        public override uint Signature { get; internal set; } = 0x877ebc0b;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_degreesPerSecond = br.ReadSingle();
            m_speedMultiplier = br.ReadSingle();
            br.Position += 8;
            m_axisOfRotation = br.ReadVector4();
            m_angle = br.ReadSingle();
            br.Position += 12;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteSingle(m_degreesPerSecond);
            bw.WriteSingle(m_speedMultiplier);
            bw.Position += 8;
            bw.WriteVector4(m_axisOfRotation);
            bw.WriteSingle(m_angle);
            bw.Position += 12;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_degreesPerSecond = xd.ReadSingle(xe, nameof(m_degreesPerSecond));
            m_speedMultiplier = xd.ReadSingle(xe, nameof(m_speedMultiplier));
            m_axisOfRotation = xd.ReadVector4(xe, nameof(m_axisOfRotation));
            m_angle = xd.ReadSingle(xe, nameof(m_angle));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteFloat(xe, nameof(m_degreesPerSecond), m_degreesPerSecond);
            xs.WriteFloat(xe, nameof(m_speedMultiplier), m_speedMultiplier);
            xs.WriteVector4(xe, nameof(m_axisOfRotation), m_axisOfRotation);
            xs.WriteFloat(xe, nameof(m_angle), m_angle);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbRotateCharacterModifier);
        }

        public bool Equals(hkbRotateCharacterModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

