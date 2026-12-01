using System;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpModifierConstraintAtom Signature: 0xb13fef1f size: 48 flags: FLAGS_NONE

    // m_modifierAtomSize m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 16 flags: ALIGN_16|FLAGS_NONE enum: 
    // m_childSize m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 18 flags: FLAGS_NONE enum: 
    // m_child m_class: hkpConstraintAtom Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_pad m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 2 offset: 32 flags: FLAGS_NONE enum: 
    public partial class hkpModifierConstraintAtom : hkpConstraintAtom, IEquatable<hkpModifierConstraintAtom?>
    {
        [field: HavokValueMember]
        public ushort m_modifierAtomSize { set; get; }
        [field: HavokValueMember]
        public ushort m_childSize { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpConstraintAtom? m_child { set; get; }
        [field: HavokValueMember]
        public FixedArray<uint> m_pad { get; } = new(2);

        public override uint Signature { set; get; } = 0xb13fef1f;

        public override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            br.Position += 14;
            m_modifierAtomSize = br.ReadUInt16();
            m_childSize = br.ReadUInt16();
            br.Position += 4;
            m_child = des.ReadClassPointer<hkpConstraintAtom>(br);
            m_pad.CopyFrom(des.ReadUInt32CStyleArray(br, 2), nameof(m_pad));
            br.Position += 8;
        }

        public override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.Position += 14;
            bw.WriteUInt16(m_modifierAtomSize);
            bw.WriteUInt16(m_childSize);
            bw.Position += 4;
            s.WriteClassPointer(bw, m_child);
            s.WriteUInt32CStyleArray(bw, m_pad.Storage);
            bw.Position += 8;
        }

        public override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_modifierAtomSize = xd.ReadUInt16(xe, nameof(m_modifierAtomSize));
            m_childSize = xd.ReadUInt16(xe, nameof(m_childSize));
            m_child = xd.ReadClassPointer<hkpConstraintAtom>(xe, nameof(m_child));
            m_pad.CopyFrom(xd.ReadUInt32CStyleArray(xe, nameof(m_pad), 2), nameof(m_pad));
        }

        public override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_modifierAtomSize), m_modifierAtomSize);
            xs.WriteNumber(xe, nameof(m_childSize), m_childSize);
            xs.WriteClassPointer(xe, nameof(m_child), m_child);
            xs.WriteNumberArray(xe, nameof(m_pad), m_pad.Storage, fixedLength: 2);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpModifierConstraintAtom);
        }

        public bool Equals(hkpModifierConstraintAtom? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

