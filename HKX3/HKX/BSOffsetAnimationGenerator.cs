using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace HKX3
{
    // BSOffsetAnimationGenerator Signature: 0xb8571122 size: 176 flags: FLAGS_NONE

    // m_pDefaultGenerator m_class: hkbGenerator Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 80 flags: ALIGN_16|FLAGS_NONE enum: 
    // m_pOffsetClipGenerator m_class: hkbGenerator Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 96 flags: ALIGN_16|FLAGS_NONE enum: 
    // m_fOffsetVariable m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 104 flags: FLAGS_NONE enum: 
    // m_fOffsetRangeStart m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 108 flags: FLAGS_NONE enum: 
    // m_fOffsetRangeEnd m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 112 flags: FLAGS_NONE enum: 
    // m_BoneOffsetA m_class:  Type.TYPE_ARRAY Type.TYPE_VOID arrSize: 0 offset: 120 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_BoneIndexA m_class:  Type.TYPE_ARRAY Type.TYPE_VOID arrSize: 0 offset: 136 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_fCurrentPercentage m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 152 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_iCurrentFrame m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 156 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_bZeroOffset m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 160 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_bOffsetValid m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 161 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    internal partial class BSOffsetAnimationGenerator : hkbGenerator, IEquatable<BSOffsetAnimationGenerator?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbGenerator? m_pDefaultGenerator { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbGenerator? m_pOffsetClipGenerator { set; get; }
        [field: HavokValueMember]
        public float m_fOffsetVariable { set; get; }
        [field: HavokValueMember]
        public float m_fOffsetRangeStart { set; get; }
        [field: HavokValueMember]
        public float m_fOffsetRangeEnd { set; get; }
        private IList<object> m_BoneOffsetA { set; get; } = Array.Empty<object>();
        private IList<object> m_BoneIndexA { set; get; } = Array.Empty<object>();
        [field: HavokValueMember]
        private float m_fCurrentPercentage { set; get; }
        [field: HavokValueMember]
        private uint m_iCurrentFrame { set; get; }
        [field: HavokValueMember]
        private bool m_bZeroOffset { set; get; }
        [field: HavokValueMember]
        private bool m_bOffsetValid { set; get; }

        /// \brief Names the ignored array slots starting at m_BoneOffsetA in serialization order.
        private static readonly string[] s_ignoredBoneArrays =
        [
            nameof(m_BoneOffsetA),
            nameof(m_BoneIndexA),
        ];

        public override uint Signature { get; internal set; } = 0xb8571122;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            br.Position += 8;
            m_pDefaultGenerator = des.ReadClassPointer<hkbGenerator>(br);
            br.Position += 8;
            m_pOffsetClipGenerator = des.ReadClassPointer<hkbGenerator>(br);
            m_fOffsetVariable = br.ReadSingle();
            m_fOffsetRangeStart = br.ReadSingle();
            m_fOffsetRangeEnd = br.ReadSingle();
            br.Position += 4;
            foreach (var _ in s_ignoredBoneArrays)
                des.ReadEmptyArray(br);
            m_fCurrentPercentage = br.ReadSingle();
            m_iCurrentFrame = br.ReadUInt32();
            m_bZeroOffset = br.ReadBoolean();
            m_bOffsetValid = br.ReadBoolean();
            br.Position += 14;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.Position += 8;
            s.WriteClassPointer(bw, m_pDefaultGenerator);
            bw.Position += 8;
            s.WriteClassPointer(bw, m_pOffsetClipGenerator);
            bw.WriteSingle(m_fOffsetVariable);
            bw.WriteSingle(m_fOffsetRangeStart);
            bw.WriteSingle(m_fOffsetRangeEnd);
            bw.Position += 4;
            foreach (var _ in s_ignoredBoneArrays)
                s.WriteVoidArray(bw);
            bw.WriteSingle(m_fCurrentPercentage);
            bw.WriteUInt32(m_iCurrentFrame);
            bw.WriteBoolean(m_bZeroOffset);
            bw.WriteBoolean(m_bOffsetValid);
            bw.Position += 14;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_pDefaultGenerator = xd.ReadClassPointer<hkbGenerator>(xe, nameof(m_pDefaultGenerator));
            m_pOffsetClipGenerator = xd.ReadClassPointer<hkbGenerator>(xe, nameof(m_pOffsetClipGenerator));
            m_fOffsetVariable = xd.ReadSingle(xe, nameof(m_fOffsetVariable));
            m_fOffsetRangeStart = xd.ReadSingle(xe, nameof(m_fOffsetRangeStart));
            m_fOffsetRangeEnd = xd.ReadSingle(xe, nameof(m_fOffsetRangeEnd));
            foreach (var name in s_ignoredBoneArrays)
                xd.ReadEmptyArray(xe, name);
            m_fCurrentPercentage = xd.ReadSingle(xe, nameof(m_fCurrentPercentage));
            m_iCurrentFrame = xd.ReadUInt32(xe, nameof(m_iCurrentFrame));
            m_bZeroOffset = xd.ReadBoolean(xe, nameof(m_bZeroOffset));
            m_bOffsetValid = xd.ReadBoolean(xe, nameof(m_bOffsetValid));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_pDefaultGenerator), m_pDefaultGenerator);
            xs.WriteClassPointer(xe, nameof(m_pOffsetClipGenerator), m_pOffsetClipGenerator);
            xs.WriteFloat(xe, nameof(m_fOffsetVariable), m_fOffsetVariable);
            xs.WriteFloat(xe, nameof(m_fOffsetRangeStart), m_fOffsetRangeStart);
            xs.WriteFloat(xe, nameof(m_fOffsetRangeEnd), m_fOffsetRangeEnd);
            foreach (var name in s_ignoredBoneArrays)
                xs.WriteEmptyArray(xe, name);
            xs.WriteFloat(xe, nameof(m_fCurrentPercentage), m_fCurrentPercentage);
            xs.WriteNumber(xe, nameof(m_iCurrentFrame), m_iCurrentFrame);
            xs.WriteBoolean(xe, nameof(m_bZeroOffset), m_bZeroOffset);
            xs.WriteBoolean(xe, nameof(m_bOffsetValid), m_bOffsetValid);
        }

        public bool Equals(BSOffsetAnimationGenerator? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

