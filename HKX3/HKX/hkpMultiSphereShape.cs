using System;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpMultiSphereShape Signature: 0x61a590fc size: 176 flags: FLAGS_NONE

    // m_numSpheres m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_spheres m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 8 offset: 48 flags: FLAGS_NONE enum: 
    public partial class hkpMultiSphereShape : hkpSphereRepShape, IEquatable<hkpMultiSphereShape?>
    {
        [field: HavokValueMember]
        public int m_numSpheres { set; get; }
        [field: HavokValueMember]
        public FixedArray<Vector4> m_spheres { get; } = new(8);

        public override uint Signature { set; get; } = 0x61a590fc;

        public override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_numSpheres = br.ReadInt32();
            br.Position += 12;
            m_spheres.CopyFrom(des.ReadVector4CStyleArray(br, 8), nameof(m_spheres));
        }

        public override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteInt32(m_numSpheres);
            bw.Position += 12;
            s.WriteVector4CStyleArray(bw, m_spheres.Storage);
        }

        public override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_numSpheres = xd.ReadInt32(xe, nameof(m_numSpheres));
            m_spheres.CopyFrom(xd.ReadVector4CStyleArray(xe, nameof(m_spheres), 8), nameof(m_spheres));
        }

        public override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_numSpheres), m_numSpheres);
            xs.WriteVector4Array(xe, nameof(m_spheres), m_spheres.Storage, fixedLength: 8);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpMultiSphereShape);
        }

        public bool Equals(hkpMultiSphereShape? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

