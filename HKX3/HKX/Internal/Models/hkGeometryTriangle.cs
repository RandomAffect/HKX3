using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkGeometryTriangle Signature: 0x9687513b size: 16 flags: FLAGS_NONE

    // m_a m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_b m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    // m_c m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_material m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 12 flags: FLAGS_NONE enum: 
    internal partial class hkGeometryTriangle : IHavokObject, IEquatable<hkGeometryTriangle?>
    {
        [field: HavokValueMember]
        public int m_a { set; get; }
        [field: HavokValueMember]
        public int m_b { set; get; }
        [field: HavokValueMember]
        public int m_c { set; get; }
        [field: HavokValueMember]
        public int m_material { set; get; }

        public virtual uint Signature { get; internal set; } = 0x9687513b;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_a = br.ReadInt32();
            m_b = br.ReadInt32();
            m_c = br.ReadInt32();
            m_material = br.ReadInt32();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteInt32(m_a);
            bw.WriteInt32(m_b);
            bw.WriteInt32(m_c);
            bw.WriteInt32(m_material);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_a = xd.ReadInt32(xe, nameof(m_a));
            m_b = xd.ReadInt32(xe, nameof(m_b));
            m_c = xd.ReadInt32(xe, nameof(m_c));
            m_material = xd.ReadInt32(xe, nameof(m_material));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_a), m_a);
            xs.WriteNumber(xe, nameof(m_b), m_b);
            xs.WriteNumber(xe, nameof(m_c), m_c);
            xs.WriteNumber(xe, nameof(m_material), m_material);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkGeometryTriangle);
        }

        public bool Equals(hkGeometryTriangle? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

