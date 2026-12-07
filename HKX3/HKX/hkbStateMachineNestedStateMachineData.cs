using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbStateMachineNestedStateMachineData Signature: 0x7358f5da size: 16 flags: FLAGS_NONE

    // m_nestedStateMachine m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 0 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_eventIdMap m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 8 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    internal partial class hkbStateMachineNestedStateMachineData : IHavokObject, IEquatable<hkbStateMachineNestedStateMachineData?>
    {
        private object? m_nestedStateMachine { set; get; }
        private object? m_eventIdMap { set; get; }

        /// \brief Names the ignored pointer slots starting at m_nestedStateMachine in serialization order.
        private static readonly string[] s_ignoredStateMachinePointers =
        [
            nameof(m_nestedStateMachine),
            nameof(m_eventIdMap),
        ];

        public virtual uint Signature { get; internal set; } = 0x7358f5da;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            foreach (var _ in s_ignoredStateMachinePointers)
                des.ReadEmptyPointer(br);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            foreach (var _ in s_ignoredStateMachinePointers)
                s.WriteVoidPointer(bw);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            foreach (var name in s_ignoredStateMachinePointers)
                xd.ReadEmptyPointer(xe, name);
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            foreach (var name in s_ignoredStateMachinePointers)
                xs.WriteEmptyPointer(xe, name);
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

