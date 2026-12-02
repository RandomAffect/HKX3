using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpLinMotorConstraintAtom Signature: 0x10312464 size: 24 flags: FLAGS_NONE

    // m_isEnabled m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 2 flags: FLAGS_NONE enum: 
    // m_motorAxis m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 3 flags: FLAGS_NONE enum: 
    // m_initializedOffset m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    // m_previousTargetPositionOffset m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 6 flags: FLAGS_NONE enum: 
    // m_targetPosition m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_motor m_class: hkpConstraintMotor Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkpLinMotorConstraintAtom : hkpConstraintAtom, IEquatable<hkpLinMotorConstraintAtom?>
    {
        [field: HavokValueMember]
        public bool m_isEnabled { set; get; }
        [field: HavokValueMember]
        public byte m_motorAxis { set; get; }
        [field: HavokValueMember]
        public short m_initializedOffset { set; get; }
        [field: HavokValueMember]
        public short m_previousTargetPositionOffset { set; get; }
        [field: HavokValueMember]
        public float m_targetPosition { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpConstraintMotor? m_motor { set; get; }

        public override uint Signature { get; internal set; } = 0x10312464;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_isEnabled = br.ReadBoolean();
            m_motorAxis = br.ReadByte();
            m_initializedOffset = br.ReadInt16();
            m_previousTargetPositionOffset = br.ReadInt16();
            m_targetPosition = br.ReadSingle();
            br.Position += 4;
            m_motor = des.ReadClassPointer<hkpConstraintMotor>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteBoolean(m_isEnabled);
            bw.WriteByte(m_motorAxis);
            bw.WriteInt16(m_initializedOffset);
            bw.WriteInt16(m_previousTargetPositionOffset);
            bw.WriteSingle(m_targetPosition);
            bw.Position += 4;
            s.WriteClassPointer(bw, m_motor);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_isEnabled = xd.ReadBoolean(xe, nameof(m_isEnabled));
            m_motorAxis = xd.ReadByte(xe, nameof(m_motorAxis));
            m_initializedOffset = xd.ReadInt16(xe, nameof(m_initializedOffset));
            m_previousTargetPositionOffset = xd.ReadInt16(xe, nameof(m_previousTargetPositionOffset));
            m_targetPosition = xd.ReadSingle(xe, nameof(m_targetPosition));
            m_motor = xd.ReadClassPointer<hkpConstraintMotor>(xe, nameof(m_motor));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteBoolean(xe, nameof(m_isEnabled), m_isEnabled);
            xs.WriteNumber(xe, nameof(m_motorAxis), m_motorAxis);
            xs.WriteNumber(xe, nameof(m_initializedOffset), m_initializedOffset);
            xs.WriteNumber(xe, nameof(m_previousTargetPositionOffset), m_previousTargetPositionOffset);
            xs.WriteFloat(xe, nameof(m_targetPosition), m_targetPosition);
            xs.WriteClassPointer(xe, nameof(m_motor), m_motor);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpLinMotorConstraintAtom);
        }

        public bool Equals(hkpLinMotorConstraintAtom? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

