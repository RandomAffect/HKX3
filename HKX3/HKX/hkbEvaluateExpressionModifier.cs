using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace HKX3
{
    // hkbEvaluateExpressionModifier Signature: 0xf900f6be size: 112 flags: FLAGS_NONE

    // m_expressions m_class: hkbExpressionDataArray Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_compiledExpressionSet m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 88 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_internalExpressionsData m_class:  Type.TYPE_ARRAY Type.TYPE_VOID arrSize: 0 offset: 96 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkbEvaluateExpressionModifier : hkbModifier, IEquatable<hkbEvaluateExpressionModifier?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbExpressionDataArray? m_expressions { set; get; }
        private object? m_compiledExpressionSet { set; get; }
        private IList<object> m_internalExpressionsData { set; get; } = Array.Empty<object>();

        public override uint Signature { get; internal set; } = 0xf900f6be;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_expressions = des.ReadClassPointer<hkbExpressionDataArray>(br);
            des.ReadEmptyPointer(br);
            des.ReadEmptyArray(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointer(bw, m_expressions);
            s.WriteVoidPointer(bw);
            s.WriteVoidArray(bw);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_expressions = xd.ReadClassPointer<hkbExpressionDataArray>(xe, nameof(m_expressions));
            xd.ReadEmptyPointer(xe, nameof(m_compiledExpressionSet));
            xd.ReadEmptyArray(xe, nameof(m_internalExpressionsData));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_expressions), m_expressions);
            xs.WriteEmptyPointer(xe, nameof(m_compiledExpressionSet));
            xs.WriteEmptyArray(xe, nameof(m_internalExpressionsData));
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbEvaluateExpressionModifier);
        }

        public bool Equals(hkbEvaluateExpressionModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

