using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkMemoryResourceHandle Signature: 0xbffac086 size: 48 flags: FLAGS_NONE

    // m_variant m_class: hkReferencedObject Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_name m_class:  Type.TYPE_STRINGPTR Type.TYPE_VOID arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_references m_class: hkMemoryResourceHandleExternalLink Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    public partial class hkMemoryResourceHandle : hkResourceHandle, IEquatable<hkMemoryResourceHandle?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkReferencedObject? m_variant { set; get; }
        [field: HavokValueMember]
        public string? m_name { set; get; } = "";
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkMemoryResourceHandleExternalLink> m_references { set; get; } = Array.Empty<hkMemoryResourceHandleExternalLink>();

        public override uint Signature { get; internal set; } = 0xbffac086;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_variant = des.ReadClassPointer<hkReferencedObject>(br);
            m_name = des.ReadStringPointer(br);
            m_references = des.ReadClassArray<hkMemoryResourceHandleExternalLink>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointer(bw, m_variant);
            s.WriteStringPointer(bw, m_name);
            s.WriteClassArray(bw, m_references, nameof(m_references));
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_variant = xd.ReadClassPointer<hkReferencedObject>(xe, nameof(m_variant));
            m_name = xd.ReadString(xe, nameof(m_name));
            m_references = xd.ReadClassArray<hkMemoryResourceHandleExternalLink>(xe, nameof(m_references));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_variant), m_variant);
            xs.WriteString(xe, nameof(m_name), m_name);
            xs.WriteClassArray(xe, nameof(m_references), m_references);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkMemoryResourceHandle);
        }

        public bool Equals(hkMemoryResourceHandle? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

