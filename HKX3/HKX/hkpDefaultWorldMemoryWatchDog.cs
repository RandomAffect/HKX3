using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpDefaultWorldMemoryWatchDog Signature: 0x77d6b19f size: 24 flags: FLAGS_NONE

    // m_freeHeapMemoryRequested m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkpDefaultWorldMemoryWatchDog : hkWorldMemoryAvailableWatchDog, IEquatable<hkpDefaultWorldMemoryWatchDog?>
    {
        [field: HavokValueMember]
        public int m_freeHeapMemoryRequested { set; get; }

        public override uint Signature { get; internal set; } = 0x77d6b19f;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_freeHeapMemoryRequested = br.ReadInt32();
            br.Position += 4;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteInt32(m_freeHeapMemoryRequested);
            bw.Position += 4;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_freeHeapMemoryRequested = xd.ReadInt32(xe, nameof(m_freeHeapMemoryRequested));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_freeHeapMemoryRequested), m_freeHeapMemoryRequested);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpDefaultWorldMemoryWatchDog);
        }

        public bool Equals(hkpDefaultWorldMemoryWatchDog? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

