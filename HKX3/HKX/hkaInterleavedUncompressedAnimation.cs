using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkaInterleavedUncompressedAnimation Signature: 0x930af031 size: 88 flags: FLAGS_NONE

    // m_transforms m_class:  Type.TYPE_ARRAY Type.TYPE_QSTRANSFORM arrSize: 0 offset: 56 flags: FLAGS_NONE enum: 
    // m_floats m_class:  Type.TYPE_ARRAY Type.TYPE_REAL arrSize: 0 offset: 72 flags: FLAGS_NONE enum: 
    public partial class hkaInterleavedUncompressedAnimation : hkaAnimation, IEquatable<hkaInterleavedUncompressedAnimation?>
    {
        [field: HavokValueMember(HavokValueProjection.Matrix3)]
        public IList<Matrix4x4> m_transforms { set; get; } = Array.Empty<Matrix4x4>();
        [field: HavokValueMember]
        public IList<float> m_floats { set; get; } = Array.Empty<float>();

        public override uint Signature { get; internal set; } = 0x930af031;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_transforms = des.ReadQSTransformArray(br);
            m_floats = des.ReadSingleArray(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteQSTransformArray(bw, m_transforms);
            s.WriteSingleArray(bw, m_floats);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_transforms = xd.ReadQSTransformArray(xe, nameof(m_transforms));
            m_floats = xd.ReadSingleArray(xe, nameof(m_floats));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteQSTransformArray(xe, nameof(m_transforms), m_transforms);
            xs.WriteFloatArray(xe, nameof(m_floats), m_floats);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkaInterleavedUncompressedAnimation);
        }

        public bool Equals(hkaInterleavedUncompressedAnimation? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

