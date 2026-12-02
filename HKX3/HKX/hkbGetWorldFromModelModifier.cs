using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkbGetWorldFromModelModifier Signature: 0x873fc6f7 size: 112 flags: FLAGS_NONE

    // m_translationOut m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_rotationOut m_class:  Type.TYPE_QUATERNION Type.TYPE_VOID arrSize: 0 offset: 96 flags: FLAGS_NONE enum: 
    public partial class hkbGetWorldFromModelModifier : hkbModifier, IEquatable<hkbGetWorldFromModelModifier?>
    {
        [field: HavokValueMember]
        public Vector4 m_translationOut { set; get; }
        [field: HavokValueMember]
        public Quaternion m_rotationOut { set; get; }

        public override uint Signature { get; internal set; } = 0x873fc6f7;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_translationOut = br.ReadVector4();
            m_rotationOut = des.ReadQuaternion(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteVector4(m_translationOut);
            s.WriteQuaternion(bw, m_rotationOut);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_translationOut = xd.ReadVector4(xe, nameof(m_translationOut));
            m_rotationOut = xd.ReadQuaternion(xe, nameof(m_rotationOut));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteVector4(xe, nameof(m_translationOut), m_translationOut);
            xs.WriteQuaternion(xe, nameof(m_rotationOut), m_rotationOut);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbGetWorldFromModelModifier);
        }

        public bool Equals(hkbGetWorldFromModelModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

