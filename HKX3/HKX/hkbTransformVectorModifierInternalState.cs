using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkbTransformVectorModifierInternalState Signature: 0x5ca91c99 size: 32 flags: FLAGS_NONE

    // m_vectorOut m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkbTransformVectorModifierInternalState : hkReferencedObject, IEquatable<hkbTransformVectorModifierInternalState?>
    {
        [field: HavokValueMember]
        public Vector4 m_vectorOut { set; get; }

        public override uint Signature { get; internal set; } = 0x5ca91c99;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_vectorOut = br.ReadVector4();
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteVector4(m_vectorOut);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_vectorOut = xd.ReadVector4(xe, nameof(m_vectorOut));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteVector4(xe, nameof(m_vectorOut), m_vectorOut);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbTransformVectorModifierInternalState);
        }

        public bool Equals(hkbTransformVectorModifierInternalState? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

