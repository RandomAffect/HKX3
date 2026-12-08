using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpConvexVerticesShape Signature: 0x28726ad8 size: 144 flags: FLAGS_NONE

    // m_aabbHalfExtents m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    // m_aabbCenter m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 64 flags: FLAGS_NONE enum: 
    // m_rotatedVertices m_class: hkpConvexVerticesShapeFourVectors Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_numVertices m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 96 flags: FLAGS_NONE enum: 
    // m_externalObject m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 104 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_getFaceNormals m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 112 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_planeEquations m_class:  Type.TYPE_ARRAY Type.TYPE_VECTOR4 arrSize: 0 offset: 120 flags: FLAGS_NONE enum: 
    // m_connectivity m_class: hkpConvexVerticesConnectivity Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 136 flags: FLAGS_NONE enum: 
    internal partial class hkpConvexVerticesShape : hkpConvexShape, IEquatable<hkpConvexVerticesShape?>
    {
        [field: HavokValueMember]
        public Vector4 m_aabbHalfExtents { set; get; }
        [field: HavokValueMember]
        public Vector4 m_aabbCenter { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkpConvexVerticesShapeFourVectors> m_rotatedVertices { set; get; } = Array.Empty<hkpConvexVerticesShapeFourVectors>();
        [field: HavokValueMember]
        public int m_numVertices { set; get; }
        private object? m_externalObject { set; get; }
        private object? m_getFaceNormals { set; get; }
        [field: HavokValueMember]
        public IList<Vector4> m_planeEquations { set; get; } = Array.Empty<Vector4>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpConvexVerticesConnectivity? m_connectivity { set; get; }

        /// \brief Names the ignored pointer slots starting at m_externalObject in serialization order.
        private static readonly string[] s_ignoredPointersAfterNumVertices =
        [
            nameof(m_externalObject),
            nameof(m_getFaceNormals),
        ];

        public override uint Signature { get; internal set; } = 0x28726ad8;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            br.Position += 8;
            m_aabbHalfExtents = br.ReadVector4();
            m_aabbCenter = br.ReadVector4();
            m_rotatedVertices = des.ReadClassArray<hkpConvexVerticesShapeFourVectors>(br, nameof(m_rotatedVertices));
            m_numVertices = br.ReadInt32();
            br.Position += 4;
            foreach (var _ in s_ignoredPointersAfterNumVertices)
                des.ReadEmptyPointer(br);
            m_planeEquations = des.ReadVector4Array(br);
            m_connectivity = des.ReadClassPointer<hkpConvexVerticesConnectivity>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.Position += 8;
            bw.WriteVector4(m_aabbHalfExtents);
            bw.WriteVector4(m_aabbCenter);
            s.WriteClassArray(bw, m_rotatedVertices, nameof(m_rotatedVertices));
            bw.WriteInt32(m_numVertices);
            bw.Position += 4;
            foreach (var _ in s_ignoredPointersAfterNumVertices)
                s.WriteVoidPointer(bw);
            s.WriteVector4Array(bw, m_planeEquations);
            s.WriteClassPointer(bw, m_connectivity);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_aabbHalfExtents = xd.ReadVector4(xe, nameof(m_aabbHalfExtents));
            m_aabbCenter = xd.ReadVector4(xe, nameof(m_aabbCenter));
            m_rotatedVertices = xd.ReadClassArray<hkpConvexVerticesShapeFourVectors>(xe, nameof(m_rotatedVertices));
            m_numVertices = xd.ReadInt32(xe, nameof(m_numVertices));
            foreach (var name in s_ignoredPointersAfterNumVertices)
                xd.ReadEmptyPointer(xe, name);
            m_planeEquations = xd.ReadVector4Array(xe, nameof(m_planeEquations));
            m_connectivity = xd.ReadClassPointer<hkpConvexVerticesConnectivity>(xe, nameof(m_connectivity));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteVector4(xe, nameof(m_aabbHalfExtents), m_aabbHalfExtents);
            xs.WriteVector4(xe, nameof(m_aabbCenter), m_aabbCenter);
            xs.WriteClassArray(xe, nameof(m_rotatedVertices), m_rotatedVertices);
            xs.WriteNumber(xe, nameof(m_numVertices), m_numVertices);
            foreach (var name in s_ignoredPointersAfterNumVertices)
                xs.WriteEmptyPointer(xe, name);
            xs.WriteVector4Array(xe, nameof(m_planeEquations), m_planeEquations);
            xs.WriteClassPointer(xe, nameof(m_connectivity), m_connectivity);
        }

        public bool Equals(hkpConvexVerticesShape? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

