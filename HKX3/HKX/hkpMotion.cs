using System;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpMotion Signature: 0x98aadb4f size: 320 flags: FLAGS_NONE

    // m_type m_class:  Type.TYPE_ENUM Type.TYPE_UINT8 arrSize: 0 offset: 16 flags: FLAGS_NONE enum: MotionType
    // m_deactivationIntegrateCounter m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 17 flags: FLAGS_NONE enum: 
    // m_deactivationNumInactiveFrames m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 2 offset: 18 flags: FLAGS_NONE enum: 
    // m_motionState m_class: hkMotionState Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_inertiaAndMassInv m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 208 flags: FLAGS_NONE enum: 
    // m_linearVelocity m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 224 flags: FLAGS_NONE enum: 
    // m_angularVelocity m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 240 flags: FLAGS_NONE enum: 
    // m_deactivationRefPosition m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 2 offset: 256 flags: FLAGS_NONE enum: 
    // m_deactivationRefOrientation m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 2 offset: 288 flags: FLAGS_NONE enum: 
    // m_savedMotion m_class: hkpMaxSizeMotion Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 296 flags: FLAGS_NONE enum: 
    // m_savedQualityTypeIndex m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 304 flags: FLAGS_NONE enum: 
    // m_gravityFactor m_class:  Type.TYPE_HALF Type.TYPE_VOID arrSize: 0 offset: 306 flags: FLAGS_NONE enum: 
    public partial class hkpMotion : hkReferencedObject, IEquatable<hkpMotion?>
    {
        [field: HavokValueMember]
        public byte m_type { set; get; }
        [field: HavokValueMember]
        public byte m_deactivationIntegrateCounter { set; get; }
        [field: HavokValueMember]
        public FixedArray<ushort> m_deactivationNumInactiveFrames { get; } = new(2);
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkMotionState m_motionState { set; get; } = new();
        [field: HavokValueMember]
        public Vector4 m_inertiaAndMassInv { set; get; }
        [field: HavokValueMember]
        public Vector4 m_linearVelocity { set; get; }
        [field: HavokValueMember]
        public Vector4 m_angularVelocity { set; get; }
        [field: HavokValueMember]
        public FixedArray<Vector4> m_deactivationRefPosition { get; } = new(2);
        [field: HavokValueMember]
        public FixedArray<uint> m_deactivationRefOrientation { get; } = new(2);
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpMaxSizeMotion? m_savedMotion { set; get; }
        [field: HavokValueMember]
        public ushort m_savedQualityTypeIndex { set; get; }
        [field: HavokValueMember]
        public Half m_gravityFactor { set; get; }

        public override uint Signature { set; get; } = 0x98aadb4f;

        public override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_type = br.ReadByte();
            m_deactivationIntegrateCounter = br.ReadByte();
            m_deactivationNumInactiveFrames.CopyFrom(des.ReadUInt16CStyleArray(br, 2), nameof(m_deactivationNumInactiveFrames));
            br.Position += 10;
            m_motionState.Read(des, br);
            m_inertiaAndMassInv = br.ReadVector4();
            m_linearVelocity = br.ReadVector4();
            m_angularVelocity = br.ReadVector4();
            m_deactivationRefPosition.CopyFrom(des.ReadVector4CStyleArray(br, 2), nameof(m_deactivationRefPosition));
            m_deactivationRefOrientation.CopyFrom(des.ReadUInt32CStyleArray(br, 2), nameof(m_deactivationRefOrientation));
            m_savedMotion = des.ReadClassPointer<hkpMaxSizeMotion>(br);
            m_savedQualityTypeIndex = br.ReadUInt16();
            m_gravityFactor = br.ReadHalf();
            br.Position += 12;
        }

        public override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteByte(m_type);
            bw.WriteByte(m_deactivationIntegrateCounter);
            s.WriteUInt16CStyleArray(bw, m_deactivationNumInactiveFrames.Storage);
            bw.Position += 10;
            m_motionState.Write(s, bw);
            bw.WriteVector4(m_inertiaAndMassInv);
            bw.WriteVector4(m_linearVelocity);
            bw.WriteVector4(m_angularVelocity);
            s.WriteVector4CStyleArray(bw, m_deactivationRefPosition.Storage);
            s.WriteUInt32CStyleArray(bw, m_deactivationRefOrientation.Storage);
            s.WriteClassPointer(bw, m_savedMotion);
            bw.WriteUInt16(m_savedQualityTypeIndex);
            bw.WriteHalf(m_gravityFactor);
            bw.Position += 12;
        }

        public override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_type = xd.ReadFlag<MotionType, byte>(xe, nameof(m_type));
            m_deactivationIntegrateCounter = xd.ReadByte(xe, nameof(m_deactivationIntegrateCounter));
            m_deactivationNumInactiveFrames.CopyFrom(xd.ReadUInt16CStyleArray(xe, nameof(m_deactivationNumInactiveFrames), 2), nameof(m_deactivationNumInactiveFrames));
            m_motionState = xd.ReadClass<hkMotionState>(xe, nameof(m_motionState));
            m_inertiaAndMassInv = xd.ReadVector4(xe, nameof(m_inertiaAndMassInv));
            m_linearVelocity = xd.ReadVector4(xe, nameof(m_linearVelocity));
            m_angularVelocity = xd.ReadVector4(xe, nameof(m_angularVelocity));
            m_deactivationRefPosition.CopyFrom(xd.ReadVector4CStyleArray(xe, nameof(m_deactivationRefPosition), 2), nameof(m_deactivationRefPosition));
            m_deactivationRefOrientation.CopyFrom(xd.ReadUInt32CStyleArray(xe, nameof(m_deactivationRefOrientation), 2), nameof(m_deactivationRefOrientation));
            m_savedMotion = xd.ReadClassPointer<hkpMaxSizeMotion>(xe, nameof(m_savedMotion));
            m_savedQualityTypeIndex = xd.ReadUInt16(xe, nameof(m_savedQualityTypeIndex));
            m_gravityFactor = xd.ReadHalf(xe, nameof(m_gravityFactor));
        }

        public override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteEnum<MotionType, byte>(xe, nameof(m_type), m_type);
            xs.WriteNumber(xe, nameof(m_deactivationIntegrateCounter), m_deactivationIntegrateCounter);
            xs.WriteNumberArray(xe, nameof(m_deactivationNumInactiveFrames), m_deactivationNumInactiveFrames.Storage, fixedLength: 2);
            xs.WriteClass<hkMotionState>(xe, nameof(m_motionState), m_motionState);
            xs.WriteVector4(xe, nameof(m_inertiaAndMassInv), m_inertiaAndMassInv);
            xs.WriteVector4(xe, nameof(m_linearVelocity), m_linearVelocity);
            xs.WriteVector4(xe, nameof(m_angularVelocity), m_angularVelocity);
            xs.WriteVector4Array(xe, nameof(m_deactivationRefPosition), m_deactivationRefPosition.Storage, fixedLength: 2);
            xs.WriteNumberArray(xe, nameof(m_deactivationRefOrientation), m_deactivationRefOrientation.Storage, fixedLength: 2);
            xs.WriteClassPointer(xe, nameof(m_savedMotion), m_savedMotion);
            xs.WriteNumber(xe, nameof(m_savedQualityTypeIndex), m_savedQualityTypeIndex);
            xs.WriteFloat(xe, nameof(m_gravityFactor), m_gravityFactor);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpMotion);
        }

        public bool Equals(hkpMotion? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

