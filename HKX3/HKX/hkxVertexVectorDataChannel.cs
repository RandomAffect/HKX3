using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkxVertexVectorDataChannel Signature: 0x2ea63179 size: 32 flags: FLAGS_NONE

    // m_perVertexVectors m_class:  Type.TYPE_ARRAY Type.TYPE_VECTOR4 arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkxVertexVectorDataChannel : hkReferencedObject, IEquatable<hkxVertexVectorDataChannel?>
    {
        [field: HavokValueMember]
        public IList<Vector4> m_perVertexVectors { set; get; } = Array.Empty<Vector4>();

        public override uint Signature { get; internal set; } = 0x2ea63179;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_perVertexVectors = des.ReadVector4Array(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteVector4Array(bw, m_perVertexVectors);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_perVertexVectors = xd.ReadVector4Array(xe, nameof(m_perVertexVectors));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteVector4Array(xe, nameof(m_perVertexVectors), m_perVertexVectors);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkxVertexVectorDataChannel);
        }

        public bool Equals(hkxVertexVectorDataChannel? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

