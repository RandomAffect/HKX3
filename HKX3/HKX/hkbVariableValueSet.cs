using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkbVariableValueSet Signature: 0x27812d8d size: 64 flags: FLAGS_NONE

    // m_wordVariableValues m_class: hkbVariableValue Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_quadVariableValues m_class:  Type.TYPE_ARRAY Type.TYPE_VECTOR4 arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_variantVariableValues m_class: hkReferencedObject Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    public partial class hkbVariableValueSet : hkReferencedObject, IEquatable<hkbVariableValueSet?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkbVariableValue> m_wordVariableValues { set; get; } = Array.Empty<hkbVariableValue>();
        [field: HavokValueMember]
        public IList<Vector4> m_quadVariableValues { set; get; } = Array.Empty<Vector4>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkReferencedObject?> m_variantVariableValues { set; get; } = Array.Empty<hkReferencedObject?>();

        public override uint Signature { get; internal set; } = 0x27812d8d;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_wordVariableValues = des.ReadClassArray<hkbVariableValue>(br);
            m_quadVariableValues = des.ReadVector4Array(br);
            m_variantVariableValues = des.ReadClassPointerArray<hkReferencedObject>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassArray(bw, m_wordVariableValues, nameof(m_wordVariableValues));
            s.WriteVector4Array(bw, m_quadVariableValues);
            s.WriteClassPointerArray(bw, m_variantVariableValues);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_wordVariableValues = xd.ReadClassArray<hkbVariableValue>(xe, nameof(m_wordVariableValues));
            m_quadVariableValues = xd.ReadVector4Array(xe, nameof(m_quadVariableValues));
            m_variantVariableValues = xd.ReadClassPointerArray<hkReferencedObject>(xe, nameof(m_variantVariableValues));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassArray(xe, nameof(m_wordVariableValues), m_wordVariableValues);
            xs.WriteVector4Array(xe, nameof(m_quadVariableValues), m_quadVariableValues);
            xs.WriteClassPointerArray(xe, nameof(m_variantVariableValues), m_variantVariableValues);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbVariableValueSet);
        }

        public bool Equals(hkbVariableValueSet? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

