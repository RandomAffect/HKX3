using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpPlaneShape Signature: 0xc36bbd30 size: 80 flags: FLAGS_NONE

    // m_plane m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_aabbCenter m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    // m_aabbHalfExtents m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 64 flags: FLAGS_NONE enum: 
    public partial class hkpPlaneShape : hkpHeightFieldShape, IEquatable<hkpPlaneShape?>
    {
        [field: HavokValueMember]
        public Vector4 m_plane { set; get; }
        [field: HavokValueMember]
        public Vector4 m_aabbCenter { set; get; }
        [field: HavokValueMember]
        public Vector4 m_aabbHalfExtents { set; get; }

        public override uint Signature { get; internal set; } = 0xc36bbd30;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_plane = br.ReadVector4();
            m_aabbCenter = br.ReadVector4();
            m_aabbHalfExtents = br.ReadVector4();
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteVector4(m_plane);
            bw.WriteVector4(m_aabbCenter);
            bw.WriteVector4(m_aabbHalfExtents);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_plane = xd.ReadVector4(xe, nameof(m_plane));
            m_aabbCenter = xd.ReadVector4(xe, nameof(m_aabbCenter));
            m_aabbHalfExtents = xd.ReadVector4(xe, nameof(m_aabbHalfExtents));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteVector4(xe, nameof(m_plane), m_plane);
            xs.WriteVector4(xe, nameof(m_aabbCenter), m_aabbCenter);
            xs.WriteVector4(xe, nameof(m_aabbHalfExtents), m_aabbHalfExtents);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpPlaneShape);
        }

        public bool Equals(hkpPlaneShape? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

