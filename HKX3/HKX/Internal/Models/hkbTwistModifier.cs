using System;
using System.Collections.Generic;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkbTwistModifier Signature: 0xb6b76b32 size: 144 flags: FLAGS_NONE

    // m_axisOfRotation m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_twistAngle m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 96 flags: FLAGS_NONE enum: 
    // m_startBoneIndex m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 100 flags: FLAGS_NONE enum: 
    // m_endBoneIndex m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 102 flags: FLAGS_NONE enum: 
    // m_setAngleMethod m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 104 flags: FLAGS_NONE enum: SetAngleMethod
    // m_rotationAxisCoordinates m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 105 flags: FLAGS_NONE enum: RotationAxisCoordinates
    // m_isAdditive m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 106 flags: FLAGS_NONE enum: 
    // m_boneChainIndices m_class:  Type.TYPE_ARRAY Type.TYPE_VOID arrSize: 0 offset: 112 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_parentBoneIndices m_class:  Type.TYPE_ARRAY Type.TYPE_VOID arrSize: 0 offset: 128 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    internal partial class hkbTwistModifier : hkbModifier, IEquatable<hkbTwistModifier?>
    {
        [field: HavokValueMember]
        public Vector4 m_axisOfRotation { set; get; }
        [field: HavokValueMember]
        public float m_twistAngle { set; get; }
        [field: HavokValueMember]
        public short m_startBoneIndex { set; get; }
        [field: HavokValueMember]
        public short m_endBoneIndex { set; get; }
        [field: HavokValueMember]
        public sbyte m_setAngleMethod { set; get; }
        [field: HavokValueMember]
        public sbyte m_rotationAxisCoordinates { set; get; }
        [field: HavokValueMember]
        public bool m_isAdditive { set; get; }
        private IList<object> m_boneChainIndices { set; get; } = Array.Empty<object>();
        private IList<object> m_parentBoneIndices { set; get; } = Array.Empty<object>();

        /// \brief Names the ignored array slots starting at m_boneChainIndices in serialization order.
        private static readonly string[] s_ignoredBoneIndexArrays =
        [
            nameof(m_boneChainIndices),
            nameof(m_parentBoneIndices),
        ];

        public override uint Signature { get; internal set; } = 0xb6b76b32;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_axisOfRotation = br.ReadVector4();
            m_twistAngle = br.ReadSingle();
            m_startBoneIndex = br.ReadInt16();
            m_endBoneIndex = br.ReadInt16();
            m_setAngleMethod = br.ReadSByte();
            m_rotationAxisCoordinates = br.ReadSByte();
            m_isAdditive = br.ReadBoolean();
            br.Position += 5;
            foreach (var _ in s_ignoredBoneIndexArrays)
                des.ReadEmptyArray(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteVector4(m_axisOfRotation);
            bw.WriteSingle(m_twistAngle);
            bw.WriteInt16(m_startBoneIndex);
            bw.WriteInt16(m_endBoneIndex);
            bw.WriteSByte(m_setAngleMethod);
            bw.WriteSByte(m_rotationAxisCoordinates);
            bw.WriteBoolean(m_isAdditive);
            bw.Position += 5;
            foreach (var _ in s_ignoredBoneIndexArrays)
                s.WriteVoidArray(bw);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_axisOfRotation = xd.ReadVector4(xe, nameof(m_axisOfRotation));
            m_twistAngle = xd.ReadSingle(xe, nameof(m_twistAngle));
            m_startBoneIndex = xd.ReadInt16(xe, nameof(m_startBoneIndex));
            m_endBoneIndex = xd.ReadInt16(xe, nameof(m_endBoneIndex));
            m_setAngleMethod = xd.ReadFlag<SetAngleMethod, sbyte>(xe, nameof(m_setAngleMethod));
            m_rotationAxisCoordinates = xd.ReadFlag<RotationAxisCoordinates, sbyte>(xe, nameof(m_rotationAxisCoordinates));
            m_isAdditive = xd.ReadBoolean(xe, nameof(m_isAdditive));
            foreach (var name in s_ignoredBoneIndexArrays)
                xd.ReadEmptyArray(xe, name);
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteVector4(xe, nameof(m_axisOfRotation), m_axisOfRotation);
            xs.WriteFloat(xe, nameof(m_twistAngle), m_twistAngle);
            xs.WriteNumber(xe, nameof(m_startBoneIndex), m_startBoneIndex);
            xs.WriteNumber(xe, nameof(m_endBoneIndex), m_endBoneIndex);
            xs.WriteEnum<SetAngleMethod, sbyte>(xe, nameof(m_setAngleMethod), m_setAngleMethod);
            xs.WriteEnum<RotationAxisCoordinates, sbyte>(xe, nameof(m_rotationAxisCoordinates), m_rotationAxisCoordinates);
            xs.WriteBoolean(xe, nameof(m_isAdditive), m_isAdditive);
            foreach (var name in s_ignoredBoneIndexArrays)
                xs.WriteEmptyArray(xe, name);
        }

        public bool Equals(hkbTwistModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

