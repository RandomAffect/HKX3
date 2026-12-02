using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbStringCondition Signature: 0x5ab50487 size: 24 flags: FLAGS_NONE

    // m_conditionString m_class:  Type.TYPE_STRINGPTR Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkbStringCondition : hkbCondition, IEquatable<hkbStringCondition?>
    {
        [field: HavokValueMember]
        public string? m_conditionString { set; get; } = "";

        public override uint Signature { get; internal set; } = 0x5ab50487;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_conditionString = des.ReadStringPointer(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteStringPointer(bw, m_conditionString);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_conditionString = xd.ReadString(xe, nameof(m_conditionString));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteString(xe, nameof(m_conditionString), m_conditionString);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbStringCondition);
        }

        public bool Equals(hkbStringCondition? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

