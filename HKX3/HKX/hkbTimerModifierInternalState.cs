using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbTimerModifierInternalState Signature: 0x83ec2d42 size: 24 flags: FLAGS_NONE

    // m_secondsElapsed m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkbTimerModifierInternalState : hkReferencedObject, IEquatable<hkbTimerModifierInternalState?>
    {
        [field: HavokValueMember]
        public float m_secondsElapsed { set; get; }

        public override uint Signature { get; internal set; } = 0x83ec2d42;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_secondsElapsed = br.ReadSingle();
            br.Position += 4;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteSingle(m_secondsElapsed);
            bw.Position += 4;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_secondsElapsed = xd.ReadSingle(xe, nameof(m_secondsElapsed));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteFloat(xe, nameof(m_secondsElapsed), m_secondsElapsed);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbTimerModifierInternalState);
        }

        public bool Equals(hkbTimerModifierInternalState? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

