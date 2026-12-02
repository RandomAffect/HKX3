using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkxAttributeHolder Signature: 0x7468cc44 size: 32 flags: FLAGS_NONE

    // m_attributeGroups m_class: hkxAttributeGroup Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkxAttributeHolder : hkReferencedObject, IEquatable<hkxAttributeHolder?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkxAttributeGroup> m_attributeGroups { set; get; } = Array.Empty<hkxAttributeGroup>();

        public override uint Signature { get; internal set; } = 0x7468cc44;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_attributeGroups = des.ReadClassArray<hkxAttributeGroup>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassArray(bw, m_attributeGroups, nameof(m_attributeGroups));
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_attributeGroups = xd.ReadClassArray<hkxAttributeGroup>(xe, nameof(m_attributeGroups));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassArray(xe, nameof(m_attributeGroups), m_attributeGroups);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkxAttributeHolder);
        }

        public bool Equals(hkxAttributeHolder? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

