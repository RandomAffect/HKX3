using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkaSkeletonMapperDataChainMapping Signature: 0xa528f7cf size: 112 flags: FLAGS_NONE

    // m_startBoneA m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_endBoneA m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 2 flags: FLAGS_NONE enum: 
    // m_startBoneB m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    // m_endBoneB m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 6 flags: FLAGS_NONE enum: 
    // m_startAFromBTransform m_class:  Type.TYPE_QSTRANSFORM Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_endAFromBTransform m_class:  Type.TYPE_QSTRANSFORM Type.TYPE_VOID arrSize: 0 offset: 64 flags: FLAGS_NONE enum: 
    internal partial class hkaSkeletonMapperDataChainMapping : IHavokObject, IEquatable<hkaSkeletonMapperDataChainMapping?>
    {
        [field: HavokValueMember]
        public short m_startBoneA { set; get; }
        [field: HavokValueMember]
        public short m_endBoneA { set; get; }
        [field: HavokValueMember]
        public short m_startBoneB { set; get; }
        [field: HavokValueMember]
        public short m_endBoneB { set; get; }
        [field: HavokValueMember(HavokValueProjection.Matrix3)]
        public Matrix4x4 m_startAFromBTransform { set; get; }
        [field: HavokValueMember(HavokValueProjection.Matrix3)]
        public Matrix4x4 m_endAFromBTransform { set; get; }

        public virtual uint Signature { get; internal set; } = 0xa528f7cf;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_startBoneA = br.ReadInt16();
            m_endBoneA = br.ReadInt16();
            m_startBoneB = br.ReadInt16();
            m_endBoneB = br.ReadInt16();
            br.Position += 8;
            m_startAFromBTransform = des.ReadQSTransform(br);
            m_endAFromBTransform = des.ReadQSTransform(br);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteInt16(m_startBoneA);
            bw.WriteInt16(m_endBoneA);
            bw.WriteInt16(m_startBoneB);
            bw.WriteInt16(m_endBoneB);
            bw.Position += 8;
            s.WriteQSTransform(bw, m_startAFromBTransform);
            s.WriteQSTransform(bw, m_endAFromBTransform);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_startBoneA = xd.ReadInt16(xe, nameof(m_startBoneA));
            m_endBoneA = xd.ReadInt16(xe, nameof(m_endBoneA));
            m_startBoneB = xd.ReadInt16(xe, nameof(m_startBoneB));
            m_endBoneB = xd.ReadInt16(xe, nameof(m_endBoneB));
            m_startAFromBTransform = xd.ReadQSTransform(xe, nameof(m_startAFromBTransform));
            m_endAFromBTransform = xd.ReadQSTransform(xe, nameof(m_endAFromBTransform));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_startBoneA), m_startBoneA);
            xs.WriteNumber(xe, nameof(m_endBoneA), m_endBoneA);
            xs.WriteNumber(xe, nameof(m_startBoneB), m_startBoneB);
            xs.WriteNumber(xe, nameof(m_endBoneB), m_endBoneB);
            xs.WriteQSTransform(xe, nameof(m_startAFromBTransform), m_startAFromBTransform);
            xs.WriteQSTransform(xe, nameof(m_endAFromBTransform), m_endAFromBTransform);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkaSkeletonMapperDataChainMapping);
        }

        public bool Equals(hkaSkeletonMapperDataChainMapping? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

