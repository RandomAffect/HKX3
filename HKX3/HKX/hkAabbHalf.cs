using System;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkAabbHalf Signature: 0x1d716a17 size: 16 flags: FLAGS_NONE

    // m_data m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 6 offset: 0 flags: FLAGS_NONE enum: 
    // m_extras m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 2 offset: 12 flags: FLAGS_NONE enum: 
    public partial class hkAabbHalf : IHavokObject, IEquatable<hkAabbHalf?>
    {
        [field: HavokValueMember]
        public FixedArray<ushort> m_data { get; } = new(6);
        [field: HavokValueMember]
        public FixedArray<ushort> m_extras { get; } = new(2);

        public virtual uint Signature { get; internal set; } = 0x1d716a17;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadUInt16CStyleArray(br, m_data.Storage);
            des.ReadUInt16CStyleArray(br, m_extras.Storage);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteUInt16CStyleArray(bw, m_data.Storage);
            s.WriteUInt16CStyleArray(bw, m_extras.Storage);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            xd.ReadUInt16CStyleArray(xe, nameof(m_data), m_data.Storage);
            xd.ReadUInt16CStyleArray(xe, nameof(m_extras), m_extras.Storage);
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumberArray(xe, nameof(m_data), m_data.Storage, fixedLength: 6);
            xs.WriteNumberArray(xe, nameof(m_extras), m_extras.Storage, fixedLength: 2);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkAabbHalf);
        }

        public bool Equals(hkAabbHalf? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

