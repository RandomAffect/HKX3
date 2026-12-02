using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkbBlendingTransitionEffectInternalState Signature: 0xb18c70c2 size: 48 flags: FLAGS_NONE

    // m_characterPoseAtBeginningOfTransition m_class:  Type.TYPE_ARRAY Type.TYPE_QSTRANSFORM arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_timeRemaining m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_timeInTransition m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 36 flags: FLAGS_NONE enum: 
    // m_applySelfTransition m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 40 flags: FLAGS_NONE enum: 
    // m_initializeCharacterPose m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 41 flags: FLAGS_NONE enum: 
    public partial class hkbBlendingTransitionEffectInternalState : hkReferencedObject, IEquatable<hkbBlendingTransitionEffectInternalState?>
    {
        [field: HavokValueMember(HavokValueProjection.Matrix3)]
        public IList<Matrix4x4> m_characterPoseAtBeginningOfTransition { set; get; } = Array.Empty<Matrix4x4>();
        [field: HavokValueMember]
        public float m_timeRemaining { set; get; }
        [field: HavokValueMember]
        public float m_timeInTransition { set; get; }
        [field: HavokValueMember]
        public bool m_applySelfTransition { set; get; }
        [field: HavokValueMember]
        public bool m_initializeCharacterPose { set; get; }

        public override uint Signature { get; internal set; } = 0xb18c70c2;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_characterPoseAtBeginningOfTransition = des.ReadQSTransformArray(br);
            m_timeRemaining = br.ReadSingle();
            m_timeInTransition = br.ReadSingle();
            m_applySelfTransition = br.ReadBoolean();
            m_initializeCharacterPose = br.ReadBoolean();
            br.Position += 6;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteQSTransformArray(bw, m_characterPoseAtBeginningOfTransition);
            bw.WriteSingle(m_timeRemaining);
            bw.WriteSingle(m_timeInTransition);
            bw.WriteBoolean(m_applySelfTransition);
            bw.WriteBoolean(m_initializeCharacterPose);
            bw.Position += 6;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_characterPoseAtBeginningOfTransition = xd.ReadQSTransformArray(xe, nameof(m_characterPoseAtBeginningOfTransition));
            m_timeRemaining = xd.ReadSingle(xe, nameof(m_timeRemaining));
            m_timeInTransition = xd.ReadSingle(xe, nameof(m_timeInTransition));
            m_applySelfTransition = xd.ReadBoolean(xe, nameof(m_applySelfTransition));
            m_initializeCharacterPose = xd.ReadBoolean(xe, nameof(m_initializeCharacterPose));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteQSTransformArray(xe, nameof(m_characterPoseAtBeginningOfTransition), m_characterPoseAtBeginningOfTransition);
            xs.WriteFloat(xe, nameof(m_timeRemaining), m_timeRemaining);
            xs.WriteFloat(xe, nameof(m_timeInTransition), m_timeInTransition);
            xs.WriteBoolean(xe, nameof(m_applySelfTransition), m_applySelfTransition);
            xs.WriteBoolean(xe, nameof(m_initializeCharacterPose), m_initializeCharacterPose);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbBlendingTransitionEffectInternalState);
        }

        public bool Equals(hkbBlendingTransitionEffectInternalState? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

