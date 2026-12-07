using System;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkPackfileSectionHeader Signature: 0xf2a92154 size: 48 flags: FLAGS_NONE

    // m_sectionTag m_class:  Type.TYPE_CHAR Type.TYPE_VOID arrSize: 19 offset: 0 flags: FLAGS_NONE enum: 
    // m_nullByte m_class:  Type.TYPE_CHAR Type.TYPE_VOID arrSize: 0 offset: 19 flags: FLAGS_NONE enum: 
    // m_absoluteDataStart m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 20 flags: FLAGS_NONE enum: 
    // m_localFixupsOffset m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_globalFixupsOffset m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 28 flags: FLAGS_NONE enum: 
    // m_virtualFixupsOffset m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_exportsOffset m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 36 flags: FLAGS_NONE enum: 
    // m_importsOffset m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 40 flags: FLAGS_NONE enum: 
    // m_endOffset m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 44 flags: FLAGS_NONE enum: 
    internal partial class hkPackfileSectionHeader : IHavokObject, IEquatable<hkPackfileSectionHeader?>
    {
        [field: HavokValueMember]
        public string? m_sectionTag { set; get; } = "";
        [field: HavokValueMember]
        public string? m_nullByte { set; get; } = "";
        [field: HavokValueMember]
        public int m_absoluteDataStart { set; get; }
        [field: HavokValueMember]
        public int m_localFixupsOffset { set; get; }
        [field: HavokValueMember]
        public int m_globalFixupsOffset { set; get; }
        [field: HavokValueMember]
        public int m_virtualFixupsOffset { set; get; }
        [field: HavokValueMember]
        public int m_exportsOffset { set; get; }
        [field: HavokValueMember]
        public int m_importsOffset { set; get; }
        [field: HavokValueMember]
        public int m_endOffset { set; get; }

        public virtual uint Signature { get; internal set; } = 0xf2a92154;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_sectionTag = br.ReadASCII(19).TrimEnd('\0');
            byte nullByte = br.ReadByte();
            m_nullByte = nullByte == 0 ? string.Empty : ((char)nullByte).ToString();
            m_absoluteDataStart = br.ReadInt32();
            m_localFixupsOffset = br.ReadInt32();
            m_globalFixupsOffset = br.ReadInt32();
            m_virtualFixupsOffset = br.ReadInt32();
            m_exportsOffset = br.ReadInt32();
            m_importsOffset = br.ReadInt32();
            m_endOffset = br.ReadInt32();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            if (m_nullByte is { Length: > 0 } && (m_nullByte.Length != 1 || m_nullByte[0] > byte.MaxValue))
                throw new ArgumentException("Section terminator must fit in one byte.", nameof(m_nullByte));

            bw.WriteFixedASCII(m_sectionTag, 19);
            bw.WriteByte(string.IsNullOrEmpty(m_nullByte) ? (byte)0 : (byte)m_nullByte[0]);
            bw.WriteInt32(m_absoluteDataStart);
            bw.WriteInt32(m_localFixupsOffset);
            bw.WriteInt32(m_globalFixupsOffset);
            bw.WriteInt32(m_virtualFixupsOffset);
            bw.WriteInt32(m_exportsOffset);
            bw.WriteInt32(m_importsOffset);
            bw.WriteInt32(m_endOffset);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_sectionTag = xd.ReadString(xe, nameof(m_sectionTag));
            m_nullByte = xd.ReadString(xe, nameof(m_nullByte));
            m_absoluteDataStart = xd.ReadInt32(xe, nameof(m_absoluteDataStart));
            m_localFixupsOffset = xd.ReadInt32(xe, nameof(m_localFixupsOffset));
            m_globalFixupsOffset = xd.ReadInt32(xe, nameof(m_globalFixupsOffset));
            m_virtualFixupsOffset = xd.ReadInt32(xe, nameof(m_virtualFixupsOffset));
            m_exportsOffset = xd.ReadInt32(xe, nameof(m_exportsOffset));
            m_importsOffset = xd.ReadInt32(xe, nameof(m_importsOffset));
            m_endOffset = xd.ReadInt32(xe, nameof(m_endOffset));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteString(xe, nameof(m_sectionTag), m_sectionTag);
            xs.WriteString(xe, nameof(m_nullByte), m_nullByte);
            xs.WriteNumber(xe, nameof(m_absoluteDataStart), m_absoluteDataStart);
            xs.WriteNumber(xe, nameof(m_localFixupsOffset), m_localFixupsOffset);
            xs.WriteNumber(xe, nameof(m_globalFixupsOffset), m_globalFixupsOffset);
            xs.WriteNumber(xe, nameof(m_virtualFixupsOffset), m_virtualFixupsOffset);
            xs.WriteNumber(xe, nameof(m_exportsOffset), m_exportsOffset);
            xs.WriteNumber(xe, nameof(m_importsOffset), m_importsOffset);
            xs.WriteNumber(xe, nameof(m_endOffset), m_endOffset);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkPackfileSectionHeader);
        }

        public bool Equals(hkPackfileSectionHeader? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

