using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkxMaterialTextureStage Signature: 0xfa6facb2 size: 16 flags: FLAGS_NONE

    // m_texture m_class: hkReferencedObject Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_usageHint m_class:  Type.TYPE_ENUM Type.TYPE_INT32 arrSize: 0 offset: 8 flags: FLAGS_NONE enum: TextureType
    // m_tcoordChannel m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 12 flags: FLAGS_NONE enum: 
    internal partial class hkxMaterialTextureStage : IHavokObject, IEquatable<hkxMaterialTextureStage?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkReferencedObject? m_texture { set; get; }
        [field: HavokValueMember]
        public int m_usageHint { set; get; }
        [field: HavokValueMember]
        public int m_tcoordChannel { set; get; }

        public virtual uint Signature { get; internal set; } = 0xfa6facb2;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_texture = des.ReadClassPointer<hkReferencedObject>(br);
            m_usageHint = br.ReadInt32();
            m_tcoordChannel = br.ReadInt32();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteClassPointer(bw, m_texture);
            bw.WriteInt32(m_usageHint);
            bw.WriteInt32(m_tcoordChannel);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_texture = xd.ReadClassPointer<hkReferencedObject>(xe, nameof(m_texture));
            m_usageHint = xd.ReadFlag<TextureType, int>(xe, nameof(m_usageHint));
            m_tcoordChannel = xd.ReadInt32(xe, nameof(m_tcoordChannel));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClassPointer(xe, nameof(m_texture), m_texture);
            xs.WriteEnum<TextureType, int>(xe, nameof(m_usageHint), m_usageHint);
            xs.WriteNumber(xe, nameof(m_tcoordChannel), m_tcoordChannel);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkxMaterialTextureStage);
        }

        public bool Equals(hkxMaterialTextureStage? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

