using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkaQuantizedAnimationTrackCompressionParams Signature: 0xf7d64649 size: 16 flags: FLAGS_NONE

    // m_rotationTolerance m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_translationTolerance m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    // m_scaleTolerance m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_floatingTolerance m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 12 flags: FLAGS_NONE enum: 
    internal partial class hkaQuantizedAnimationTrackCompressionParams : IHavokObject, IEquatable<hkaQuantizedAnimationTrackCompressionParams?>
    {
        [field: HavokValueMember]
        public float m_rotationTolerance { set; get; }
        [field: HavokValueMember]
        public float m_translationTolerance { set; get; }
        [field: HavokValueMember]
        public float m_scaleTolerance { set; get; }
        [field: HavokValueMember]
        public float m_floatingTolerance { set; get; }

        public virtual uint Signature { get; internal set; } = 0xf7d64649;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_rotationTolerance = br.ReadSingle();
            m_translationTolerance = br.ReadSingle();
            m_scaleTolerance = br.ReadSingle();
            m_floatingTolerance = br.ReadSingle();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteSingle(m_rotationTolerance);
            bw.WriteSingle(m_translationTolerance);
            bw.WriteSingle(m_scaleTolerance);
            bw.WriteSingle(m_floatingTolerance);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_rotationTolerance = xd.ReadSingle(xe, nameof(m_rotationTolerance));
            m_translationTolerance = xd.ReadSingle(xe, nameof(m_translationTolerance));
            m_scaleTolerance = xd.ReadSingle(xe, nameof(m_scaleTolerance));
            m_floatingTolerance = xd.ReadSingle(xe, nameof(m_floatingTolerance));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteFloat(xe, nameof(m_rotationTolerance), m_rotationTolerance);
            xs.WriteFloat(xe, nameof(m_translationTolerance), m_translationTolerance);
            xs.WriteFloat(xe, nameof(m_scaleTolerance), m_scaleTolerance);
            xs.WriteFloat(xe, nameof(m_floatingTolerance), m_floatingTolerance);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkaQuantizedAnimationTrackCompressionParams);
        }

        public bool Equals(hkaQuantizedAnimationTrackCompressionParams? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

