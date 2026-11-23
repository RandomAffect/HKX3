using System;
using System.Xml.Linq;

namespace HKX2
{
    // hkbFootIkControlData Signatire: 0xa111b704 size: 48 flags: FLAGS_NONE

    // m_gains m_class: hkbFootIkGains Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 0 flags: ALIGN_16|FLAGS_NONE enum: 
    public partial class hkbFootIkControlData : IHavokObject, IEquatable<hkbFootIkControlData?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbFootIkGains m_gains { set; get; } = new();

        public virtual uint Signature { set; get; } = 0xa111b704;

        public virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_gains.Read(des, br);
        }

        public virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            m_gains.Write(s, bw);
        }

        public virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_gains = xd.ReadClass<hkbFootIkGains>(xe, nameof(m_gains));
        }

        public virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClass<hkbFootIkGains>(xe, nameof(m_gains), m_gains);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbFootIkControlData);
        }

        public bool Equals(hkbFootIkControlData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

