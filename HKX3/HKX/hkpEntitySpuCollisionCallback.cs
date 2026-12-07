using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpEntitySpuCollisionCallback Signature: 0x81147f05 size: 16 flags: FLAGS_NONE

    // m_util m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 0 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_capacity m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 8 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_eventFilter m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 10 flags: FLAGS_NONE enum: 
    // m_userFilter m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 11 flags: FLAGS_NONE enum: 
    internal partial class hkpEntitySpuCollisionCallback : IHavokObject, IEquatable<hkpEntitySpuCollisionCallback?>
    {
        private object? m_util { set; get; }
        [field: HavokValueMember]
        private ushort m_capacity { set; get; }
        [field: HavokValueMember]
        public byte m_eventFilter { set; get; }
        [field: HavokValueMember]
        public byte m_userFilter { set; get; }

        public virtual uint Signature { get; internal set; } = 0x81147f05;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadEmptyPointer(br);
            m_capacity = br.ReadUInt16();
            m_eventFilter = br.ReadByte();
            m_userFilter = br.ReadByte();
            br.Position += 4;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteVoidPointer(bw);
            bw.WriteUInt16(m_capacity);
            bw.WriteByte(m_eventFilter);
            bw.WriteByte(m_userFilter);
            bw.Position += 4;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            xd.ReadEmptyPointer(xe, nameof(m_util));
            m_capacity = xd.ReadUInt16(xe, nameof(m_capacity));
            m_eventFilter = xd.ReadByte(xe, nameof(m_eventFilter));
            m_userFilter = xd.ReadByte(xe, nameof(m_userFilter));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteEmptyPointer(xe, nameof(m_util));
            xs.WriteNumber(xe, nameof(m_capacity), m_capacity);
            xs.WriteNumber(xe, nameof(m_eventFilter), m_eventFilter);
            xs.WriteNumber(xe, nameof(m_userFilter), m_userFilter);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpEntitySpuCollisionCallback);
        }

        public bool Equals(hkpEntitySpuCollisionCallback? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

