using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkGizmoAttribute Signature: 0x23aadfb6 size: 24 flags: FLAGS_NONE

    // m_visible m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_label m_class:  Type.TYPE_CSTRING Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_type m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 16 flags: FLAGS_NONE enum: GizmoType
    internal partial class hkGizmoAttribute : IHavokObject, IEquatable<hkGizmoAttribute?>
    {
        [field: HavokValueMember]
        public bool m_visible { set; get; }
        [field: HavokValueMember]
        public string? m_label { set; get; } = "";
        [field: HavokValueMember]
        public sbyte m_type { set; get; }

        public virtual uint Signature { get; internal set; } = 0x23aadfb6;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_visible = br.ReadBoolean();
            br.Position += 7;
            m_label = des.ReadCString(br);
            m_type = br.ReadSByte();
            br.Position += 7;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteBoolean(m_visible);
            bw.Position += 7;
            s.WriteCString(bw, m_label);
            bw.WriteSByte(m_type);
            bw.Position += 7;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_visible = xd.ReadBoolean(xe, nameof(m_visible));
            m_label = xd.ReadString(xe, nameof(m_label));
            m_type = xd.ReadFlag<GizmoType, sbyte>(xe, nameof(m_type));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteBoolean(xe, nameof(m_visible), m_visible);
            xs.WriteString(xe, nameof(m_label), m_label);
            xs.WriteEnum<GizmoType, sbyte>(xe, nameof(m_type), m_type);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkGizmoAttribute);
        }

        public bool Equals(hkGizmoAttribute? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

