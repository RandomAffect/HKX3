using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkaAnimationPreviewColorContainer Signature: 0x4bc4c3e0 size: 32 flags: FLAGS_NONE

    // m_previewColor m_class:  Type.TYPE_ARRAY Type.TYPE_UINT32 arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkaAnimationPreviewColorContainer : hkReferencedObject, IEquatable<hkaAnimationPreviewColorContainer?>
    {
        [field: HavokValueMember]
        public IList<uint> m_previewColor { set; get; } = Array.Empty<uint>();

        public override uint Signature { get; internal set; } = 0x4bc4c3e0;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_previewColor = des.ReadUInt32Array(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteUInt32Array(bw, m_previewColor);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_previewColor = xd.ReadUInt32Array(xe, nameof(m_previewColor));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumberArray(xe, nameof(m_previewColor), m_previewColor);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkaAnimationPreviewColorContainer);
        }

        public bool Equals(hkaAnimationPreviewColorContainer? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

