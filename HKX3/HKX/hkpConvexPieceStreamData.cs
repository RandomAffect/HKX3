using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpConvexPieceStreamData Signature: 0xa5bd1d6e size: 64 flags: FLAGS_NONE

    // m_convexPieceStream m_class:  Type.TYPE_ARRAY Type.TYPE_UINT32 arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_convexPieceOffsets m_class:  Type.TYPE_ARRAY Type.TYPE_UINT32 arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_convexPieceSingleTriangles m_class:  Type.TYPE_ARRAY Type.TYPE_UINT32 arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    public partial class hkpConvexPieceStreamData : hkReferencedObject, IEquatable<hkpConvexPieceStreamData?>
    {
        [field: HavokValueMember]
        public IList<uint> m_convexPieceStream { set; get; } = Array.Empty<uint>();
        [field: HavokValueMember]
        public IList<uint> m_convexPieceOffsets { set; get; } = Array.Empty<uint>();
        [field: HavokValueMember]
        public IList<uint> m_convexPieceSingleTriangles { set; get; } = Array.Empty<uint>();

        public override uint Signature { get; internal set; } = 0xa5bd1d6e;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_convexPieceStream = des.ReadUInt32Array(br);
            m_convexPieceOffsets = des.ReadUInt32Array(br);
            m_convexPieceSingleTriangles = des.ReadUInt32Array(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteUInt32Array(bw, m_convexPieceStream);
            s.WriteUInt32Array(bw, m_convexPieceOffsets);
            s.WriteUInt32Array(bw, m_convexPieceSingleTriangles);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_convexPieceStream = xd.ReadUInt32Array(xe, nameof(m_convexPieceStream));
            m_convexPieceOffsets = xd.ReadUInt32Array(xe, nameof(m_convexPieceOffsets));
            m_convexPieceSingleTriangles = xd.ReadUInt32Array(xe, nameof(m_convexPieceSingleTriangles));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumberArray(xe, nameof(m_convexPieceStream), m_convexPieceStream);
            xs.WriteNumberArray(xe, nameof(m_convexPieceOffsets), m_convexPieceOffsets);
            xs.WriteNumberArray(xe, nameof(m_convexPieceSingleTriangles), m_convexPieceSingleTriangles);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpConvexPieceStreamData);
        }

        public bool Equals(hkpConvexPieceStreamData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

