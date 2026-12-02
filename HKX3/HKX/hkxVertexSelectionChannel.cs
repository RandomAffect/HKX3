using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkxVertexSelectionChannel Signature: 0x866ec6d0 size: 32 flags: FLAGS_NONE

    // m_selectedVertices m_class:  Type.TYPE_ARRAY Type.TYPE_INT32 arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkxVertexSelectionChannel : hkReferencedObject, IEquatable<hkxVertexSelectionChannel?>
    {
        [field: HavokValueMember]
        public IList<int> m_selectedVertices { set; get; } = Array.Empty<int>();

        public override uint Signature { get; internal set; } = 0x866ec6d0;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_selectedVertices = des.ReadInt32Array(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteInt32Array(bw, m_selectedVertices);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_selectedVertices = xd.ReadInt32Array(xe, nameof(m_selectedVertices));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumberArray(xe, nameof(m_selectedVertices), m_selectedVertices);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkxVertexSelectionChannel);
        }

        public bool Equals(hkxVertexSelectionChannel? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

