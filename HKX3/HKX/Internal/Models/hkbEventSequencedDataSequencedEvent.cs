using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbEventSequencedDataSequencedEvent Signature: 0x9139b821 size: 32 flags: FLAGS_NONE

    // m_event m_class: hkbEvent Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_time m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    internal partial class hkbEventSequencedDataSequencedEvent : IHavokObject, IEquatable<hkbEventSequencedDataSequencedEvent?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbEvent m_event { set; get; } = new();
        [field: HavokValueMember]
        public float m_time { set; get; }

        public virtual uint Signature { get; internal set; } = 0x9139b821;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadInlineObject(br, m_event, nameof(m_event));
            m_time = br.ReadSingle();
            br.Position += 4;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteInlineObject(bw, m_event, nameof(m_event));
            bw.WriteSingle(m_time);
            bw.Position += 4;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_event = xd.ReadClass<hkbEvent>(xe, nameof(m_event));
            m_time = xd.ReadSingle(xe, nameof(m_time));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClass<hkbEvent>(xe, nameof(m_event), m_event);
            xs.WriteFloat(xe, nameof(m_time), m_time);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbEventSequencedDataSequencedEvent);
        }

        public bool Equals(hkbEventSequencedDataSequencedEvent? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

