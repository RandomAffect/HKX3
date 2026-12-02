using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkbCompiledExpressionSet Signature: 0x3a7d76cc size: 56 flags: FLAGS_NONE

    // m_rpn m_class: hkbCompiledExpressionSetToken Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_expressionToRpnIndex m_class:  Type.TYPE_ARRAY Type.TYPE_INT32 arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_numExpressions m_class:  Type.TYPE_INT8 Type.TYPE_VOID arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    public partial class hkbCompiledExpressionSet : hkReferencedObject, IEquatable<hkbCompiledExpressionSet?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkbCompiledExpressionSetToken> m_rpn { set; get; } = Array.Empty<hkbCompiledExpressionSetToken>();
        [field: HavokValueMember]
        public IList<int> m_expressionToRpnIndex { set; get; } = Array.Empty<int>();
        [field: HavokValueMember]
        public sbyte m_numExpressions { set; get; }

        public override uint Signature { get; internal set; } = 0x3a7d76cc;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_rpn = des.ReadClassArray<hkbCompiledExpressionSetToken>(br);
            m_expressionToRpnIndex = des.ReadInt32Array(br);
            m_numExpressions = br.ReadSByte();
            br.Position += 7;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassArray(bw, m_rpn, nameof(m_rpn));
            s.WriteInt32Array(bw, m_expressionToRpnIndex);
            bw.WriteSByte(m_numExpressions);
            bw.Position += 7;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_rpn = xd.ReadClassArray<hkbCompiledExpressionSetToken>(xe, nameof(m_rpn));
            m_expressionToRpnIndex = xd.ReadInt32Array(xe, nameof(m_expressionToRpnIndex));
            m_numExpressions = xd.ReadSByte(xe, nameof(m_numExpressions));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassArray(xe, nameof(m_rpn), m_rpn);
            xs.WriteNumberArray(xe, nameof(m_expressionToRpnIndex), m_expressionToRpnIndex);
            xs.WriteNumber(xe, nameof(m_numExpressions), m_numExpressions);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbCompiledExpressionSet);
        }

        public bool Equals(hkbCompiledExpressionSet? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

