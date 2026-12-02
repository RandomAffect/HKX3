using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkxEnvironment Signature: 0x41e1aa5 size: 32 flags: FLAGS_NONE

    // m_variables m_class: hkxEnvironmentVariable Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkxEnvironment : hkReferencedObject, IEquatable<hkxEnvironment?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkxEnvironmentVariable> m_variables { set; get; } = Array.Empty<hkxEnvironmentVariable>();

        public override uint Signature { get; internal set; } = 0x41e1aa5;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_variables = des.ReadClassArray<hkxEnvironmentVariable>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassArray(bw, m_variables, nameof(m_variables));
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_variables = xd.ReadClassArray<hkxEnvironmentVariable>(xe, nameof(m_variables));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassArray(xe, nameof(m_variables), m_variables);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkxEnvironment);
        }

        public bool Equals(hkxEnvironment? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

