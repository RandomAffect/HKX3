using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace HKX3
{
    // hkRootLevelContainer Signatire: 0x2772c11e size: 16 flags: FLAGS_NONE

    // m_namedVariants m_class: hkRootLevelContainerNamedVariant Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 

    public partial class hkRootLevelContainer : IHavokObject, IEquatable<hkRootLevelContainer?>
    {

        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkRootLevelContainerNamedVariant> m_namedVariants { get; set; } = Array.Empty<hkRootLevelContainerNamedVariant>();

        public uint Signature { set; get; } = 0x2772c11e;

        public void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_namedVariants = des.ReadClassArray<hkRootLevelContainerNamedVariant>(br);
        }

        public void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteClassArray(bw, m_namedVariants, nameof(m_namedVariants));
        }

        public void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_namedVariants = xd.ReadClassArray<hkRootLevelContainerNamedVariant>(xe, nameof(m_namedVariants));
        }

        public void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClassArray(xe, nameof(m_namedVariants), m_namedVariants);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkRootLevelContainer);
        }

        public bool Equals(hkRootLevelContainer? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

