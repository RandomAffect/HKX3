using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpSerializedDisplayMarker Signature: 0xd7c8c54f size: 80 flags: FLAGS_NONE

    // m_transform m_class:  Type.TYPE_TRANSFORM Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkpSerializedDisplayMarker : hkReferencedObject, IEquatable<hkpSerializedDisplayMarker?>
    {
        [field: HavokValueMember]
        public Matrix4x4 m_transform { set; get; }

        public override uint Signature { get; internal set; } = 0xd7c8c54f;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_transform = des.ReadTransform(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteTransform(bw, m_transform);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_transform = xd.ReadTransform(xe, nameof(m_transform));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteTransform(xe, nameof(m_transform), m_transform);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpSerializedDisplayMarker);
        }

        public bool Equals(hkpSerializedDisplayMarker? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

