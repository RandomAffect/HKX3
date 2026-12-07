using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbCharacterDataCharacterControllerInfo Signature: 0xa0f415bf size: 24 flags: FLAGS_NONE

    // m_capsuleHeight m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_capsuleRadius m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    // m_collisionFilterInfo m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_characterControllerCinfo m_class: hkpCharacterControllerCinfo Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    internal partial class hkbCharacterDataCharacterControllerInfo : IHavokObject, IEquatable<hkbCharacterDataCharacterControllerInfo?>
    {
        [field: HavokValueMember]
        public float m_capsuleHeight { set; get; }
        [field: HavokValueMember]
        public float m_capsuleRadius { set; get; }
        [field: HavokValueMember]
        public uint m_collisionFilterInfo { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpCharacterControllerCinfo? m_characterControllerCinfo { set; get; }

        public virtual uint Signature { get; internal set; } = 0xa0f415bf;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_capsuleHeight = br.ReadSingle();
            m_capsuleRadius = br.ReadSingle();
            m_collisionFilterInfo = br.ReadUInt32();
            br.Position += 4;
            m_characterControllerCinfo = des.ReadClassPointer<hkpCharacterControllerCinfo>(br);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteSingle(m_capsuleHeight);
            bw.WriteSingle(m_capsuleRadius);
            bw.WriteUInt32(m_collisionFilterInfo);
            bw.Position += 4;
            s.WriteClassPointer(bw, m_characterControllerCinfo);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_capsuleHeight = xd.ReadSingle(xe, nameof(m_capsuleHeight));
            m_capsuleRadius = xd.ReadSingle(xe, nameof(m_capsuleRadius));
            m_collisionFilterInfo = xd.ReadUInt32(xe, nameof(m_collisionFilterInfo));
            m_characterControllerCinfo = xd.ReadClassPointer<hkpCharacterControllerCinfo>(xe, nameof(m_characterControllerCinfo));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteFloat(xe, nameof(m_capsuleHeight), m_capsuleHeight);
            xs.WriteFloat(xe, nameof(m_capsuleRadius), m_capsuleRadius);
            xs.WriteNumber(xe, nameof(m_collisionFilterInfo), m_collisionFilterInfo);
            xs.WriteClassPointer(xe, nameof(m_characterControllerCinfo), m_characterControllerCinfo);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbCharacterDataCharacterControllerInfo);
        }

        public bool Equals(hkbCharacterDataCharacterControllerInfo? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

