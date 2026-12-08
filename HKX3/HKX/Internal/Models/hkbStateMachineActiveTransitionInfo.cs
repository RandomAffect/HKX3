using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbStateMachineActiveTransitionInfo Signature: 0xbb90d54f size: 40 flags: FLAGS_NONE

    // m_transitionEffect m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 0 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_transitionEffectInternalStateInfo m_class: hkbNodeInternalStateInfo Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_transitionInfoReference m_class: hkbStateMachineTransitionInfoReference Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_transitionInfoReferenceForTE m_class: hkbStateMachineTransitionInfoReference Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 22 flags: FLAGS_NONE enum: 
    // m_fromStateId m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 28 flags: FLAGS_NONE enum: 
    // m_toStateId m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_isReturnToPreviousState m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 36 flags: FLAGS_NONE enum: 
    internal partial class hkbStateMachineActiveTransitionInfo : IHavokObject, IEquatable<hkbStateMachineActiveTransitionInfo?>
    {
        private object? m_transitionEffect { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbNodeInternalStateInfo? m_transitionEffectInternalStateInfo { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbStateMachineTransitionInfoReference m_transitionInfoReference { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbStateMachineTransitionInfoReference m_transitionInfoReferenceForTE { set; get; } = new();
        [field: HavokValueMember]
        public int m_fromStateId { set; get; }
        [field: HavokValueMember]
        public int m_toStateId { set; get; }
        [field: HavokValueMember]
        public bool m_isReturnToPreviousState { set; get; }

        public virtual uint Signature { get; internal set; } = 0xbb90d54f;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadEmptyPointer(br);
            m_transitionEffectInternalStateInfo = des.ReadClassPointer<hkbNodeInternalStateInfo>(br);
            des.ReadInlineObject(br, m_transitionInfoReference, nameof(m_transitionInfoReference));
            des.ReadInlineObject(br, m_transitionInfoReferenceForTE, nameof(m_transitionInfoReferenceForTE));
            m_fromStateId = br.ReadInt32();
            m_toStateId = br.ReadInt32();
            m_isReturnToPreviousState = br.ReadBoolean();
            br.Position += 3;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteVoidPointer(bw);
            s.WriteClassPointer(bw, m_transitionEffectInternalStateInfo);
            s.WriteInlineObject(bw, m_transitionInfoReference, nameof(m_transitionInfoReference));
            s.WriteInlineObject(bw, m_transitionInfoReferenceForTE, nameof(m_transitionInfoReferenceForTE));
            bw.WriteInt32(m_fromStateId);
            bw.WriteInt32(m_toStateId);
            bw.WriteBoolean(m_isReturnToPreviousState);
            bw.Position += 3;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            xd.ReadEmptyPointer(xe, nameof(m_transitionEffect));
            m_transitionEffectInternalStateInfo = xd.ReadClassPointer<hkbNodeInternalStateInfo>(xe, nameof(m_transitionEffectInternalStateInfo));
            m_transitionInfoReference = xd.ReadClass<hkbStateMachineTransitionInfoReference>(xe, nameof(m_transitionInfoReference));
            m_transitionInfoReferenceForTE = xd.ReadClass<hkbStateMachineTransitionInfoReference>(xe, nameof(m_transitionInfoReferenceForTE));
            m_fromStateId = xd.ReadInt32(xe, nameof(m_fromStateId));
            m_toStateId = xd.ReadInt32(xe, nameof(m_toStateId));
            m_isReturnToPreviousState = xd.ReadBoolean(xe, nameof(m_isReturnToPreviousState));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteEmptyPointer(xe, nameof(m_transitionEffect));
            xs.WriteClassPointer(xe, nameof(m_transitionEffectInternalStateInfo), m_transitionEffectInternalStateInfo);
            xs.WriteClass<hkbStateMachineTransitionInfoReference>(xe, nameof(m_transitionInfoReference), m_transitionInfoReference);
            xs.WriteClass<hkbStateMachineTransitionInfoReference>(xe, nameof(m_transitionInfoReferenceForTE), m_transitionInfoReferenceForTE);
            xs.WriteNumber(xe, nameof(m_fromStateId), m_fromStateId);
            xs.WriteNumber(xe, nameof(m_toStateId), m_toStateId);
            xs.WriteBoolean(xe, nameof(m_isReturnToPreviousState), m_isReturnToPreviousState);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbStateMachineActiveTransitionInfo);
        }

        public bool Equals(hkbStateMachineActiveTransitionInfo? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

