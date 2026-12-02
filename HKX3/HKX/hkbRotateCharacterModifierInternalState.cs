using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbRotateCharacterModifierInternalState Signature: 0xdc40bf4a size: 24 flags: FLAGS_NONE

    // m_angle m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkbRotateCharacterModifierInternalState : hkReferencedObject, IEquatable<hkbRotateCharacterModifierInternalState?>
    {
        [field: HavokValueMember]
        public float m_angle { set; get; }

        public override uint Signature { get; internal set; } = 0xdc40bf4a;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_angle = br.ReadSingle();
            br.Position += 4;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteSingle(m_angle);
            bw.Position += 4;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_angle = xd.ReadSingle(xe, nameof(m_angle));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteFloat(xe, nameof(m_angle), m_angle);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbRotateCharacterModifierInternalState);
        }

        public bool Equals(hkbRotateCharacterModifierInternalState? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

