using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace HKX3
{
    // hkbEvaluateExpressionModifier Signature: 0xf900f6be size: 112 flags: FLAGS_NONE

    // m_expressions m_class: hkbExpressionDataArray Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_compiledExpressionSet m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 88 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_internalExpressionsData m_class:  Type.TYPE_ARRAY Type.TYPE_VOID arrSize: 0 offset: 96 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    internal partial class hkbEvaluateExpressionModifier : hkbModifier, IEquatable<hkbEvaluateExpressionModifier?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbExpressionDataArray? m_expressions { set; get; }
        private object? m_compiledExpressionSet { set; get; }
        private IList<object> m_internalExpressionsData { set; get; } = Array.Empty<object>();

        /// \brief Lists the ignored compiled expression pointer and internal expression data array in serialization order.
        private static readonly (string Name, bool IsArray)[] s_ignoredCompiledExpressionSlots =
        [
            (nameof(m_compiledExpressionSet), IsArray: false),
            (nameof(m_internalExpressionsData), IsArray: true),
        ];

        public override uint Signature { get; internal set; } = 0xf900f6be;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_expressions = des.ReadClassPointer<hkbExpressionDataArray>(br);
            des.ReadIgnoredSlots(br, s_ignoredCompiledExpressionSlots);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointer(bw, m_expressions);
            s.WriteIgnoredSlots(bw, s_ignoredCompiledExpressionSlots);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_expressions = xd.ReadClassPointer<hkbExpressionDataArray>(xe, nameof(m_expressions));
            xd.ReadIgnoredSlots(xe, s_ignoredCompiledExpressionSlots);
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_expressions), m_expressions);
            xs.WriteIgnoredSlots(xe, s_ignoredCompiledExpressionSlots);
        }

        public bool Equals(hkbEvaluateExpressionModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

