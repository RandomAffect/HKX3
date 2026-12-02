using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkbSequenceStringData Signature: 0x6a5094e3 size: 48 flags: FLAGS_NONE

    // m_eventNames m_class:  Type.TYPE_ARRAY Type.TYPE_STRINGPTR arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_variableNames m_class:  Type.TYPE_ARRAY Type.TYPE_STRINGPTR arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    public partial class hkbSequenceStringData : hkReferencedObject, IEquatable<hkbSequenceStringData?>
    {
        [field: HavokValueMember]
        public IList<string?> m_eventNames { set; get; } = Array.Empty<string?>();
        [field: HavokValueMember]
        public IList<string?> m_variableNames { set; get; } = Array.Empty<string?>();

        public override uint Signature { get; internal set; } = 0x6a5094e3;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_eventNames = des.ReadStringPointerArray(br);
            m_variableNames = des.ReadStringPointerArray(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteStringPointerArray(bw, m_eventNames);
            s.WriteStringPointerArray(bw, m_variableNames);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_eventNames = xd.ReadStringArray(xe, nameof(m_eventNames));
            m_variableNames = xd.ReadStringArray(xe, nameof(m_variableNames));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteStringArray(xe, nameof(m_eventNames), m_eventNames);
            xs.WriteStringArray(xe, nameof(m_variableNames), m_variableNames);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbSequenceStringData);
        }

        public bool Equals(hkbSequenceStringData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

