using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpCompressedMeshShapeBigTriangle Signature: 0xcbfc95a4 size: 16 flags: FLAGS_NONE

    // m_a m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_b m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 2 flags: FLAGS_NONE enum: 
    // m_c m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    // m_material m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_weldingInfo m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 12 flags: FLAGS_NONE enum: 
    // m_transformIndex m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 14 flags: FLAGS_NONE enum: 
    internal partial class hkpCompressedMeshShapeBigTriangle : IHavokObject, IEquatable<hkpCompressedMeshShapeBigTriangle?>
    {
        [field: HavokValueMember]
        public ushort m_a { set; get; }
        [field: HavokValueMember]
        public ushort m_b { set; get; }
        [field: HavokValueMember]
        public ushort m_c { set; get; }
        [field: HavokValueMember]
        public uint m_material { set; get; }
        [field: HavokValueMember]
        public ushort m_weldingInfo { set; get; }
        [field: HavokValueMember]
        public ushort m_transformIndex { set; get; }

        public virtual uint Signature { get; internal set; } = 0xcbfc95a4;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_a = br.ReadUInt16();
            m_b = br.ReadUInt16();
            m_c = br.ReadUInt16();
            br.Position += 2;
            m_material = br.ReadUInt32();
            m_weldingInfo = br.ReadUInt16();
            m_transformIndex = br.ReadUInt16();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteUInt16(m_a);
            bw.WriteUInt16(m_b);
            bw.WriteUInt16(m_c);
            bw.Position += 2;
            bw.WriteUInt32(m_material);
            bw.WriteUInt16(m_weldingInfo);
            bw.WriteUInt16(m_transformIndex);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_a = xd.ReadUInt16(xe, nameof(m_a));
            m_b = xd.ReadUInt16(xe, nameof(m_b));
            m_c = xd.ReadUInt16(xe, nameof(m_c));
            m_material = xd.ReadUInt32(xe, nameof(m_material));
            m_weldingInfo = xd.ReadUInt16(xe, nameof(m_weldingInfo));
            m_transformIndex = xd.ReadUInt16(xe, nameof(m_transformIndex));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_a), m_a);
            xs.WriteNumber(xe, nameof(m_b), m_b);
            xs.WriteNumber(xe, nameof(m_c), m_c);
            xs.WriteNumber(xe, nameof(m_material), m_material);
            xs.WriteNumber(xe, nameof(m_weldingInfo), m_weldingInfo);
            xs.WriteNumber(xe, nameof(m_transformIndex), m_transformIndex);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpCompressedMeshShapeBigTriangle);
        }

        public bool Equals(hkpCompressedMeshShapeBigTriangle? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

