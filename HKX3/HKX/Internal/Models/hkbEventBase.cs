using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbEventBase Signature: 0x76bddb31 size: 16 flags: FLAGS_NONE

    // m_id m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_payload m_class: hkbEventPayload Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    internal partial class hkbEventBase : IHavokObject, IEquatable<hkbEventBase?>
    {
        [field: HavokValueMember]
        public int m_id { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbEventPayload? m_payload { set; get; }

        public virtual uint Signature { get; internal set; } = 0x76bddb31;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_id = br.ReadInt32();
            br.Position += 4;
            m_payload = des.ReadClassPointer<hkbEventPayload>(br);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteInt32(m_id);
            bw.Position += 4;
            s.WriteClassPointer(bw, m_payload);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_id = xd.ReadInt32(xe, nameof(m_id));
            m_payload = xd.ReadClassPointer<hkbEventPayload>(xe, nameof(m_payload));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_id), m_id);
            xs.WriteClassPointer(xe, nameof(m_payload), m_payload);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbEventBase);
        }

        public bool Equals(hkbEventBase? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

