using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbClipGeneratorEcho Signature: 0x750edf40 size: 16 flags: FLAGS_NONE

    // m_offsetLocalTime m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 0 flags: ALIGN_16|FLAGS_NONE enum: 
    // m_weight m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    // m_dwdt m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    internal partial class hkbClipGeneratorEcho : IHavokObject, IEquatable<hkbClipGeneratorEcho?>
    {
        [field: HavokValueMember]
        public float m_offsetLocalTime { set; get; }
        [field: HavokValueMember]
        public float m_weight { set; get; }
        [field: HavokValueMember]
        public float m_dwdt { set; get; }

        public virtual uint Signature { get; internal set; } = 0x750edf40;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_offsetLocalTime = br.ReadSingle();
            m_weight = br.ReadSingle();
            m_dwdt = br.ReadSingle();
            br.Position += 4;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteSingle(m_offsetLocalTime);
            bw.WriteSingle(m_weight);
            bw.WriteSingle(m_dwdt);
            bw.Position += 4;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_offsetLocalTime = xd.ReadSingle(xe, nameof(m_offsetLocalTime));
            m_weight = xd.ReadSingle(xe, nameof(m_weight));
            m_dwdt = xd.ReadSingle(xe, nameof(m_dwdt));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteFloat(xe, nameof(m_offsetLocalTime), m_offsetLocalTime);
            xs.WriteFloat(xe, nameof(m_weight), m_weight);
            xs.WriteFloat(xe, nameof(m_dwdt), m_dwdt);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbClipGeneratorEcho);
        }

        public bool Equals(hkbClipGeneratorEcho? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

