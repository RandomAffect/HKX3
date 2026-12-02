using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkbBoneIndexArray Signature: 0xaa8619 size: 64 flags: FLAGS_NONE

    // m_boneIndices m_class:  Type.TYPE_ARRAY Type.TYPE_INT16 arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    public partial class hkbBoneIndexArray : hkbBindable, IEquatable<hkbBoneIndexArray?>
    {
        [field: HavokValueMember]
        public IList<short> m_boneIndices { set; get; } = Array.Empty<short>();

        public override uint Signature { get; internal set; } = 0xaa8619;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_boneIndices = des.ReadInt16Array(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteInt16Array(bw, m_boneIndices);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_boneIndices = xd.ReadInt16Array(xe, nameof(m_boneIndices));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumberArray(xe, nameof(m_boneIndices), m_boneIndices);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbBoneIndexArray);
        }

        public bool Equals(hkbBoneIndexArray? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

