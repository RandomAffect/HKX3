using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkxAnimatedQuaternion Signature: 0xb4f01baa size: 32 flags: FLAGS_NONE

    // m_quaternions m_class:  Type.TYPE_ARRAY Type.TYPE_QUATERNION arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkxAnimatedQuaternion : hkReferencedObject, IEquatable<hkxAnimatedQuaternion?>
    {
        [field: HavokValueMember]
        public IList<Quaternion> m_quaternions { set; get; } = Array.Empty<Quaternion>();

        public override uint Signature { get; internal set; } = 0xb4f01baa;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_quaternions = des.ReadQuaternionArray(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteQuaternionArray(bw, m_quaternions);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_quaternions = xd.ReadQuaternionArray(xe, nameof(m_quaternions));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteQuaternionArray(xe, nameof(m_quaternions), m_quaternions);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkxAnimatedQuaternion);
        }

        public bool Equals(hkxAnimatedQuaternion? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

