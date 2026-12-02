using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbBehaviorReferenceGenerator Signature: 0xfcb5423 size: 88 flags: FLAGS_NONE

    // m_behaviorName m_class:  Type.TYPE_STRINGPTR Type.TYPE_VOID arrSize: 0 offset: 72 flags: FLAGS_NONE enum: 
    // m_behavior m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 80 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkbBehaviorReferenceGenerator : hkbGenerator, IEquatable<hkbBehaviorReferenceGenerator?>
    {
        [field: HavokValueMember]
        public string? m_behaviorName { set; get; } = "";
        private object? m_behavior { set; get; }

        public override uint Signature { get; internal set; } = 0xfcb5423;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_behaviorName = des.ReadStringPointer(br);
            des.ReadEmptyPointer(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteStringPointer(bw, m_behaviorName);
            s.WriteVoidPointer(bw);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_behaviorName = xd.ReadString(xe, nameof(m_behaviorName));
            xd.ReadEmptyPointer(xe, nameof(m_behavior));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteString(xe, nameof(m_behaviorName), m_behaviorName);
            xs.WriteEmptyPointer(xe, nameof(m_behavior));
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbBehaviorReferenceGenerator);
        }

        public bool Equals(hkbBehaviorReferenceGenerator? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

