using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbStateMachineProspectiveTransitionInfo Signature: 0x3ab09a2e size: 16 flags: FLAGS_NONE

    // m_transitionInfoReference m_class: hkbStateMachineTransitionInfoReference Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_transitionInfoReferenceForTE m_class: hkbStateMachineTransitionInfoReference Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 6 flags: FLAGS_NONE enum: 
    // m_toStateId m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 12 flags: FLAGS_NONE enum: 
    internal partial class hkbStateMachineProspectiveTransitionInfo : IHavokObject, IEquatable<hkbStateMachineProspectiveTransitionInfo?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbStateMachineTransitionInfoReference m_transitionInfoReference { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbStateMachineTransitionInfoReference m_transitionInfoReferenceForTE { set; get; } = new();
        [field: HavokValueMember]
        public int m_toStateId { set; get; }

        public virtual uint Signature { get; internal set; } = 0x3ab09a2e;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadInlineObject(br, m_transitionInfoReference, nameof(m_transitionInfoReference));
            des.ReadInlineObject(br, m_transitionInfoReferenceForTE, nameof(m_transitionInfoReferenceForTE));
            m_toStateId = br.ReadInt32();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteInlineObject(bw, m_transitionInfoReference, nameof(m_transitionInfoReference));
            s.WriteInlineObject(bw, m_transitionInfoReferenceForTE, nameof(m_transitionInfoReferenceForTE));
            bw.WriteInt32(m_toStateId);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_transitionInfoReference = xd.ReadClass<hkbStateMachineTransitionInfoReference>(xe, nameof(m_transitionInfoReference));
            m_transitionInfoReferenceForTE = xd.ReadClass<hkbStateMachineTransitionInfoReference>(xe, nameof(m_transitionInfoReferenceForTE));
            m_toStateId = xd.ReadInt32(xe, nameof(m_toStateId));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClass<hkbStateMachineTransitionInfoReference>(xe, nameof(m_transitionInfoReference), m_transitionInfoReference);
            xs.WriteClass<hkbStateMachineTransitionInfoReference>(xe, nameof(m_transitionInfoReferenceForTE), m_transitionInfoReferenceForTE);
            xs.WriteNumber(xe, nameof(m_toStateId), m_toStateId);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbStateMachineProspectiveTransitionInfo);
        }

        public bool Equals(hkbStateMachineProspectiveTransitionInfo? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

