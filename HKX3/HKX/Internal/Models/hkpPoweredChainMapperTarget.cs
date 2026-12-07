using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpPoweredChainMapperTarget Signature: 0xf651c74d size: 16 flags: FLAGS_NONE

    // m_chain m_class: hkpPoweredChainData Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_infoIndex m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    internal partial class hkpPoweredChainMapperTarget : IHavokObject, IEquatable<hkpPoweredChainMapperTarget?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpPoweredChainData? m_chain { set; get; }
        [field: HavokValueMember]
        public int m_infoIndex { set; get; }

        public virtual uint Signature { get; internal set; } = 0xf651c74d;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_chain = des.ReadClassPointer<hkpPoweredChainData>(br);
            m_infoIndex = br.ReadInt32();
            br.Position += 4;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteClassPointer(bw, m_chain);
            bw.WriteInt32(m_infoIndex);
            bw.Position += 4;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_chain = xd.ReadClassPointer<hkpPoweredChainData>(xe, nameof(m_chain));
            m_infoIndex = xd.ReadInt32(xe, nameof(m_infoIndex));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClassPointer(xe, nameof(m_chain), m_chain);
            xs.WriteNumber(xe, nameof(m_infoIndex), m_infoIndex);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpPoweredChainMapperTarget);
        }

        public bool Equals(hkpPoweredChainMapperTarget? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

