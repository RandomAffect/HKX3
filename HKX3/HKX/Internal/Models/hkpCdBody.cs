using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpCdBody Signature: 0x54a4b841 size: 32 flags: FLAGS_NONE

    // m_shape m_class: hkpShape Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_shapeKey m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_motion m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 16 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_parent m_class: hkpCdBody Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 24 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    internal partial class hkpCdBody : IHavokObject, IEquatable<hkpCdBody?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpShape? m_shape { set; get; }
        [field: HavokValueMember]
        public uint m_shapeKey { set; get; }
        private object? m_motion { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        private hkpCdBody? m_parent { set; get; }

        public virtual uint Signature { get; internal set; } = 0x54a4b841;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_shape = des.ReadClassPointer<hkpShape>(br);
            m_shapeKey = br.ReadUInt32();
            br.Position += 4;
            des.ReadEmptyPointer(br);
            m_parent = des.ReadClassPointer<hkpCdBody>(br);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteClassPointer(bw, m_shape);
            bw.WriteUInt32(m_shapeKey);
            bw.Position += 4;
            s.WriteVoidPointer(bw);
            s.WriteClassPointer(bw, m_parent);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_shape = xd.ReadClassPointer<hkpShape>(xe, nameof(m_shape));
            m_shapeKey = xd.ReadUInt32(xe, nameof(m_shapeKey));
            xd.ReadEmptyPointer(xe, nameof(m_motion));
            m_parent = xd.ReadClassPointer<hkpCdBody>(xe, nameof(m_parent));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClassPointer(xe, nameof(m_shape), m_shape);
            xs.WriteNumber(xe, nameof(m_shapeKey), m_shapeKey);
            xs.WriteEmptyPointer(xe, nameof(m_motion));
            xs.WriteClassPointer(xe, nameof(m_parent), m_parent);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpCdBody);
        }

        public bool Equals(hkpCdBody? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

