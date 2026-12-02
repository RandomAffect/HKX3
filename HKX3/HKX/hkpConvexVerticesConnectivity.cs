using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpConvexVerticesConnectivity Signature: 0x63d38e9c size: 48 flags: FLAGS_NONE

    // m_vertexIndices m_class:  Type.TYPE_ARRAY Type.TYPE_UINT16 arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_numVerticesPerFace m_class:  Type.TYPE_ARRAY Type.TYPE_UINT8 arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    public partial class hkpConvexVerticesConnectivity : hkReferencedObject, IEquatable<hkpConvexVerticesConnectivity?>
    {
        [field: HavokValueMember]
        public IList<ushort> m_vertexIndices { set; get; } = Array.Empty<ushort>();
        [field: HavokValueMember]
        public IList<byte> m_numVerticesPerFace { set; get; } = Array.Empty<byte>();

        public override uint Signature { get; internal set; } = 0x63d38e9c;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_vertexIndices = des.ReadUInt16Array(br);
            m_numVerticesPerFace = des.ReadByteArray(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteUInt16Array(bw, m_vertexIndices);
            s.WriteByteArray(bw, m_numVerticesPerFace);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_vertexIndices = xd.ReadUInt16Array(xe, nameof(m_vertexIndices));
            m_numVerticesPerFace = xd.ReadByteArray(xe, nameof(m_numVerticesPerFace));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumberArray(xe, nameof(m_vertexIndices), m_vertexIndices);
            xs.WriteNumberArray(xe, nameof(m_numVerticesPerFace), m_numVerticesPerFace);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpConvexVerticesConnectivity);
        }

        public bool Equals(hkpConvexVerticesConnectivity? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

