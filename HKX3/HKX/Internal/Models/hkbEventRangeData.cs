using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbEventRangeData Signature: 0x6cb92c76 size: 32 flags: FLAGS_NONE

    // m_upperBound m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_event m_class: hkbEventProperty Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_eventMode m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 24 flags: FLAGS_NONE enum: EventRangeMode
    internal partial class hkbEventRangeData : IHavokObject, IEquatable<hkbEventRangeData?>
    {
        [field: HavokValueMember]
        public float m_upperBound { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbEventProperty m_event { set; get; } = new();
        [field: HavokValueMember]
        public sbyte m_eventMode { set; get; }

        public virtual uint Signature { get; internal set; } = 0x6cb92c76;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_upperBound = br.ReadSingle();
            br.Position += 4;
            des.ReadInlineObject(br, m_event, nameof(m_event));
            m_eventMode = br.ReadSByte();
            br.Position += 7;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteSingle(m_upperBound);
            bw.Position += 4;
            s.WriteInlineObject(bw, m_event, nameof(m_event));
            bw.WriteSByte(m_eventMode);
            bw.Position += 7;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_upperBound = xd.ReadSingle(xe, nameof(m_upperBound));
            m_event = xd.ReadClass<hkbEventProperty>(xe, nameof(m_event));
            m_eventMode = xd.ReadFlag<EventRangeMode, sbyte>(xe, nameof(m_eventMode));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteFloat(xe, nameof(m_upperBound), m_upperBound);
            xs.WriteClass<hkbEventProperty>(xe, nameof(m_event), m_event);
            xs.WriteEnum<EventRangeMode, sbyte>(xe, nameof(m_eventMode), m_eventMode);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbEventRangeData);
        }

        public bool Equals(hkbEventRangeData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

