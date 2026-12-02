using System;
using System.Xml.Linq;

namespace HKX3
{
    // BSLimbIKModifier Signature: 0x8ea971e5 size: 120 flags: FLAGS_NONE

    // m_limitAngleDegrees m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_currentAngle m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 84 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_startBoneIndex m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 88 flags: FLAGS_NONE enum: 
    // m_endBoneIndex m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 90 flags: FLAGS_NONE enum: 
    // m_gain m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 92 flags: FLAGS_NONE enum: 
    // m_boneRadius m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 96 flags: FLAGS_NONE enum: 
    // m_castOffset m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 100 flags: FLAGS_NONE enum: 
    // m_timeStep m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 104 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_pSkeletonMemory m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 112 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class BSLimbIKModifier : hkbModifier, IEquatable<BSLimbIKModifier?>
    {
        [field: HavokValueMember]
        public float m_limitAngleDegrees { set; get; }
        [field: HavokValueMember]
        private float m_currentAngle { set; get; }
        [field: HavokValueMember]
        public short m_startBoneIndex { set; get; }
        [field: HavokValueMember]
        public short m_endBoneIndex { set; get; }
        [field: HavokValueMember]
        public float m_gain { set; get; }
        [field: HavokValueMember]
        public float m_boneRadius { set; get; }
        [field: HavokValueMember]
        public float m_castOffset { set; get; }
        [field: HavokValueMember]
        private float m_timeStep { set; get; }
        private object? m_pSkeletonMemory { set; get; }

        public override uint Signature { get; internal set; } = 0x8ea971e5;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_limitAngleDegrees = br.ReadSingle();
            m_currentAngle = br.ReadSingle();
            m_startBoneIndex = br.ReadInt16();
            m_endBoneIndex = br.ReadInt16();
            m_gain = br.ReadSingle();
            m_boneRadius = br.ReadSingle();
            m_castOffset = br.ReadSingle();
            m_timeStep = br.ReadSingle();
            br.Position += 4;
            des.ReadEmptyPointer(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteSingle(m_limitAngleDegrees);
            bw.WriteSingle(m_currentAngle);
            bw.WriteInt16(m_startBoneIndex);
            bw.WriteInt16(m_endBoneIndex);
            bw.WriteSingle(m_gain);
            bw.WriteSingle(m_boneRadius);
            bw.WriteSingle(m_castOffset);
            bw.WriteSingle(m_timeStep);
            bw.Position += 4;
            s.WriteVoidPointer(bw);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_limitAngleDegrees = xd.ReadSingle(xe, nameof(m_limitAngleDegrees));
            m_currentAngle = xd.ReadSingle(xe, nameof(m_currentAngle));
            m_startBoneIndex = xd.ReadInt16(xe, nameof(m_startBoneIndex));
            m_endBoneIndex = xd.ReadInt16(xe, nameof(m_endBoneIndex));
            m_gain = xd.ReadSingle(xe, nameof(m_gain));
            m_boneRadius = xd.ReadSingle(xe, nameof(m_boneRadius));
            m_castOffset = xd.ReadSingle(xe, nameof(m_castOffset));
            m_timeStep = xd.ReadSingle(xe, nameof(m_timeStep));
            xd.ReadEmptyPointer(xe, nameof(m_pSkeletonMemory));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteFloat(xe, nameof(m_limitAngleDegrees), m_limitAngleDegrees);
            xs.WriteFloat(xe, nameof(m_currentAngle), m_currentAngle);
            xs.WriteNumber(xe, nameof(m_startBoneIndex), m_startBoneIndex);
            xs.WriteNumber(xe, nameof(m_endBoneIndex), m_endBoneIndex);
            xs.WriteFloat(xe, nameof(m_gain), m_gain);
            xs.WriteFloat(xe, nameof(m_boneRadius), m_boneRadius);
            xs.WriteFloat(xe, nameof(m_castOffset), m_castOffset);
            xs.WriteFloat(xe, nameof(m_timeStep), m_timeStep);
            xs.WriteEmptyPointer(xe, nameof(m_pSkeletonMemory));
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as BSLimbIKModifier);
        }

        public bool Equals(BSLimbIKModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

