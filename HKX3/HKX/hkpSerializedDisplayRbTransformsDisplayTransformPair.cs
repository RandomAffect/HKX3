using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpSerializedDisplayRbTransformsDisplayTransformPair Signature: 0x94ac5bec size: 80 flags: FLAGS_NONE

    // m_rb m_class: hkpRigidBody Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_localToDisplay m_class:  Type.TYPE_TRANSFORM Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    internal partial class hkpSerializedDisplayRbTransformsDisplayTransformPair : IHavokObject, IEquatable<hkpSerializedDisplayRbTransformsDisplayTransformPair?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpRigidBody? m_rb { set; get; }
        [field: HavokValueMember]
        public Matrix4x4 m_localToDisplay { set; get; }

        public virtual uint Signature { get; internal set; } = 0x94ac5bec;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_rb = des.ReadClassPointer<hkpRigidBody>(br);
            br.Position += 8;
            m_localToDisplay = des.ReadTransform(br);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteClassPointer(bw, m_rb);
            bw.Position += 8;
            s.WriteTransform(bw, m_localToDisplay);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_rb = xd.ReadClassPointer<hkpRigidBody>(xe, nameof(m_rb));
            m_localToDisplay = xd.ReadTransform(xe, nameof(m_localToDisplay));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClassPointer(xe, nameof(m_rb), m_rb);
            xs.WriteTransform(xe, nameof(m_localToDisplay), m_localToDisplay);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpSerializedDisplayRbTransformsDisplayTransformPair);
        }

        public bool Equals(hkpSerializedDisplayRbTransformsDisplayTransformPair? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

