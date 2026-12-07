using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // BSSynchronizedClipGenerator Signature: 0xd83bea64 size: 304 flags: FLAGS_NONE

    // m_pClipGenerator m_class: hkbGenerator Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 80 flags: ALIGN_16|FLAGS_NONE enum: 
    // m_SyncAnimPrefix m_class:  Type.TYPE_CSTRING Type.TYPE_VOID arrSize: 0 offset: 88 flags: FLAGS_NONE enum: 
    // m_bSyncClipIgnoreMarkPlacement m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 96 flags: FLAGS_NONE enum: 
    // m_fGetToMarkTime m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 100 flags: FLAGS_NONE enum: 
    // m_fMarkErrorThreshold m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 104 flags: FLAGS_NONE enum: 
    // m_bLeadCharacter m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 108 flags: FLAGS_NONE enum: 
    // m_bReorientSupportChar m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 109 flags: FLAGS_NONE enum: 
    // m_bApplyMotionFromRoot m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 110 flags: FLAGS_NONE enum: 
    // m_pSyncScene m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 112 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_StartMarkWS m_class:  Type.TYPE_QSTRANSFORM Type.TYPE_VOID arrSize: 0 offset: 128 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_EndMarkWS m_class:  Type.TYPE_QSTRANSFORM Type.TYPE_VOID arrSize: 0 offset: 176 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_StartMarkMS m_class:  Type.TYPE_QSTRANSFORM Type.TYPE_VOID arrSize: 0 offset: 224 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_fCurrentLerp m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 272 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_pLocalSyncBinding m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 280 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_pEventMap m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 288 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_sAnimationBindingIndex m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 296 flags: FLAGS_NONE enum: 
    // m_bAtMark m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 298 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_bAllCharactersInScene m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 299 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_bAllCharactersAtMarks m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 300 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    internal partial class BSSynchronizedClipGenerator : hkbGenerator, IEquatable<BSSynchronizedClipGenerator?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbGenerator? m_pClipGenerator { set; get; }
        [field: HavokValueMember]
        public string? m_SyncAnimPrefix { set; get; } = "";
        [field: HavokValueMember]
        public bool m_bSyncClipIgnoreMarkPlacement { set; get; }
        [field: HavokValueMember]
        public float m_fGetToMarkTime { set; get; }
        [field: HavokValueMember]
        public float m_fMarkErrorThreshold { set; get; }
        [field: HavokValueMember]
        public bool m_bLeadCharacter { set; get; }
        [field: HavokValueMember]
        public bool m_bReorientSupportChar { set; get; }
        [field: HavokValueMember]
        public bool m_bApplyMotionFromRoot { set; get; }
        private object? m_pSyncScene { set; get; }
        [field: HavokValueMember(HavokValueProjection.Matrix3)]
        private Matrix4x4 m_StartMarkWS { set; get; }
        [field: HavokValueMember(HavokValueProjection.Matrix3)]
        private Matrix4x4 m_EndMarkWS { set; get; }
        [field: HavokValueMember(HavokValueProjection.Matrix3)]
        private Matrix4x4 m_StartMarkMS { set; get; }
        [field: HavokValueMember]
        private float m_fCurrentLerp { set; get; }
        private object? m_pLocalSyncBinding { set; get; }
        private object? m_pEventMap { set; get; }
        [field: HavokValueMember]
        public short m_sAnimationBindingIndex { set; get; }
        [field: HavokValueMember]
        private bool m_bAtMark { set; get; }
        [field: HavokValueMember]
        private bool m_bAllCharactersInScene { set; get; }
        [field: HavokValueMember]
        private bool m_bAllCharactersAtMarks { set; get; }

        /// \brief Names the ignored pointer slots starting at m_pLocalSyncBinding in serialization order.
        private static readonly string[] s_ignoredPointersBeforeAnimationBindingIndex =
        [
            nameof(m_pLocalSyncBinding),
            nameof(m_pEventMap),
        ];

        public override uint Signature { get; internal set; } = 0xd83bea64;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            br.Position += 8;
            m_pClipGenerator = des.ReadClassPointer<hkbGenerator>(br);
            m_SyncAnimPrefix = des.ReadCString(br);
            m_bSyncClipIgnoreMarkPlacement = br.ReadBoolean();
            br.Position += 3;
            m_fGetToMarkTime = br.ReadSingle();
            m_fMarkErrorThreshold = br.ReadSingle();
            m_bLeadCharacter = br.ReadBoolean();
            m_bReorientSupportChar = br.ReadBoolean();
            m_bApplyMotionFromRoot = br.ReadBoolean();
            br.Position += 1;
            des.ReadEmptyPointer(br);
            br.Position += 8;
            m_StartMarkWS = des.ReadQSTransform(br);
            m_EndMarkWS = des.ReadQSTransform(br);
            m_StartMarkMS = des.ReadQSTransform(br);
            m_fCurrentLerp = br.ReadSingle();
            br.Position += 4;
            foreach (var _ in s_ignoredPointersBeforeAnimationBindingIndex)
                des.ReadEmptyPointer(br);
            m_sAnimationBindingIndex = br.ReadInt16();
            m_bAtMark = br.ReadBoolean();
            m_bAllCharactersInScene = br.ReadBoolean();
            m_bAllCharactersAtMarks = br.ReadBoolean();
            br.Position += 3;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.Position += 8;
            s.WriteClassPointer(bw, m_pClipGenerator);
            s.WriteCString(bw, m_SyncAnimPrefix);
            bw.WriteBoolean(m_bSyncClipIgnoreMarkPlacement);
            bw.Position += 3;
            bw.WriteSingle(m_fGetToMarkTime);
            bw.WriteSingle(m_fMarkErrorThreshold);
            bw.WriteBoolean(m_bLeadCharacter);
            bw.WriteBoolean(m_bReorientSupportChar);
            bw.WriteBoolean(m_bApplyMotionFromRoot);
            bw.Position += 1;
            s.WriteVoidPointer(bw);
            bw.Position += 8;
            s.WriteQSTransform(bw, m_StartMarkWS);
            s.WriteQSTransform(bw, m_EndMarkWS);
            s.WriteQSTransform(bw, m_StartMarkMS);
            bw.WriteSingle(m_fCurrentLerp);
            bw.Position += 4;
            foreach (var _ in s_ignoredPointersBeforeAnimationBindingIndex)
                s.WriteVoidPointer(bw);
            bw.WriteInt16(m_sAnimationBindingIndex);
            bw.WriteBoolean(m_bAtMark);
            bw.WriteBoolean(m_bAllCharactersInScene);
            bw.WriteBoolean(m_bAllCharactersAtMarks);
            bw.Position += 3;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_pClipGenerator = xd.ReadClassPointer<hkbGenerator>(xe, nameof(m_pClipGenerator));
            m_SyncAnimPrefix = xd.ReadString(xe, nameof(m_SyncAnimPrefix));
            m_bSyncClipIgnoreMarkPlacement = xd.ReadBoolean(xe, nameof(m_bSyncClipIgnoreMarkPlacement));
            m_fGetToMarkTime = xd.ReadSingle(xe, nameof(m_fGetToMarkTime));
            m_fMarkErrorThreshold = xd.ReadSingle(xe, nameof(m_fMarkErrorThreshold));
            m_bLeadCharacter = xd.ReadBoolean(xe, nameof(m_bLeadCharacter));
            m_bReorientSupportChar = xd.ReadBoolean(xe, nameof(m_bReorientSupportChar));
            m_bApplyMotionFromRoot = xd.ReadBoolean(xe, nameof(m_bApplyMotionFromRoot));
            xd.ReadEmptyPointer(xe, nameof(m_pSyncScene));
            m_StartMarkWS = xd.ReadQSTransform(xe, nameof(m_StartMarkWS));
            m_EndMarkWS = xd.ReadQSTransform(xe, nameof(m_EndMarkWS));
            m_StartMarkMS = xd.ReadQSTransform(xe, nameof(m_StartMarkMS));
            m_fCurrentLerp = xd.ReadSingle(xe, nameof(m_fCurrentLerp));
            foreach (var name in s_ignoredPointersBeforeAnimationBindingIndex)
                xd.ReadEmptyPointer(xe, name);
            m_sAnimationBindingIndex = xd.ReadInt16(xe, nameof(m_sAnimationBindingIndex));
            m_bAtMark = xd.ReadBoolean(xe, nameof(m_bAtMark));
            m_bAllCharactersInScene = xd.ReadBoolean(xe, nameof(m_bAllCharactersInScene));
            m_bAllCharactersAtMarks = xd.ReadBoolean(xe, nameof(m_bAllCharactersAtMarks));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_pClipGenerator), m_pClipGenerator);
            xs.WriteString(xe, nameof(m_SyncAnimPrefix), m_SyncAnimPrefix);
            xs.WriteBoolean(xe, nameof(m_bSyncClipIgnoreMarkPlacement), m_bSyncClipIgnoreMarkPlacement);
            xs.WriteFloat(xe, nameof(m_fGetToMarkTime), m_fGetToMarkTime);
            xs.WriteFloat(xe, nameof(m_fMarkErrorThreshold), m_fMarkErrorThreshold);
            xs.WriteBoolean(xe, nameof(m_bLeadCharacter), m_bLeadCharacter);
            xs.WriteBoolean(xe, nameof(m_bReorientSupportChar), m_bReorientSupportChar);
            xs.WriteBoolean(xe, nameof(m_bApplyMotionFromRoot), m_bApplyMotionFromRoot);
            xs.WriteEmptyPointer(xe, nameof(m_pSyncScene));
            xs.WriteQSTransform(xe, nameof(m_StartMarkWS), m_StartMarkWS);
            xs.WriteQSTransform(xe, nameof(m_EndMarkWS), m_EndMarkWS);
            xs.WriteQSTransform(xe, nameof(m_StartMarkMS), m_StartMarkMS);
            xs.WriteFloat(xe, nameof(m_fCurrentLerp), m_fCurrentLerp);
            foreach (var name in s_ignoredPointersBeforeAnimationBindingIndex)
                xs.WriteEmptyPointer(xe, name);
            xs.WriteNumber(xe, nameof(m_sAnimationBindingIndex), m_sAnimationBindingIndex);
            xs.WriteBoolean(xe, nameof(m_bAtMark), m_bAtMark);
            xs.WriteBoolean(xe, nameof(m_bAllCharactersInScene), m_bAllCharactersInScene);
            xs.WriteBoolean(xe, nameof(m_bAllCharactersAtMarks), m_bAllCharactersAtMarks);
        }

        public bool Equals(BSSynchronizedClipGenerator? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

