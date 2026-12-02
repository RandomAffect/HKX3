using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpPhysicsSystemWithContacts Signature: 0xd0fd4bbe size: 120 flags: FLAGS_NONE

    // m_contacts m_class: hkpSerializedAgentNnEntry Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 104 flags: FLAGS_NONE enum: 
    public partial class hkpPhysicsSystemWithContacts : hkpPhysicsSystem, IEquatable<hkpPhysicsSystemWithContacts?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkpSerializedAgentNnEntry?> m_contacts { set; get; } = Array.Empty<hkpSerializedAgentNnEntry?>();

        public override uint Signature { get; internal set; } = 0xd0fd4bbe;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_contacts = des.ReadClassPointerArray<hkpSerializedAgentNnEntry>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointerArray(bw, m_contacts);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_contacts = xd.ReadClassPointerArray<hkpSerializedAgentNnEntry>(xe, nameof(m_contacts));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointerArray(xe, nameof(m_contacts), m_contacts);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpPhysicsSystemWithContacts);
        }

        public bool Equals(hkpPhysicsSystemWithContacts? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

