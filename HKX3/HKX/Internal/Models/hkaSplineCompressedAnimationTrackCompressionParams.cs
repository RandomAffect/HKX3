using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkaSplineCompressedAnimationTrackCompressionParams Signature: 0x42e878d3 size: 28 flags: FLAGS_NONE

    // m_rotationTolerance m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_translationTolerance m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    // m_scaleTolerance m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_floatingTolerance m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 12 flags: FLAGS_NONE enum: 
    // m_rotationDegree m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_translationDegree m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 18 flags: FLAGS_NONE enum: 
    // m_scaleDegree m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 20 flags: FLAGS_NONE enum: 
    // m_floatingDegree m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 22 flags: FLAGS_NONE enum: 
    // m_rotationQuantizationType m_class:  Type.TYPE_ENUM Type.TYPE_UINT8 arrSize: 0 offset: 24 flags: FLAGS_NONE enum: RotationQuantization
    // m_translationQuantizationType m_class:  Type.TYPE_ENUM Type.TYPE_UINT8 arrSize: 0 offset: 25 flags: FLAGS_NONE enum: ScalarQuantization
    // m_scaleQuantizationType m_class:  Type.TYPE_ENUM Type.TYPE_UINT8 arrSize: 0 offset: 26 flags: FLAGS_NONE enum: ScalarQuantization
    // m_floatQuantizationType m_class:  Type.TYPE_ENUM Type.TYPE_UINT8 arrSize: 0 offset: 27 flags: FLAGS_NONE enum: ScalarQuantization
    internal partial class hkaSplineCompressedAnimationTrackCompressionParams : IHavokObject, IEquatable<hkaSplineCompressedAnimationTrackCompressionParams?>
    {
        [field: HavokValueMember]
        public float m_rotationTolerance { set; get; }
        [field: HavokValueMember]
        public float m_translationTolerance { set; get; }
        [field: HavokValueMember]
        public float m_scaleTolerance { set; get; }
        [field: HavokValueMember]
        public float m_floatingTolerance { set; get; }
        [field: HavokValueMember]
        public ushort m_rotationDegree { set; get; }
        [field: HavokValueMember]
        public ushort m_translationDegree { set; get; }
        [field: HavokValueMember]
        public ushort m_scaleDegree { set; get; }
        [field: HavokValueMember]
        public ushort m_floatingDegree { set; get; }
        [field: HavokValueMember]
        public byte m_rotationQuantizationType { set; get; }
        [field: HavokValueMember]
        public byte m_translationQuantizationType { set; get; }
        [field: HavokValueMember]
        public byte m_scaleQuantizationType { set; get; }
        [field: HavokValueMember]
        public byte m_floatQuantizationType { set; get; }

        public virtual uint Signature { get; internal set; } = 0x42e878d3;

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
            m_rotationDegree = br.ReadUInt16();
            m_translationDegree = br.ReadUInt16();
            m_scaleDegree = br.ReadUInt16();
            m_floatingDegree = br.ReadUInt16();
            m_rotationQuantizationType = br.ReadByte();
            m_translationQuantizationType = br.ReadByte();
            m_scaleQuantizationType = br.ReadByte();
            m_floatQuantizationType = br.ReadByte();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteSingle(m_rotationTolerance);
            bw.WriteSingle(m_translationTolerance);
            bw.WriteSingle(m_scaleTolerance);
            bw.WriteSingle(m_floatingTolerance);
            bw.WriteUInt16(m_rotationDegree);
            bw.WriteUInt16(m_translationDegree);
            bw.WriteUInt16(m_scaleDegree);
            bw.WriteUInt16(m_floatingDegree);
            bw.WriteByte(m_rotationQuantizationType);
            bw.WriteByte(m_translationQuantizationType);
            bw.WriteByte(m_scaleQuantizationType);
            bw.WriteByte(m_floatQuantizationType);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_rotationTolerance = xd.ReadSingle(xe, nameof(m_rotationTolerance));
            m_translationTolerance = xd.ReadSingle(xe, nameof(m_translationTolerance));
            m_scaleTolerance = xd.ReadSingle(xe, nameof(m_scaleTolerance));
            m_floatingTolerance = xd.ReadSingle(xe, nameof(m_floatingTolerance));
            m_rotationDegree = xd.ReadUInt16(xe, nameof(m_rotationDegree));
            m_translationDegree = xd.ReadUInt16(xe, nameof(m_translationDegree));
            m_scaleDegree = xd.ReadUInt16(xe, nameof(m_scaleDegree));
            m_floatingDegree = xd.ReadUInt16(xe, nameof(m_floatingDegree));
            m_rotationQuantizationType = xd.ReadFlag<RotationQuantization, byte>(xe, nameof(m_rotationQuantizationType));
            m_translationQuantizationType = xd.ReadFlag<ScalarQuantization, byte>(xe, nameof(m_translationQuantizationType));
            m_scaleQuantizationType = xd.ReadFlag<ScalarQuantization, byte>(xe, nameof(m_scaleQuantizationType));
            m_floatQuantizationType = xd.ReadFlag<ScalarQuantization, byte>(xe, nameof(m_floatQuantizationType));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteFloat(xe, nameof(m_rotationTolerance), m_rotationTolerance);
            xs.WriteFloat(xe, nameof(m_translationTolerance), m_translationTolerance);
            xs.WriteFloat(xe, nameof(m_scaleTolerance), m_scaleTolerance);
            xs.WriteFloat(xe, nameof(m_floatingTolerance), m_floatingTolerance);
            xs.WriteNumber(xe, nameof(m_rotationDegree), m_rotationDegree);
            xs.WriteNumber(xe, nameof(m_translationDegree), m_translationDegree);
            xs.WriteNumber(xe, nameof(m_scaleDegree), m_scaleDegree);
            xs.WriteNumber(xe, nameof(m_floatingDegree), m_floatingDegree);
            xs.WriteEnum<RotationQuantization, byte>(xe, nameof(m_rotationQuantizationType), m_rotationQuantizationType);
            xs.WriteEnum<ScalarQuantization, byte>(xe, nameof(m_translationQuantizationType), m_translationQuantizationType);
            xs.WriteEnum<ScalarQuantization, byte>(xe, nameof(m_scaleQuantizationType), m_scaleQuantizationType);
            xs.WriteEnum<ScalarQuantization, byte>(xe, nameof(m_floatQuantizationType), m_floatQuantizationType);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkaSplineCompressedAnimationTrackCompressionParams);
        }

        public bool Equals(hkaSplineCompressedAnimationTrackCompressionParams? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

