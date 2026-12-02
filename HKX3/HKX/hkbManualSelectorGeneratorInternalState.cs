using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbManualSelectorGeneratorInternalState Signature: 0x492c6137 size: 24 flags: FLAGS_NONE

    // m_currentGeneratorIndex m_class:  Type.TYPE_INT8 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkbManualSelectorGeneratorInternalState : hkReferencedObject, IEquatable<hkbManualSelectorGeneratorInternalState?>
    {
        [field: HavokValueMember]
        public sbyte m_currentGeneratorIndex { set; get; }

        public override uint Signature { get; internal set; } = 0x492c6137;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_currentGeneratorIndex = br.ReadSByte();
            br.Position += 7;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteSByte(m_currentGeneratorIndex);
            bw.Position += 7;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_currentGeneratorIndex = xd.ReadSByte(xe, nameof(m_currentGeneratorIndex));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_currentGeneratorIndex), m_currentGeneratorIndex);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbManualSelectorGeneratorInternalState);
        }

        public bool Equals(hkbManualSelectorGeneratorInternalState? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

