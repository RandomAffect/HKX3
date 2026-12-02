using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkxSparselyAnimatedString Signature: 0x185da6fd size: 48 flags: FLAGS_NONE

    // m_strings m_class:  Type.TYPE_ARRAY Type.TYPE_STRINGPTR arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_times m_class:  Type.TYPE_ARRAY Type.TYPE_REAL arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    public partial class hkxSparselyAnimatedString : hkReferencedObject, IEquatable<hkxSparselyAnimatedString?>
    {
        [field: HavokValueMember]
        public IList<string?> m_strings { set; get; } = Array.Empty<string?>();
        [field: HavokValueMember]
        public IList<float> m_times { set; get; } = Array.Empty<float>();

        public override uint Signature { get; internal set; } = 0x185da6fd;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_strings = des.ReadStringPointerArray(br);
            m_times = des.ReadSingleArray(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteStringPointerArray(bw, m_strings);
            s.WriteSingleArray(bw, m_times);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_strings = xd.ReadStringArray(xe, nameof(m_strings));
            m_times = xd.ReadSingleArray(xe, nameof(m_times));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteStringArray(xe, nameof(m_strings), m_strings);
            xs.WriteFloatArray(xe, nameof(m_times), m_times);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkxSparselyAnimatedString);
        }

        public bool Equals(hkxSparselyAnimatedString? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

