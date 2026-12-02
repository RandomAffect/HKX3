using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbMoveCharacterModifierInternalState Signature: 0x28f67ba0 size: 24 flags: FLAGS_NONE

    // m_timeSinceLastModify m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkbMoveCharacterModifierInternalState : hkReferencedObject, IEquatable<hkbMoveCharacterModifierInternalState?>
    {
        [field: HavokValueMember]
        public float m_timeSinceLastModify { set; get; }

        public override uint Signature { get; internal set; } = 0x28f67ba0;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_timeSinceLastModify = br.ReadSingle();
            br.Position += 4;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteSingle(m_timeSinceLastModify);
            bw.Position += 4;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_timeSinceLastModify = xd.ReadSingle(xe, nameof(m_timeSinceLastModify));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteFloat(xe, nameof(m_timeSinceLastModify), m_timeSinceLastModify);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbMoveCharacterModifierInternalState);
        }

        public bool Equals(hkbMoveCharacterModifierInternalState? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

