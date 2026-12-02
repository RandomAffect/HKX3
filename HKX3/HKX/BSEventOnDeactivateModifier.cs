using System;
using System.Xml.Linq;

namespace HKX3
{
    // BSEventOnDeactivateModifier Signature: 0x1062d993 size: 96 flags: FLAGS_NONE

    // m_event m_class: hkbEventProperty Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    public partial class BSEventOnDeactivateModifier : hkbModifier, IEquatable<BSEventOnDeactivateModifier?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbEventProperty m_event { set; get; } = new();

        public override uint Signature { get; internal set; } = 0x1062d993;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_event.Read(des, br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            m_event.Write(s, bw);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_event = xd.ReadClass<hkbEventProperty>(xe, nameof(m_event));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClass<hkbEventProperty>(xe, nameof(m_event), m_event);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as BSEventOnDeactivateModifier);
        }

        public bool Equals(BSEventOnDeactivateModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

