using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbDetectCloseToGroundModifierInternalState Signature: 0x7b32d942 size: 24 flags: FLAGS_NONE

    // m_isCloseToGround m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkbDetectCloseToGroundModifierInternalState : hkReferencedObject, IEquatable<hkbDetectCloseToGroundModifierInternalState?>
    {
        [field: HavokValueMember]
        public bool m_isCloseToGround { set; get; }

        public override uint Signature { get; internal set; } = 0x7b32d942;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_isCloseToGround = br.ReadBoolean();
            br.Position += 7;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteBoolean(m_isCloseToGround);
            bw.Position += 7;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_isCloseToGround = xd.ReadBoolean(xe, nameof(m_isCloseToGround));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteBoolean(xe, nameof(m_isCloseToGround), m_isCloseToGround);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbDetectCloseToGroundModifierInternalState);
        }

        public bool Equals(hkbDetectCloseToGroundModifierInternalState? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

