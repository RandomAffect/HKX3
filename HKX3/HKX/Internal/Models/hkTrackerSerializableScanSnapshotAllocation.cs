using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkTrackerSerializableScanSnapshotAllocation Signature: 0x9ab3a6ac size: 24 flags: FLAGS_NONE

    // m_start m_class:  Type.TYPE_ULONG Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_size m_class:  Type.TYPE_ULONG Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_traceId m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    internal partial class hkTrackerSerializableScanSnapshotAllocation : IHavokObject, IEquatable<hkTrackerSerializableScanSnapshotAllocation?>
    {
        [field: HavokValueMember]
        public ulong m_start { set; get; }
        [field: HavokValueMember]
        public ulong m_size { set; get; }
        [field: HavokValueMember]
        public int m_traceId { set; get; }

        public virtual uint Signature { get; internal set; } = 0x9ab3a6ac;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_start = br.ReadUInt64();
            m_size = br.ReadUInt64();
            m_traceId = br.ReadInt32();
            br.Position += 4;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteUInt64(m_start);
            bw.WriteUInt64(m_size);
            bw.WriteInt32(m_traceId);
            bw.Position += 4;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_start = xd.ReadUInt64(xe, nameof(m_start));
            m_size = xd.ReadUInt64(xe, nameof(m_size));
            m_traceId = xd.ReadInt32(xe, nameof(m_traceId));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_start), m_start);
            xs.WriteNumber(xe, nameof(m_size), m_size);
            xs.WriteNumber(xe, nameof(m_traceId), m_traceId);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkTrackerSerializableScanSnapshotAllocation);
        }

        public bool Equals(hkTrackerSerializableScanSnapshotAllocation? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

