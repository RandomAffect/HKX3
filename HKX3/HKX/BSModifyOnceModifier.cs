using System;
using System.Xml.Linq;

namespace HKX3
{
    // BSModifyOnceModifier Signature: 0x1e20a97a size: 112 flags: FLAGS_NONE

    // m_pOnActivateModifier m_class: hkbModifier Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 80 flags: ALIGN_16|FLAGS_NONE enum: 
    // m_pOnDeactivateModifier m_class: hkbModifier Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 96 flags: ALIGN_16|FLAGS_NONE enum: 
    public partial class BSModifyOnceModifier : hkbModifier, IEquatable<BSModifyOnceModifier?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbModifier? m_pOnActivateModifier { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbModifier? m_pOnDeactivateModifier { set; get; }

        public override uint Signature { get; internal set; } = 0x1e20a97a;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_pOnActivateModifier = des.ReadClassPointer<hkbModifier>(br);
            br.Position += 8;
            m_pOnDeactivateModifier = des.ReadClassPointer<hkbModifier>(br);
            br.Position += 8;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointer(bw, m_pOnActivateModifier);
            bw.Position += 8;
            s.WriteClassPointer(bw, m_pOnDeactivateModifier);
            bw.Position += 8;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_pOnActivateModifier = xd.ReadClassPointer<hkbModifier>(xe, nameof(m_pOnActivateModifier));
            m_pOnDeactivateModifier = xd.ReadClassPointer<hkbModifier>(xe, nameof(m_pOnDeactivateModifier));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_pOnActivateModifier), m_pOnActivateModifier);
            xs.WriteClassPointer(xe, nameof(m_pOnDeactivateModifier), m_pOnDeactivateModifier);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as BSModifyOnceModifier);
        }

        public bool Equals(BSModifyOnceModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

