using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbStateMachineNestedStateMachineData Signature: 0x7358f5da size: 16 flags: FLAGS_NONE

    // m_nestedStateMachine m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 0 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_eventIdMap m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 8 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkbStateMachineNestedStateMachineData : IHavokObject, IEquatable<hkbStateMachineNestedStateMachineData?>
    {
        private object? m_nestedStateMachine { set; get; }
        private object? m_eventIdMap { set; get; }

        public virtual uint Signature { get; internal set; } = 0x7358f5da;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadEmptyPointer(br);
            des.ReadEmptyPointer(br);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteVoidPointer(bw);
            s.WriteVoidPointer(bw);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            xd.ReadEmptyPointer(xe, nameof(m_nestedStateMachine));
            xd.ReadEmptyPointer(xe, nameof(m_eventIdMap));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteEmptyPointer(xe, nameof(m_nestedStateMachine));
            xs.WriteEmptyPointer(xe, nameof(m_eventIdMap));
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbStateMachineNestedStateMachineData);
        }

        public bool Equals(hkbStateMachineNestedStateMachineData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

