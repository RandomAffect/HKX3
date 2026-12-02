using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkbEventPayloadList Signature: 0x3d2dbd34 size: 32 flags: FLAGS_NONE

    // m_payloads m_class: hkbEventPayload Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkbEventPayloadList : hkbEventPayload, IEquatable<hkbEventPayloadList?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkbEventPayload?> m_payloads { set; get; } = Array.Empty<hkbEventPayload?>();

        public override uint Signature { get; internal set; } = 0x3d2dbd34;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_payloads = des.ReadClassPointerArray<hkbEventPayload>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointerArray(bw, m_payloads);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_payloads = xd.ReadClassPointerArray<hkbEventPayload>(xe, nameof(m_payloads));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointerArray(xe, nameof(m_payloads), m_payloads);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbEventPayloadList);
        }

        public bool Equals(hkbEventPayloadList? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

