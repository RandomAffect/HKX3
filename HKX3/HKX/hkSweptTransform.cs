using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkSweptTransform Signature: 0xb4e5770 size: 80 flags: FLAGS_NONE

    // m_centerOfMass0 m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_centerOfMass1 m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_rotation0 m_class:  Type.TYPE_QUATERNION Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_rotation1 m_class:  Type.TYPE_QUATERNION Type.TYPE_VOID arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    // m_centerOfMassLocal m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 64 flags: FLAGS_NONE enum: 
    internal partial class hkSweptTransform : IHavokObject, IEquatable<hkSweptTransform?>
    {
        [field: HavokValueMember]
        public Vector4 m_centerOfMass0 { set; get; }
        [field: HavokValueMember]
        public Vector4 m_centerOfMass1 { set; get; }
        [field: HavokValueMember]
        public Quaternion m_rotation0 { set; get; }
        [field: HavokValueMember]
        public Quaternion m_rotation1 { set; get; }
        [field: HavokValueMember]
        public Vector4 m_centerOfMassLocal { set; get; }

        public virtual uint Signature { get; internal set; } = 0xb4e5770;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_centerOfMass0 = br.ReadVector4();
            m_centerOfMass1 = br.ReadVector4();
            m_rotation0 = des.ReadQuaternion(br);
            m_rotation1 = des.ReadQuaternion(br);
            m_centerOfMassLocal = br.ReadVector4();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteVector4(m_centerOfMass0);
            bw.WriteVector4(m_centerOfMass1);
            s.WriteQuaternion(bw, m_rotation0);
            s.WriteQuaternion(bw, m_rotation1);
            bw.WriteVector4(m_centerOfMassLocal);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_centerOfMass0 = xd.ReadVector4(xe, nameof(m_centerOfMass0));
            m_centerOfMass1 = xd.ReadVector4(xe, nameof(m_centerOfMass1));
            m_rotation0 = xd.ReadQuaternion(xe, nameof(m_rotation0));
            m_rotation1 = xd.ReadQuaternion(xe, nameof(m_rotation1));
            m_centerOfMassLocal = xd.ReadVector4(xe, nameof(m_centerOfMassLocal));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteVector4(xe, nameof(m_centerOfMass0), m_centerOfMass0);
            xs.WriteVector4(xe, nameof(m_centerOfMass1), m_centerOfMass1);
            xs.WriteQuaternion(xe, nameof(m_rotation0), m_rotation0);
            xs.WriteQuaternion(xe, nameof(m_rotation1), m_rotation1);
            xs.WriteVector4(xe, nameof(m_centerOfMassLocal), m_centerOfMassLocal);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkSweptTransform);
        }

        public bool Equals(hkSweptTransform? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

