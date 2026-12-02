using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpSetLocalTransformsConstraintAtom Signature: 0x6e2a5198 size: 144 flags: FLAGS_NONE

    // m_transformA m_class:  Type.TYPE_TRANSFORM Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_transformB m_class:  Type.TYPE_TRANSFORM Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    public partial class hkpSetLocalTransformsConstraintAtom : hkpConstraintAtom, IEquatable<hkpSetLocalTransformsConstraintAtom?>
    {
        [field: HavokValueMember]
        public Matrix4x4 m_transformA { set; get; }
        [field: HavokValueMember]
        public Matrix4x4 m_transformB { set; get; }

        public override uint Signature { get; internal set; } = 0x6e2a5198;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            br.Position += 14;
            m_transformA = des.ReadTransform(br);
            m_transformB = des.ReadTransform(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.Position += 14;
            s.WriteTransform(bw, m_transformA);
            s.WriteTransform(bw, m_transformB);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_transformA = xd.ReadTransform(xe, nameof(m_transformA));
            m_transformB = xd.ReadTransform(xe, nameof(m_transformB));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteTransform(xe, nameof(m_transformA), m_transformA);
            xs.WriteTransform(xe, nameof(m_transformB), m_transformB);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpSetLocalTransformsConstraintAtom);
        }

        public bool Equals(hkpSetLocalTransformsConstraintAtom? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

