using System;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpDashpotAction Signature: 0x50746c6e size: 128 flags: FLAGS_NONE

    // m_point m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 2 offset: 64 flags: FLAGS_NONE enum: 
    // m_strength m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 96 flags: FLAGS_NONE enum: 
    // m_damping m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 100 flags: FLAGS_NONE enum: 
    // m_impulse m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 112 flags: FLAGS_NONE enum: 
    public partial class hkpDashpotAction : hkpBinaryAction, IEquatable<hkpDashpotAction?>
    {
        [field: HavokValueMember]
        public FixedArray<Vector4> m_point { get; } = new(2);
        [field: HavokValueMember]
        public float m_strength { set; get; }
        [field: HavokValueMember]
        public float m_damping { set; get; }
        [field: HavokValueMember]
        public Vector4 m_impulse { set; get; }

        public override uint Signature { set; get; } = 0x50746c6e;

        public override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_point.CopyFrom(des.ReadVector4CStyleArray(br, 2), nameof(m_point));
            m_strength = br.ReadSingle();
            m_damping = br.ReadSingle();
            br.Position += 8;
            m_impulse = br.ReadVector4();
        }

        public override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteVector4CStyleArray(bw, m_point.Storage);
            bw.WriteSingle(m_strength);
            bw.WriteSingle(m_damping);
            bw.Position += 8;
            bw.WriteVector4(m_impulse);
        }

        public override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_point.CopyFrom(xd.ReadVector4CStyleArray(xe, nameof(m_point), 2), nameof(m_point));
            m_strength = xd.ReadSingle(xe, nameof(m_strength));
            m_damping = xd.ReadSingle(xe, nameof(m_damping));
            m_impulse = xd.ReadVector4(xe, nameof(m_impulse));
        }

        public override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteVector4Array(xe, nameof(m_point), m_point.Storage, fixedLength: 2);
            xs.WriteFloat(xe, nameof(m_strength), m_strength);
            xs.WriteFloat(xe, nameof(m_damping), m_damping);
            xs.WriteVector4(xe, nameof(m_impulse), m_impulse);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpDashpotAction);
        }

        public bool Equals(hkpDashpotAction? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

