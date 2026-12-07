using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpAction Signature: 0xbdf70a51 size: 48 flags: FLAGS_NONE

    // m_world m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 16 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_island m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 24 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_userData m_class:  Type.TYPE_ULONG Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_name m_class:  Type.TYPE_STRINGPTR Type.TYPE_VOID arrSize: 0 offset: 40 flags: FLAGS_NONE enum: 
    internal partial class hkpAction : hkReferencedObject, IEquatable<hkpAction?>
    {
        private object? m_world { set; get; }
        private object? m_island { set; get; }
        [field: HavokValueMember]
        public ulong m_userData { set; get; }
        [field: HavokValueMember]
        public string? m_name { set; get; } = "";

        /// \brief Names the ignored pointer slots starting at m_world in serialization order.
        private static readonly string[] s_ignoredWorldAndIslandPointers =
        [
            nameof(m_world),
            nameof(m_island),
        ];

        public override uint Signature { get; internal set; } = 0xbdf70a51;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            foreach (var _ in s_ignoredWorldAndIslandPointers)
                des.ReadEmptyPointer(br);
            m_userData = br.ReadUInt64();
            m_name = des.ReadStringPointer(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            foreach (var _ in s_ignoredWorldAndIslandPointers)
                s.WriteVoidPointer(bw);
            bw.WriteUInt64(m_userData);
            s.WriteStringPointer(bw, m_name);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            foreach (var name in s_ignoredWorldAndIslandPointers)
                xd.ReadEmptyPointer(xe, name);
            m_userData = xd.ReadUInt64(xe, nameof(m_userData));
            m_name = xd.ReadString(xe, nameof(m_name));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            foreach (var name in s_ignoredWorldAndIslandPointers)
                xs.WriteEmptyPointer(xe, name);
            xs.WriteNumber(xe, nameof(m_userData), m_userData);
            xs.WriteString(xe, nameof(m_name), m_name);
        }

        public bool Equals(hkpAction? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

