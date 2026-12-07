using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbGeneratorSyncInfoSyncPoint Signature: 0xb597cf92 size: 8 flags: FLAGS_NONE

    // m_id m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_time m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    internal partial class hkbGeneratorSyncInfoSyncPoint : IHavokObject, IEquatable<hkbGeneratorSyncInfoSyncPoint?>
    {
        [field: HavokValueMember]
        public int m_id { set; get; }
        [field: HavokValueMember]
        public float m_time { set; get; }

        public virtual uint Signature { get; internal set; } = 0xb597cf92;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_id = br.ReadInt32();
            m_time = br.ReadSingle();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteInt32(m_id);
            bw.WriteSingle(m_time);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_id = xd.ReadInt32(xe, nameof(m_id));
            m_time = xd.ReadSingle(xe, nameof(m_time));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_id), m_id);
            xs.WriteFloat(xe, nameof(m_time), m_time);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbGeneratorSyncInfoSyncPoint);
        }

        public bool Equals(hkbGeneratorSyncInfoSyncPoint? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

