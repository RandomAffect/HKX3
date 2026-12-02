using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkbManualSelectorGenerator Signature: 0xd932fab8 size: 96 flags: FLAGS_NONE

    // m_generators m_class: hkbGenerator Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 72 flags: FLAGS_NONE enum: 
    // m_selectedGeneratorIndex m_class:  Type.TYPE_INT8 Type.TYPE_VOID arrSize: 0 offset: 88 flags: FLAGS_NONE enum: 
    // m_currentGeneratorIndex m_class:  Type.TYPE_INT8 Type.TYPE_VOID arrSize: 0 offset: 89 flags: FLAGS_NONE enum: 
    public partial class hkbManualSelectorGenerator : hkbGenerator, IEquatable<hkbManualSelectorGenerator?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkbGenerator?> m_generators { set; get; } = Array.Empty<hkbGenerator?>();
        [field: HavokValueMember]
        public sbyte m_selectedGeneratorIndex { set; get; }
        [field: HavokValueMember]
        private sbyte m_currentGeneratorIndex { set; get; }

        public override uint Signature { get; internal set; } = 0xd932fab8;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_generators = des.ReadClassPointerArray<hkbGenerator>(br);
            m_selectedGeneratorIndex = br.ReadSByte();
            m_currentGeneratorIndex = br.ReadSByte();
            br.Position += 6;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointerArray(bw, m_generators);
            bw.WriteSByte(m_selectedGeneratorIndex);
            bw.WriteSByte(m_currentGeneratorIndex);
            bw.Position += 6;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_generators = xd.ReadClassPointerArray<hkbGenerator>(xe, nameof(m_generators));
            m_selectedGeneratorIndex = xd.ReadSByte(xe, nameof(m_selectedGeneratorIndex));
            m_currentGeneratorIndex = xd.ReadSByte(xe, nameof(m_currentGeneratorIndex));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointerArray(xe, nameof(m_generators), m_generators);
            xs.WriteNumber(xe, nameof(m_selectedGeneratorIndex), m_selectedGeneratorIndex);
            xs.WriteNumber(xe, nameof(m_currentGeneratorIndex), m_currentGeneratorIndex);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbManualSelectorGenerator);
        }

        public bool Equals(hkbManualSelectorGenerator? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

