using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkbEventRangeDataArray Signature: 0x330a56ee size: 32 flags: FLAGS_NONE

    // m_eventData m_class: hkbEventRangeData Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkbEventRangeDataArray : hkReferencedObject, IEquatable<hkbEventRangeDataArray?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkbEventRangeData> m_eventData { set; get; } = Array.Empty<hkbEventRangeData>();

        public override uint Signature { get; internal set; } = 0x330a56ee;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_eventData = des.ReadClassArray<hkbEventRangeData>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassArray(bw, m_eventData, nameof(m_eventData));
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_eventData = xd.ReadClassArray<hkbEventRangeData>(xe, nameof(m_eventData));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassArray(xe, nameof(m_eventData), m_eventData);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbEventRangeDataArray);
        }

        public bool Equals(hkbEventRangeDataArray? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

