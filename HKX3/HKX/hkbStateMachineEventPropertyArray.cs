using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkbStateMachineEventPropertyArray Signature: 0xb07b4388 size: 32 flags: FLAGS_NONE

    // m_events m_class: hkbEventProperty Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkbStateMachineEventPropertyArray : hkReferencedObject, IEquatable<hkbStateMachineEventPropertyArray?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkbEventProperty> m_events { set; get; } = Array.Empty<hkbEventProperty>();

        public override uint Signature { get; internal set; } = 0xb07b4388;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_events = des.ReadClassArray<hkbEventProperty>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassArray(bw, m_events, nameof(m_events));
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_events = xd.ReadClassArray<hkbEventProperty>(xe, nameof(m_events));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassArray(xe, nameof(m_events), m_events);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbStateMachineEventPropertyArray);
        }

        public bool Equals(hkbStateMachineEventPropertyArray? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

