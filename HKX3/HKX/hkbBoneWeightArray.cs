using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkbBoneWeightArray Signature: 0xcd902b77 size: 64 flags: FLAGS_NONE

    // m_boneWeights m_class:  Type.TYPE_ARRAY Type.TYPE_REAL arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    public partial class hkbBoneWeightArray : hkbBindable, IEquatable<hkbBoneWeightArray?>
    {
        [field: HavokValueMember]
        public IList<float> m_boneWeights { set; get; } = Array.Empty<float>();

        public override uint Signature { get; internal set; } = 0xcd902b77;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_boneWeights = des.ReadSingleArray(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteSingleArray(bw, m_boneWeights);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_boneWeights = xd.ReadSingleArray(xe, nameof(m_boneWeights));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteFloatArray(xe, nameof(m_boneWeights), m_boneWeights);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbBoneWeightArray);
        }

        public bool Equals(hkbBoneWeightArray? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

