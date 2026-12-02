using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkxVertexIntDataChannel Signature: 0x5a50e673 size: 32 flags: FLAGS_NONE

    // m_perVertexInts m_class:  Type.TYPE_ARRAY Type.TYPE_INT32 arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkxVertexIntDataChannel : hkReferencedObject, IEquatable<hkxVertexIntDataChannel?>
    {
        [field: HavokValueMember]
        public IList<int> m_perVertexInts { set; get; } = Array.Empty<int>();

        public override uint Signature { get; internal set; } = 0x5a50e673;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_perVertexInts = des.ReadInt32Array(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteInt32Array(bw, m_perVertexInts);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_perVertexInts = xd.ReadInt32Array(xe, nameof(m_perVertexInts));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumberArray(xe, nameof(m_perVertexInts), m_perVertexInts);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkxVertexIntDataChannel);
        }

        public bool Equals(hkxVertexIntDataChannel? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

