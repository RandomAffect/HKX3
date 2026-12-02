using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbEventDrivenModifierInternalState Signature: 0xd14bf000 size: 24 flags: FLAGS_NONE

    // m_isActive m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkbEventDrivenModifierInternalState : hkReferencedObject, IEquatable<hkbEventDrivenModifierInternalState?>
    {
        [field: HavokValueMember]
        public bool m_isActive { set; get; }

        public override uint Signature { get; internal set; } = 0xd14bf000;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_isActive = br.ReadBoolean();
            br.Position += 7;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteBoolean(m_isActive);
            bw.Position += 7;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_isActive = xd.ReadBoolean(xe, nameof(m_isActive));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteBoolean(xe, nameof(m_isActive), m_isActive);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbEventDrivenModifierInternalState);
        }

        public bool Equals(hkbEventDrivenModifierInternalState? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

