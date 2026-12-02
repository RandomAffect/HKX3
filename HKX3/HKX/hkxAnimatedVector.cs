using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkxAnimatedVector Signature: 0x34b1a197 size: 40 flags: FLAGS_NONE

    // m_vectors m_class:  Type.TYPE_ARRAY Type.TYPE_VECTOR4 arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_hint m_class:  Type.TYPE_ENUM Type.TYPE_UINT8 arrSize: 0 offset: 32 flags: FLAGS_NONE enum: Hint
    public partial class hkxAnimatedVector : hkReferencedObject, IEquatable<hkxAnimatedVector?>
    {
        [field: HavokValueMember]
        public IList<Vector4> m_vectors { set; get; } = Array.Empty<Vector4>();
        [field: HavokValueMember]
        public byte m_hint { set; get; }

        public override uint Signature { get; internal set; } = 0x34b1a197;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_vectors = des.ReadVector4Array(br);
            m_hint = br.ReadByte();
            br.Position += 7;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteVector4Array(bw, m_vectors);
            bw.WriteByte(m_hint);
            bw.Position += 7;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_vectors = xd.ReadVector4Array(xe, nameof(m_vectors));
            m_hint = xd.ReadFlag<Hint, byte>(xe, nameof(m_hint));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteVector4Array(xe, nameof(m_vectors), m_vectors);
            xs.WriteEnum<Hint, byte>(xe, nameof(m_hint), m_hint);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkxAnimatedVector);
        }

        public bool Equals(hkxAnimatedVector? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

