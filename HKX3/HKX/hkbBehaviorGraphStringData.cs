using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkbBehaviorGraphStringData Signature: 0xc713064e size: 80 flags: FLAGS_NONE

    // m_eventNames m_class:  Type.TYPE_ARRAY Type.TYPE_STRINGPTR arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_attributeNames m_class:  Type.TYPE_ARRAY Type.TYPE_STRINGPTR arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_variableNames m_class:  Type.TYPE_ARRAY Type.TYPE_STRINGPTR arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    // m_characterPropertyNames m_class:  Type.TYPE_ARRAY Type.TYPE_STRINGPTR arrSize: 0 offset: 64 flags: FLAGS_NONE enum: 
    public partial class hkbBehaviorGraphStringData : hkReferencedObject, IEquatable<hkbBehaviorGraphStringData?>
    {
        [field: HavokValueMember]
        public IList<string?> m_eventNames { set; get; } = Array.Empty<string?>();
        [field: HavokValueMember]
        public IList<string?> m_attributeNames { set; get; } = Array.Empty<string?>();
        [field: HavokValueMember]
        public IList<string?> m_variableNames { set; get; } = Array.Empty<string?>();
        [field: HavokValueMember]
        public IList<string?> m_characterPropertyNames { set; get; } = Array.Empty<string?>();

        public override uint Signature { get; internal set; } = 0xc713064e;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_eventNames = des.ReadStringPointerArray(br);
            m_attributeNames = des.ReadStringPointerArray(br);
            m_variableNames = des.ReadStringPointerArray(br);
            m_characterPropertyNames = des.ReadStringPointerArray(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteStringPointerArray(bw, m_eventNames);
            s.WriteStringPointerArray(bw, m_attributeNames);
            s.WriteStringPointerArray(bw, m_variableNames);
            s.WriteStringPointerArray(bw, m_characterPropertyNames);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_eventNames = xd.ReadStringArray(xe, nameof(m_eventNames));
            m_attributeNames = xd.ReadStringArray(xe, nameof(m_attributeNames));
            m_variableNames = xd.ReadStringArray(xe, nameof(m_variableNames));
            m_characterPropertyNames = xd.ReadStringArray(xe, nameof(m_characterPropertyNames));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteStringArray(xe, nameof(m_eventNames), m_eventNames);
            xs.WriteStringArray(xe, nameof(m_attributeNames), m_attributeNames);
            xs.WriteStringArray(xe, nameof(m_variableNames), m_variableNames);
            xs.WriteStringArray(xe, nameof(m_characterPropertyNames), m_characterPropertyNames);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbBehaviorGraphStringData);
        }

        public bool Equals(hkbBehaviorGraphStringData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

