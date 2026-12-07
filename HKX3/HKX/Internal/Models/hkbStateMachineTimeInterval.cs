using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbStateMachineTimeInterval Signature: 0x60a881e5 size: 16 flags: FLAGS_NONE

    // m_enterEventId m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_exitEventId m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    // m_enterTime m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_exitTime m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 12 flags: FLAGS_NONE enum: 
    internal partial class hkbStateMachineTimeInterval : IHavokObject, IEquatable<hkbStateMachineTimeInterval?>
    {
        [field: HavokValueMember]
        public int m_enterEventId { set; get; }
        [field: HavokValueMember]
        public int m_exitEventId { set; get; }
        [field: HavokValueMember]
        public float m_enterTime { set; get; }
        [field: HavokValueMember]
        public float m_exitTime { set; get; }

        public virtual uint Signature { get; internal set; } = 0x60a881e5;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_enterEventId = br.ReadInt32();
            m_exitEventId = br.ReadInt32();
            m_enterTime = br.ReadSingle();
            m_exitTime = br.ReadSingle();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteInt32(m_enterEventId);
            bw.WriteInt32(m_exitEventId);
            bw.WriteSingle(m_enterTime);
            bw.WriteSingle(m_exitTime);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_enterEventId = xd.ReadInt32(xe, nameof(m_enterEventId));
            m_exitEventId = xd.ReadInt32(xe, nameof(m_exitEventId));
            m_enterTime = xd.ReadSingle(xe, nameof(m_enterTime));
            m_exitTime = xd.ReadSingle(xe, nameof(m_exitTime));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_enterEventId), m_enterEventId);
            xs.WriteNumber(xe, nameof(m_exitEventId), m_exitEventId);
            xs.WriteFloat(xe, nameof(m_enterTime), m_enterTime);
            xs.WriteFloat(xe, nameof(m_exitTime), m_exitTime);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbStateMachineTimeInterval);
        }

        public bool Equals(hkbStateMachineTimeInterval? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

