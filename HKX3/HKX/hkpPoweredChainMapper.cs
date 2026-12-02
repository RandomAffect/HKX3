using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpPoweredChainMapper Signature: 0x7a77ef5 size: 64 flags: FLAGS_NONE

    // m_links m_class: hkpPoweredChainMapperLinkInfo Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_targets m_class: hkpPoweredChainMapperTarget Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_chains m_class: hkpConstraintChainInstance Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    public partial class hkpPoweredChainMapper : hkReferencedObject, IEquatable<hkpPoweredChainMapper?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkpPoweredChainMapperLinkInfo> m_links { set; get; } = Array.Empty<hkpPoweredChainMapperLinkInfo>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkpPoweredChainMapperTarget> m_targets { set; get; } = Array.Empty<hkpPoweredChainMapperTarget>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkpConstraintChainInstance?> m_chains { set; get; } = Array.Empty<hkpConstraintChainInstance?>();

        public override uint Signature { get; internal set; } = 0x7a77ef5;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_links = des.ReadClassArray<hkpPoweredChainMapperLinkInfo>(br);
            m_targets = des.ReadClassArray<hkpPoweredChainMapperTarget>(br);
            m_chains = des.ReadClassPointerArray<hkpConstraintChainInstance>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassArray(bw, m_links, nameof(m_links));
            s.WriteClassArray(bw, m_targets, nameof(m_targets));
            s.WriteClassPointerArray(bw, m_chains);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_links = xd.ReadClassArray<hkpPoweredChainMapperLinkInfo>(xe, nameof(m_links));
            m_targets = xd.ReadClassArray<hkpPoweredChainMapperTarget>(xe, nameof(m_targets));
            m_chains = xd.ReadClassPointerArray<hkpConstraintChainInstance>(xe, nameof(m_chains));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassArray(xe, nameof(m_links), m_links);
            xs.WriteClassArray(xe, nameof(m_targets), m_targets);
            xs.WriteClassPointerArray(xe, nameof(m_chains), m_chains);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpPoweredChainMapper);
        }

        public bool Equals(hkpPoweredChainMapper? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

