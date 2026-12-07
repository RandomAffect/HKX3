using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkaSkeletonMapperDataSimpleMapping Signature: 0x3405deca size: 64 flags: FLAGS_NONE

    // m_boneA m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_boneB m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 2 flags: FLAGS_NONE enum: 
    // m_aFromBTransform m_class:  Type.TYPE_QSTRANSFORM Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    internal partial class hkaSkeletonMapperDataSimpleMapping : IHavokObject, IEquatable<hkaSkeletonMapperDataSimpleMapping?>
    {
        [field: HavokValueMember]
        public short m_boneA { set; get; }
        [field: HavokValueMember]
        public short m_boneB { set; get; }
        [field: HavokValueMember(HavokValueProjection.Matrix3)]
        public Matrix4x4 m_aFromBTransform { set; get; }

        public virtual uint Signature { get; internal set; } = 0x3405deca;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_boneA = br.ReadInt16();
            m_boneB = br.ReadInt16();
            br.Position += 12;
            m_aFromBTransform = des.ReadQSTransform(br);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteInt16(m_boneA);
            bw.WriteInt16(m_boneB);
            bw.Position += 12;
            s.WriteQSTransform(bw, m_aFromBTransform);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_boneA = xd.ReadInt16(xe, nameof(m_boneA));
            m_boneB = xd.ReadInt16(xe, nameof(m_boneB));
            m_aFromBTransform = xd.ReadQSTransform(xe, nameof(m_aFromBTransform));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_boneA), m_boneA);
            xs.WriteNumber(xe, nameof(m_boneB), m_boneB);
            xs.WriteQSTransform(xe, nameof(m_aFromBTransform), m_aFromBTransform);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkaSkeletonMapperDataSimpleMapping);
        }

        public bool Equals(hkaSkeletonMapperDataSimpleMapping? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

