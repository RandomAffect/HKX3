using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbMessageLog Signature: 0x26a196c5 size: 16 flags: FLAGS_NONE

    // m_messages m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 0 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_maxMessages m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 8 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    internal partial class hkbMessageLog : IHavokObject, IEquatable<hkbMessageLog?>
    {
        private object? m_messages { set; get; }
        [field: HavokValueMember]
        private int m_maxMessages { set; get; }

        public virtual uint Signature { get; internal set; } = 0x26a196c5;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadEmptyPointer(br);
            m_maxMessages = br.ReadInt32();
            br.Position += 4;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteVoidPointer(bw);
            bw.WriteInt32(m_maxMessages);
            bw.Position += 4;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            xd.ReadEmptyPointer(xe, nameof(m_messages));
            m_maxMessages = xd.ReadInt32(xe, nameof(m_maxMessages));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteEmptyPointer(xe, nameof(m_messages));
            xs.WriteNumber(xe, nameof(m_maxMessages), m_maxMessages);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbMessageLog);
        }

        public bool Equals(hkbMessageLog? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

