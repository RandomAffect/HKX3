using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpStorageMeshShape Signature: 0xbefd8b39 size: 144 flags: FLAGS_NONE

    // m_storage m_class: hkpStorageMeshShapeSubpartStorage Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 128 flags: FLAGS_NONE enum: 
    public partial class hkpStorageMeshShape : hkpMeshShape, IEquatable<hkpStorageMeshShape?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkpStorageMeshShapeSubpartStorage?> m_storage { set; get; } = Array.Empty<hkpStorageMeshShapeSubpartStorage?>();

        public override uint Signature { get; internal set; } = 0xbefd8b39;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_storage = des.ReadClassPointerArray<hkpStorageMeshShapeSubpartStorage>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointerArray(bw, m_storage);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_storage = xd.ReadClassPointerArray<hkpStorageMeshShapeSubpartStorage>(xe, nameof(m_storage));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointerArray(xe, nameof(m_storage), m_storage);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpStorageMeshShape);
        }

        public bool Equals(hkpStorageMeshShape? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

