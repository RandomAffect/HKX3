using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbSenseHandleModifierRange Signature: 0xfb56b692 size: 32 flags: FLAGS_NONE

    // m_event m_class: hkbEventProperty Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_minDistance m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_maxDistance m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 20 flags: FLAGS_NONE enum: 
    // m_ignoreHandle m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    internal partial class hkbSenseHandleModifierRange : IHavokObject, IEquatable<hkbSenseHandleModifierRange?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbEventProperty m_event { set; get; } = new();
        [field: HavokValueMember]
        public float m_minDistance { set; get; }
        [field: HavokValueMember]
        public float m_maxDistance { set; get; }
        [field: HavokValueMember]
        public bool m_ignoreHandle { set; get; }

        public virtual uint Signature { get; internal set; } = 0xfb56b692;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadInlineObject(br, m_event, nameof(m_event));
            m_minDistance = br.ReadSingle();
            m_maxDistance = br.ReadSingle();
            m_ignoreHandle = br.ReadBoolean();
            br.Position += 7;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteInlineObject(bw, m_event, nameof(m_event));
            bw.WriteSingle(m_minDistance);
            bw.WriteSingle(m_maxDistance);
            bw.WriteBoolean(m_ignoreHandle);
            bw.Position += 7;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_event = xd.ReadClass<hkbEventProperty>(xe, nameof(m_event));
            m_minDistance = xd.ReadSingle(xe, nameof(m_minDistance));
            m_maxDistance = xd.ReadSingle(xe, nameof(m_maxDistance));
            m_ignoreHandle = xd.ReadBoolean(xe, nameof(m_ignoreHandle));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClass<hkbEventProperty>(xe, nameof(m_event), m_event);
            xs.WriteFloat(xe, nameof(m_minDistance), m_minDistance);
            xs.WriteFloat(xe, nameof(m_maxDistance), m_maxDistance);
            xs.WriteBoolean(xe, nameof(m_ignoreHandle), m_ignoreHandle);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbSenseHandleModifierRange);
        }

        public bool Equals(hkbSenseHandleModifierRange? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

