using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkxTriangleSelectionChannel Signature: 0xa02cfca9 size: 32 flags: FLAGS_NONE

    // m_selectedTriangles m_class:  Type.TYPE_ARRAY Type.TYPE_INT32 arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkxTriangleSelectionChannel : hkReferencedObject, IEquatable<hkxTriangleSelectionChannel?>
    {
        [field: HavokValueMember]
        public IList<int> m_selectedTriangles { set; get; } = Array.Empty<int>();

        public override uint Signature { get; internal set; } = 0xa02cfca9;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_selectedTriangles = des.ReadInt32Array(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteInt32Array(bw, m_selectedTriangles);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_selectedTriangles = xd.ReadInt32Array(xe, nameof(m_selectedTriangles));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumberArray(xe, nameof(m_selectedTriangles), m_selectedTriangles);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkxTriangleSelectionChannel);
        }

        public bool Equals(hkxTriangleSelectionChannel? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

