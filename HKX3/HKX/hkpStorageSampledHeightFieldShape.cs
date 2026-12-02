using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpStorageSampledHeightFieldShape Signature: 0x15ff414b size: 144 flags: FLAGS_NONE

    // m_storage m_class:  Type.TYPE_ARRAY Type.TYPE_REAL arrSize: 0 offset: 112 flags: FLAGS_NONE enum: 
    // m_triangleFlip m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 128 flags: FLAGS_NONE enum: 
    public partial class hkpStorageSampledHeightFieldShape : hkpSampledHeightFieldShape, IEquatable<hkpStorageSampledHeightFieldShape?>
    {
        [field: HavokValueMember]
        public IList<float> m_storage { set; get; } = Array.Empty<float>();
        [field: HavokValueMember]
        public bool m_triangleFlip { set; get; }

        public override uint Signature { get; internal set; } = 0x15ff414b;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_storage = des.ReadSingleArray(br);
            m_triangleFlip = br.ReadBoolean();
            br.Position += 15;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteSingleArray(bw, m_storage);
            bw.WriteBoolean(m_triangleFlip);
            bw.Position += 15;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_storage = xd.ReadSingleArray(xe, nameof(m_storage));
            m_triangleFlip = xd.ReadBoolean(xe, nameof(m_triangleFlip));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteFloatArray(xe, nameof(m_storage), m_storage);
            xs.WriteBoolean(xe, nameof(m_triangleFlip), m_triangleFlip);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpStorageSampledHeightFieldShape);
        }

        public bool Equals(hkpStorageSampledHeightFieldShape? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

