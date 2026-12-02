using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpArrayAction Signature: 0x674bcd2d size: 64 flags: FLAGS_NONE

    // m_entities m_class: hkpEntity Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    public partial class hkpArrayAction : hkpAction, IEquatable<hkpArrayAction?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkpEntity?> m_entities { set; get; } = Array.Empty<hkpEntity?>();

        public override uint Signature { get; internal set; } = 0x674bcd2d;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_entities = des.ReadClassPointerArray<hkpEntity>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointerArray(bw, m_entities);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_entities = xd.ReadClassPointerArray<hkpEntity>(xe, nameof(m_entities));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointerArray(xe, nameof(m_entities), m_entities);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpArrayAction);
        }

        public bool Equals(hkpArrayAction? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

