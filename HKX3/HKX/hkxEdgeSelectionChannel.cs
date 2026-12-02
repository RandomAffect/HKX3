using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkxEdgeSelectionChannel Signature: 0x9ad32a5e size: 32 flags: FLAGS_NONE

    // m_selectedEdges m_class:  Type.TYPE_ARRAY Type.TYPE_INT32 arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkxEdgeSelectionChannel : hkReferencedObject, IEquatable<hkxEdgeSelectionChannel?>
    {
        [field: HavokValueMember]
        public IList<int> m_selectedEdges { set; get; } = Array.Empty<int>();

        public override uint Signature { get; internal set; } = 0x9ad32a5e;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_selectedEdges = des.ReadInt32Array(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteInt32Array(bw, m_selectedEdges);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_selectedEdges = xd.ReadInt32Array(xe, nameof(m_selectedEdges));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumberArray(xe, nameof(m_selectedEdges), m_selectedEdges);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkxEdgeSelectionChannel);
        }

        public bool Equals(hkxEdgeSelectionChannel? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

