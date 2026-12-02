using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkbMoveCharacterModifier Signature: 0x8f7492a0 size: 112 flags: FLAGS_NONE

    // m_offsetPerSecondMS m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_timeSinceLastModify m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 96 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkbMoveCharacterModifier : hkbModifier, IEquatable<hkbMoveCharacterModifier?>
    {
        [field: HavokValueMember]
        public Vector4 m_offsetPerSecondMS { set; get; }
        [field: HavokValueMember]
        private float m_timeSinceLastModify { set; get; }

        public override uint Signature { get; internal set; } = 0x8f7492a0;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_offsetPerSecondMS = br.ReadVector4();
            m_timeSinceLastModify = br.ReadSingle();
            br.Position += 12;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteVector4(m_offsetPerSecondMS);
            bw.WriteSingle(m_timeSinceLastModify);
            bw.Position += 12;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_offsetPerSecondMS = xd.ReadVector4(xe, nameof(m_offsetPerSecondMS));
            m_timeSinceLastModify = xd.ReadSingle(xe, nameof(m_timeSinceLastModify));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteVector4(xe, nameof(m_offsetPerSecondMS), m_offsetPerSecondMS);
            xs.WriteFloat(xe, nameof(m_timeSinceLastModify), m_timeSinceLastModify);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbMoveCharacterModifier);
        }

        public bool Equals(hkbMoveCharacterModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

