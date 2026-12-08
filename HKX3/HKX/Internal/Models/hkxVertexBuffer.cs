using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkxVertexBuffer Signature: 0x4ab10615 size: 136 flags: FLAGS_NONE

    // m_data m_class: hkxVertexBufferVertexData Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_desc m_class: hkxVertexDescription Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 120 flags: FLAGS_NONE enum: 
    internal partial class hkxVertexBuffer : hkReferencedObject, IEquatable<hkxVertexBuffer?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkxVertexBufferVertexData m_data { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkxVertexDescription m_desc { set; get; } = new();

        public override uint Signature { get; internal set; } = 0x4ab10615;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            des.ReadInlineObject(br, m_data, nameof(m_data));
            des.ReadInlineObject(br, m_desc, nameof(m_desc));
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteInlineObject(bw, m_data, nameof(m_data));
            s.WriteInlineObject(bw, m_desc, nameof(m_desc));
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_data = xd.ReadClass<hkxVertexBufferVertexData>(xe, nameof(m_data));
            m_desc = xd.ReadClass<hkxVertexDescription>(xe, nameof(m_desc));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClass<hkxVertexBufferVertexData>(xe, nameof(m_data), m_data);
            xs.WriteClass<hkxVertexDescription>(xe, nameof(m_desc), m_desc);
        }

        public bool Equals(hkxVertexBuffer? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

