using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbStateMachineDelayedTransitionInfo Signature: 0x26d5499 size: 24 flags: FLAGS_NONE

    // m_delayedTransition m_class: hkbStateMachineProspectiveTransitionInfo Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_timeDelayed m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_isDelayedTransitionReturnToPreviousState m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 20 flags: FLAGS_NONE enum: 
    // m_wasInAbutRangeLastFrame m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 21 flags: FLAGS_NONE enum: 
    internal partial class hkbStateMachineDelayedTransitionInfo : IHavokObject, IEquatable<hkbStateMachineDelayedTransitionInfo?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbStateMachineProspectiveTransitionInfo m_delayedTransition { set; get; } = new();
        [field: HavokValueMember]
        public float m_timeDelayed { set; get; }
        [field: HavokValueMember]
        public bool m_isDelayedTransitionReturnToPreviousState { set; get; }
        [field: HavokValueMember]
        public bool m_wasInAbutRangeLastFrame { set; get; }

        public virtual uint Signature { get; internal set; } = 0x26d5499;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadInlineObject(br, m_delayedTransition, nameof(m_delayedTransition));
            m_timeDelayed = br.ReadSingle();
            m_isDelayedTransitionReturnToPreviousState = br.ReadBoolean();
            m_wasInAbutRangeLastFrame = br.ReadBoolean();
            br.Position += 2;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteInlineObject(bw, m_delayedTransition, nameof(m_delayedTransition));
            bw.WriteSingle(m_timeDelayed);
            bw.WriteBoolean(m_isDelayedTransitionReturnToPreviousState);
            bw.WriteBoolean(m_wasInAbutRangeLastFrame);
            bw.Position += 2;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_delayedTransition = xd.ReadClass<hkbStateMachineProspectiveTransitionInfo>(xe, nameof(m_delayedTransition));
            m_timeDelayed = xd.ReadSingle(xe, nameof(m_timeDelayed));
            m_isDelayedTransitionReturnToPreviousState = xd.ReadBoolean(xe, nameof(m_isDelayedTransitionReturnToPreviousState));
            m_wasInAbutRangeLastFrame = xd.ReadBoolean(xe, nameof(m_wasInAbutRangeLastFrame));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClass<hkbStateMachineProspectiveTransitionInfo>(xe, nameof(m_delayedTransition), m_delayedTransition);
            xs.WriteFloat(xe, nameof(m_timeDelayed), m_timeDelayed);
            xs.WriteBoolean(xe, nameof(m_isDelayedTransitionReturnToPreviousState), m_isDelayedTransitionReturnToPreviousState);
            xs.WriteBoolean(xe, nameof(m_wasInAbutRangeLastFrame), m_wasInAbutRangeLastFrame);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbStateMachineDelayedTransitionInfo);
        }

        public bool Equals(hkbStateMachineDelayedTransitionInfo? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

