using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpSerializedTrack1nInfo Signature: 0xf12d48d9 size: 32 flags: FLAGS_NONE

    // m_sectors m_class: hkpAgent1nSector Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_subTracks m_class: hkpSerializedSubTrack1nInfo Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    internal partial class hkpSerializedTrack1nInfo : IHavokObject, IEquatable<hkpSerializedTrack1nInfo?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkpAgent1nSector?> m_sectors { set; get; } = Array.Empty<hkpAgent1nSector?>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkpSerializedSubTrack1nInfo?> m_subTracks { set; get; } = Array.Empty<hkpSerializedSubTrack1nInfo?>();

        public virtual uint Signature { get; internal set; } = 0xf12d48d9;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_sectors = des.ReadClassPointerArray<hkpAgent1nSector>(br);
            m_subTracks = des.ReadClassPointerArray<hkpSerializedSubTrack1nInfo>(br);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteClassPointerArray(bw, m_sectors);
            s.WriteClassPointerArray(bw, m_subTracks);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_sectors = xd.ReadClassPointerArray<hkpAgent1nSector>(xe, nameof(m_sectors));
            m_subTracks = xd.ReadClassPointerArray<hkpSerializedSubTrack1nInfo>(xe, nameof(m_subTracks));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClassPointerArray(xe, nameof(m_sectors), m_sectors);
            xs.WriteClassPointerArray(xe, nameof(m_subTracks), m_subTracks);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpSerializedTrack1nInfo);
        }

        public bool Equals(hkpSerializedTrack1nInfo? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

