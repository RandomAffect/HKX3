using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkaFootstepAnalysisInfoContainer Signature: 0x1d81207c size: 32 flags: FLAGS_NONE

    // m_previewInfo m_class: hkaFootstepAnalysisInfo Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    internal partial class hkaFootstepAnalysisInfoContainer : hkReferencedObject, IEquatable<hkaFootstepAnalysisInfoContainer?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkaFootstepAnalysisInfo?> m_previewInfo { set; get; } = Array.Empty<hkaFootstepAnalysisInfo?>();

        public override uint Signature { get; internal set; } = 0x1d81207c;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_previewInfo = des.ReadClassPointerArray<hkaFootstepAnalysisInfo>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointerArray(bw, m_previewInfo);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_previewInfo = xd.ReadClassPointerArray<hkaFootstepAnalysisInfo>(xe, nameof(m_previewInfo));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointerArray(xe, nameof(m_previewInfo), m_previewInfo);
        }

        public bool Equals(hkaFootstepAnalysisInfoContainer? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

