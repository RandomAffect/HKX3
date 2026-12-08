using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbHandIkControlsModifierHand Signature: 0x9c72e9e3 size: 112 flags: FLAGS_NONE

    // m_controlData m_class: hkbHandIkControlData Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_handIndex m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 96 flags: FLAGS_NONE enum: 
    // m_enable m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 100 flags: FLAGS_NONE enum: 
    internal partial class hkbHandIkControlsModifierHand : IHavokObject, IEquatable<hkbHandIkControlsModifierHand?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbHandIkControlData m_controlData { set; get; } = new();
        [field: HavokValueMember]
        public int m_handIndex { set; get; }
        [field: HavokValueMember]
        public bool m_enable { set; get; }

        public virtual uint Signature { get; internal set; } = 0x9c72e9e3;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadInlineObject(br, m_controlData, nameof(m_controlData));
            m_handIndex = br.ReadInt32();
            m_enable = br.ReadBoolean();
            br.Position += 11;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteInlineObject(bw, m_controlData, nameof(m_controlData));
            bw.WriteInt32(m_handIndex);
            bw.WriteBoolean(m_enable);
            bw.Position += 11;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_controlData = xd.ReadClass<hkbHandIkControlData>(xe, nameof(m_controlData));
            m_handIndex = xd.ReadInt32(xe, nameof(m_handIndex));
            m_enable = xd.ReadBoolean(xe, nameof(m_enable));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClass<hkbHandIkControlData>(xe, nameof(m_controlData), m_controlData);
            xs.WriteNumber(xe, nameof(m_handIndex), m_handIndex);
            xs.WriteBoolean(xe, nameof(m_enable), m_enable);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbHandIkControlsModifierHand);
        }

        public bool Equals(hkbHandIkControlsModifierHand? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

