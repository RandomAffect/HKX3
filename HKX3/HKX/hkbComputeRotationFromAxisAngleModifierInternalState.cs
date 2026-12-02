using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkbComputeRotationFromAxisAngleModifierInternalState Signature: 0x71cd1eb0 size: 32 flags: FLAGS_NONE

    // m_rotationOut m_class:  Type.TYPE_QUATERNION Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkbComputeRotationFromAxisAngleModifierInternalState : hkReferencedObject, IEquatable<hkbComputeRotationFromAxisAngleModifierInternalState?>
    {
        [field: HavokValueMember]
        public Quaternion m_rotationOut { set; get; }

        public override uint Signature { get; internal set; } = 0x71cd1eb0;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_rotationOut = des.ReadQuaternion(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteQuaternion(bw, m_rotationOut);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_rotationOut = xd.ReadQuaternion(xe, nameof(m_rotationOut));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteQuaternion(xe, nameof(m_rotationOut), m_rotationOut);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbComputeRotationFromAxisAngleModifierInternalState);
        }

        public bool Equals(hkbComputeRotationFromAxisAngleModifierInternalState? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

