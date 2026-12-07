using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbStateMachineTransitionInfoReference Signature: 0x9810c2d0 size: 6 flags: FLAGS_NONE

    // m_fromStateIndex m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_transitionIndex m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 2 flags: FLAGS_NONE enum: 
    // m_stateMachineId m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    internal partial class hkbStateMachineTransitionInfoReference : IHavokObject, IEquatable<hkbStateMachineTransitionInfoReference?>
    {
        [field: HavokValueMember]
        public short m_fromStateIndex { set; get; }
        [field: HavokValueMember]
        public short m_transitionIndex { set; get; }
        [field: HavokValueMember]
        public short m_stateMachineId { set; get; }

        public virtual uint Signature { get; internal set; } = 0x9810c2d0;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_fromStateIndex = br.ReadInt16();
            m_transitionIndex = br.ReadInt16();
            m_stateMachineId = br.ReadInt16();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteInt16(m_fromStateIndex);
            bw.WriteInt16(m_transitionIndex);
            bw.WriteInt16(m_stateMachineId);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_fromStateIndex = xd.ReadInt16(xe, nameof(m_fromStateIndex));
            m_transitionIndex = xd.ReadInt16(xe, nameof(m_transitionIndex));
            m_stateMachineId = xd.ReadInt16(xe, nameof(m_stateMachineId));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_fromStateIndex), m_fromStateIndex);
            xs.WriteNumber(xe, nameof(m_transitionIndex), m_transitionIndex);
            xs.WriteNumber(xe, nameof(m_stateMachineId), m_stateMachineId);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbStateMachineTransitionInfoReference);
        }

        public bool Equals(hkbStateMachineTransitionInfoReference? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

