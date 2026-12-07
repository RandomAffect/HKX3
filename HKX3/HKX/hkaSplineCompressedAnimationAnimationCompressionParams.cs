using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkaSplineCompressedAnimationAnimationCompressionParams Signature: 0xde830789 size: 4 flags: FLAGS_NONE

    // m_maxFramesPerBlock m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_enableSampleSingleTracks m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 2 flags: FLAGS_NONE enum: 
    internal partial class hkaSplineCompressedAnimationAnimationCompressionParams : IHavokObject, IEquatable<hkaSplineCompressedAnimationAnimationCompressionParams?>
    {
        [field: HavokValueMember]
        public ushort m_maxFramesPerBlock { set; get; }
        [field: HavokValueMember]
        public bool m_enableSampleSingleTracks { set; get; }

        public virtual uint Signature { get; internal set; } = 0xde830789;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_maxFramesPerBlock = br.ReadUInt16();
            m_enableSampleSingleTracks = br.ReadBoolean();
            br.Position += 1;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteUInt16(m_maxFramesPerBlock);
            bw.WriteBoolean(m_enableSampleSingleTracks);
            bw.Position += 1;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_maxFramesPerBlock = xd.ReadUInt16(xe, nameof(m_maxFramesPerBlock));
            m_enableSampleSingleTracks = xd.ReadBoolean(xe, nameof(m_enableSampleSingleTracks));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_maxFramesPerBlock), m_maxFramesPerBlock);
            xs.WriteBoolean(xe, nameof(m_enableSampleSingleTracks), m_enableSampleSingleTracks);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkaSplineCompressedAnimationAnimationCompressionParams);
        }

        public bool Equals(hkaSplineCompressedAnimationAnimationCompressionParams? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

