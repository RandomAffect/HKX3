using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpTransformShape Signature: 0x787ef513 size: 144 flags: FLAGS_NONE

    // m_childShape m_class: hkpSingleShapeContainer Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_childShapeSize m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 48 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_rotation m_class:  Type.TYPE_QUATERNION Type.TYPE_VOID arrSize: 0 offset: 64 flags: FLAGS_NONE enum: 
    // m_transform m_class:  Type.TYPE_TRANSFORM Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    public partial class hkpTransformShape : hkpShape, IEquatable<hkpTransformShape?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpSingleShapeContainer m_childShape { set; get; } = new();
        [field: HavokValueMember]
        private int m_childShapeSize { set; get; }
        [field: HavokValueMember]
        public Quaternion m_rotation { set; get; }
        [field: HavokValueMember]
        public Matrix4x4 m_transform { set; get; }

        public override uint Signature { get; internal set; } = 0x787ef513;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_childShape.Read(des, br);
            m_childShapeSize = br.ReadInt32();
            br.Position += 12;
            m_rotation = des.ReadQuaternion(br);
            m_transform = des.ReadTransform(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            m_childShape.Write(s, bw);
            bw.WriteInt32(m_childShapeSize);
            bw.Position += 12;
            s.WriteQuaternion(bw, m_rotation);
            s.WriteTransform(bw, m_transform);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_childShape = xd.ReadClass<hkpSingleShapeContainer>(xe, nameof(m_childShape));
            m_childShapeSize = xd.ReadInt32(xe, nameof(m_childShapeSize));
            m_rotation = xd.ReadQuaternion(xe, nameof(m_rotation));
            m_transform = xd.ReadTransform(xe, nameof(m_transform));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClass<hkpSingleShapeContainer>(xe, nameof(m_childShape), m_childShape);
            xs.WriteNumber(xe, nameof(m_childShapeSize), m_childShapeSize);
            xs.WriteQuaternion(xe, nameof(m_rotation), m_rotation);
            xs.WriteTransform(xe, nameof(m_transform), m_transform);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpTransformShape);
        }

        public bool Equals(hkpTransformShape? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

