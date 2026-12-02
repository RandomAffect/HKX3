using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpConstraintMotor Signature: 0x6a44c317 size: 24 flags: FLAGS_NONE

    // m_type m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 16 flags: FLAGS_NONE enum: MotorType
    public partial class hkpConstraintMotor : hkReferencedObject, IEquatable<hkpConstraintMotor?>
    {
        [field: HavokValueMember]
        public sbyte m_type { set; get; }

        public override uint Signature { get; internal set; } = 0x6a44c317;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_type = br.ReadSByte();
            br.Position += 7;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteSByte(m_type);
            bw.Position += 7;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_type = xd.ReadFlag<MotorType, sbyte>(xe, nameof(m_type));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteEnum<MotorType, sbyte>(xe, nameof(m_type), m_type);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpConstraintMotor);
        }

        public bool Equals(hkpConstraintMotor? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

