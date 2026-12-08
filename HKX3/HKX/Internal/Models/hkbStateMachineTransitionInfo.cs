using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbStateMachineTransitionInfo Signature: 0xcdec8025 size: 72 flags: FLAGS_NONE

    // m_triggerInterval m_class: hkbStateMachineTimeInterval Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_initiateInterval m_class: hkbStateMachineTimeInterval Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_transition m_class: hkbTransitionEffect Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_condition m_class: hkbCondition Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 40 flags: FLAGS_NONE enum: 
    // m_eventId m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    // m_toStateId m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 52 flags: FLAGS_NONE enum: 
    // m_fromNestedStateId m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 56 flags: FLAGS_NONE enum: 
    // m_toNestedStateId m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 60 flags: FLAGS_NONE enum: 
    // m_priority m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 64 flags: FLAGS_NONE enum: 
    // m_flags m_class:  Type.TYPE_FLAGS Type.TYPE_INT16 arrSize: 0 offset: 66 flags: FLAGS_NONE enum: TransitionFlags
    internal partial class hkbStateMachineTransitionInfo : IHavokObject, IEquatable<hkbStateMachineTransitionInfo?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbStateMachineTimeInterval m_triggerInterval { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbStateMachineTimeInterval m_initiateInterval { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbTransitionEffect? m_transition { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbCondition? m_condition { set; get; }
        [field: HavokValueMember]
        public int m_eventId { set; get; }
        [field: HavokValueMember]
        public int m_toStateId { set; get; }
        [field: HavokValueMember]
        public int m_fromNestedStateId { set; get; }
        [field: HavokValueMember]
        public int m_toNestedStateId { set; get; }
        [field: HavokValueMember]
        public short m_priority { set; get; }
        [field: HavokValueMember]
        public short m_flags { set; get; }

        public virtual uint Signature { get; internal set; } = 0xcdec8025;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadInlineObject(br, m_triggerInterval, nameof(m_triggerInterval));
            des.ReadInlineObject(br, m_initiateInterval, nameof(m_initiateInterval));
            m_transition = des.ReadClassPointer<hkbTransitionEffect>(br);
            m_condition = des.ReadClassPointer<hkbCondition>(br);
            m_eventId = br.ReadInt32();
            m_toStateId = br.ReadInt32();
            m_fromNestedStateId = br.ReadInt32();
            m_toNestedStateId = br.ReadInt32();
            m_priority = br.ReadInt16();
            m_flags = br.ReadInt16();
            br.Position += 4;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteInlineObject(bw, m_triggerInterval, nameof(m_triggerInterval));
            s.WriteInlineObject(bw, m_initiateInterval, nameof(m_initiateInterval));
            s.WriteClassPointer(bw, m_transition);
            s.WriteClassPointer(bw, m_condition);
            bw.WriteInt32(m_eventId);
            bw.WriteInt32(m_toStateId);
            bw.WriteInt32(m_fromNestedStateId);
            bw.WriteInt32(m_toNestedStateId);
            bw.WriteInt16(m_priority);
            bw.WriteInt16(m_flags);
            bw.Position += 4;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_triggerInterval = xd.ReadClass<hkbStateMachineTimeInterval>(xe, nameof(m_triggerInterval));
            m_initiateInterval = xd.ReadClass<hkbStateMachineTimeInterval>(xe, nameof(m_initiateInterval));
            m_transition = xd.ReadClassPointer<hkbTransitionEffect>(xe, nameof(m_transition));
            m_condition = xd.ReadClassPointer<hkbCondition>(xe, nameof(m_condition));
            m_eventId = xd.ReadInt32(xe, nameof(m_eventId));
            m_toStateId = xd.ReadInt32(xe, nameof(m_toStateId));
            m_fromNestedStateId = xd.ReadInt32(xe, nameof(m_fromNestedStateId));
            m_toNestedStateId = xd.ReadInt32(xe, nameof(m_toNestedStateId));
            m_priority = xd.ReadInt16(xe, nameof(m_priority));
            m_flags = xd.ReadFlag<TransitionFlags, short>(xe, nameof(m_flags));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClass<hkbStateMachineTimeInterval>(xe, nameof(m_triggerInterval), m_triggerInterval);
            xs.WriteClass<hkbStateMachineTimeInterval>(xe, nameof(m_initiateInterval), m_initiateInterval);
            xs.WriteClassPointer(xe, nameof(m_transition), m_transition);
            xs.WriteClassPointer(xe, nameof(m_condition), m_condition);
            xs.WriteNumber(xe, nameof(m_eventId), m_eventId);
            xs.WriteNumber(xe, nameof(m_toStateId), m_toStateId);
            xs.WriteNumber(xe, nameof(m_fromNestedStateId), m_fromNestedStateId);
            xs.WriteNumber(xe, nameof(m_toNestedStateId), m_toNestedStateId);
            xs.WriteNumber(xe, nameof(m_priority), m_priority);
            xs.WriteFlag<TransitionFlags, short>(xe, nameof(m_flags), m_flags);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbStateMachineTransitionInfo);
        }

        public bool Equals(hkbStateMachineTransitionInfo? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

