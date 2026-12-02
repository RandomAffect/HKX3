using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbExpressionCondition Signature: 0x1c3c1045 size: 32 flags: FLAGS_NONE

    // m_expression m_class:  Type.TYPE_STRINGPTR Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_compiledExpressionSet m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 24 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkbExpressionCondition : hkbCondition, IEquatable<hkbExpressionCondition?>
    {
        [field: HavokValueMember]
        public string? m_expression { set; get; } = "";
        private object? m_compiledExpressionSet { set; get; }

        public override uint Signature { get; internal set; } = 0x1c3c1045;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_expression = des.ReadStringPointer(br);
            des.ReadEmptyPointer(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteStringPointer(bw, m_expression);
            s.WriteVoidPointer(bw);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_expression = xd.ReadString(xe, nameof(m_expression));
            xd.ReadEmptyPointer(xe, nameof(m_compiledExpressionSet));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteString(xe, nameof(m_expression), m_expression);
            xs.WriteEmptyPointer(xe, nameof(m_compiledExpressionSet));
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbExpressionCondition);
        }

        public bool Equals(hkbExpressionCondition? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

