using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkMultiThreadCheck Signature: 0x11e4408b size: 12 flags: FLAGS_NONE

    // m_threadId m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 0 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_stackTraceId m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 4 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_markCount m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 8 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_markBitStack m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 10 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    internal partial class hkMultiThreadCheck : IHavokObject, IEquatable<hkMultiThreadCheck?>
    {
        [field: HavokValueMember]
        private uint m_threadId { set; get; }
        [field: HavokValueMember]
        private int m_stackTraceId { set; get; }
        [field: HavokValueMember]
        private ushort m_markCount { set; get; }
        [field: HavokValueMember]
        private ushort m_markBitStack { set; get; }

        public virtual uint Signature { get; internal set; } = 0x11e4408b;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_threadId = br.ReadUInt32();
            m_stackTraceId = br.ReadInt32();
            m_markCount = br.ReadUInt16();
            m_markBitStack = br.ReadUInt16();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteUInt32(m_threadId);
            bw.WriteInt32(m_stackTraceId);
            bw.WriteUInt16(m_markCount);
            bw.WriteUInt16(m_markBitStack);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_threadId = xd.ReadUInt32(xe, nameof(m_threadId));
            m_stackTraceId = xd.ReadInt32(xe, nameof(m_stackTraceId));
            m_markCount = xd.ReadUInt16(xe, nameof(m_markCount));
            m_markBitStack = xd.ReadUInt16(xe, nameof(m_markBitStack));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_threadId), m_threadId);
            xs.WriteNumber(xe, nameof(m_stackTraceId), m_stackTraceId);
            xs.WriteNumber(xe, nameof(m_markCount), m_markCount);
            xs.WriteNumber(xe, nameof(m_markBitStack), m_markBitStack);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkMultiThreadCheck);
        }

        public bool Equals(hkMultiThreadCheck? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

