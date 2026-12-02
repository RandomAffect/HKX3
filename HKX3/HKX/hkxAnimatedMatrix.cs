using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkxAnimatedMatrix Signature: 0x5838e337 size: 40 flags: FLAGS_NONE

    // m_matrices m_class:  Type.TYPE_ARRAY Type.TYPE_MATRIX4 arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_hint m_class:  Type.TYPE_ENUM Type.TYPE_UINT8 arrSize: 0 offset: 32 flags: FLAGS_NONE enum: Hint
    public partial class hkxAnimatedMatrix : hkReferencedObject, IEquatable<hkxAnimatedMatrix?>
    {
        [field: HavokValueMember]
        public IList<Matrix4x4> m_matrices { set; get; } = Array.Empty<Matrix4x4>();
        [field: HavokValueMember]
        public byte m_hint { set; get; }

        public override uint Signature { get; internal set; } = 0x5838e337;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_matrices = des.ReadMatrix4Array(br);
            m_hint = br.ReadByte();
            br.Position += 7;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteMatrix4Array(bw, m_matrices);
            bw.WriteByte(m_hint);
            bw.Position += 7;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_matrices = xd.ReadMatrix4Array(xe, nameof(m_matrices));
            m_hint = xd.ReadFlag<Hint, byte>(xe, nameof(m_hint));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteMatrix4Array(xe, nameof(m_matrices), m_matrices);
            xs.WriteEnum<Hint, byte>(xe, nameof(m_hint), m_hint);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkxAnimatedMatrix);
        }

        public bool Equals(hkxAnimatedMatrix? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

