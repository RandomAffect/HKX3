using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace HKX3
{
    // hkbBlendingTransitionEffect Signature: 0xfd8584fe size: 144 flags: FLAGS_NONE

    // m_duration m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_toGeneratorStartTimeFraction m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 84 flags: FLAGS_NONE enum: 
    // m_flags m_class:  Type.TYPE_FLAGS Type.TYPE_UINT16 arrSize: 0 offset: 88 flags: FLAGS_NONE enum: FlagBits
    // m_endMode m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 90 flags: FLAGS_NONE enum: EndMode
    // m_blendCurve m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 91 flags: FLAGS_NONE enum: BlendCurve
    // m_fromGenerator m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 96 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_toGenerator m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 104 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_characterPoseAtBeginningOfTransition m_class:  Type.TYPE_ARRAY Type.TYPE_VOID arrSize: 0 offset: 112 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_timeRemaining m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 128 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_timeInTransition m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 132 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_applySelfTransition m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 136 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_initializeCharacterPose m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 137 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkbBlendingTransitionEffect : hkbTransitionEffect, IEquatable<hkbBlendingTransitionEffect?>
    {
        [field: HavokValueMember]
        public float m_duration { set; get; }
        [field: HavokValueMember]
        public float m_toGeneratorStartTimeFraction { set; get; }
        [field: HavokValueMember]
        public ushort m_flags { set; get; }
        [field: HavokValueMember]
        public sbyte m_endMode { set; get; }
        [field: HavokValueMember]
        public sbyte m_blendCurve { set; get; }
        private object? m_fromGenerator { set; get; }
        private object? m_toGenerator { set; get; }
        private IList<object> m_characterPoseAtBeginningOfTransition { set; get; } = Array.Empty<object>();
        [field: HavokValueMember]
        private float m_timeRemaining { set; get; }
        [field: HavokValueMember]
        private float m_timeInTransition { set; get; }
        [field: HavokValueMember]
        private bool m_applySelfTransition { set; get; }
        [field: HavokValueMember]
        private bool m_initializeCharacterPose { set; get; }

        public override uint Signature { get; internal set; } = 0xfd8584fe;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_duration = br.ReadSingle();
            m_toGeneratorStartTimeFraction = br.ReadSingle();
            m_flags = br.ReadUInt16();
            m_endMode = br.ReadSByte();
            m_blendCurve = br.ReadSByte();
            br.Position += 4;
            des.ReadEmptyPointer(br);
            des.ReadEmptyPointer(br);
            des.ReadEmptyArray(br);
            m_timeRemaining = br.ReadSingle();
            m_timeInTransition = br.ReadSingle();
            m_applySelfTransition = br.ReadBoolean();
            m_initializeCharacterPose = br.ReadBoolean();
            br.Position += 6;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteSingle(m_duration);
            bw.WriteSingle(m_toGeneratorStartTimeFraction);
            bw.WriteUInt16(m_flags);
            bw.WriteSByte(m_endMode);
            bw.WriteSByte(m_blendCurve);
            bw.Position += 4;
            s.WriteVoidPointer(bw);
            s.WriteVoidPointer(bw);
            s.WriteVoidArray(bw);
            bw.WriteSingle(m_timeRemaining);
            bw.WriteSingle(m_timeInTransition);
            bw.WriteBoolean(m_applySelfTransition);
            bw.WriteBoolean(m_initializeCharacterPose);
            bw.Position += 6;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_duration = xd.ReadSingle(xe, nameof(m_duration));
            m_toGeneratorStartTimeFraction = xd.ReadSingle(xe, nameof(m_toGeneratorStartTimeFraction));
            m_flags = xd.ReadFlag<FlagBits, ushort>(xe, nameof(m_flags));
            m_endMode = xd.ReadFlag<EndMode, sbyte>(xe, nameof(m_endMode));
            m_blendCurve = xd.ReadFlag<BlendCurve, sbyte>(xe, nameof(m_blendCurve));
            xd.ReadEmptyPointer(xe, nameof(m_fromGenerator));
            xd.ReadEmptyPointer(xe, nameof(m_toGenerator));
            xd.ReadEmptyArray(xe, nameof(m_characterPoseAtBeginningOfTransition));
            m_timeRemaining = xd.ReadSingle(xe, nameof(m_timeRemaining));
            m_timeInTransition = xd.ReadSingle(xe, nameof(m_timeInTransition));
            m_applySelfTransition = xd.ReadBoolean(xe, nameof(m_applySelfTransition));
            m_initializeCharacterPose = xd.ReadBoolean(xe, nameof(m_initializeCharacterPose));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteFloat(xe, nameof(m_duration), m_duration);
            xs.WriteFloat(xe, nameof(m_toGeneratorStartTimeFraction), m_toGeneratorStartTimeFraction);
            xs.WriteFlag<FlagBits, ushort>(xe, nameof(m_flags), m_flags);
            xs.WriteEnum<EndMode, sbyte>(xe, nameof(m_endMode), m_endMode);
            xs.WriteEnum<BlendCurve, sbyte>(xe, nameof(m_blendCurve), m_blendCurve);
            xs.WriteEmptyPointer(xe, nameof(m_fromGenerator));
            xs.WriteEmptyPointer(xe, nameof(m_toGenerator));
            xs.WriteEmptyArray(xe, nameof(m_characterPoseAtBeginningOfTransition));
            xs.WriteFloat(xe, nameof(m_timeRemaining), m_timeRemaining);
            xs.WriteFloat(xe, nameof(m_timeInTransition), m_timeInTransition);
            xs.WriteBoolean(xe, nameof(m_applySelfTransition), m_applySelfTransition);
            xs.WriteBoolean(xe, nameof(m_initializeCharacterPose), m_initializeCharacterPose);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbBlendingTransitionEffect);
        }

        public bool Equals(hkbBlendingTransitionEffect? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

