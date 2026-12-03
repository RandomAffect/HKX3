using System;
using System.Collections.Immutable;
using System.Xml.Linq;

namespace HKX3
{
    // hkaSplineCompressedAnimation Signature: 0x792ee0bb size: 176 flags: FLAGS_NONE

    // m_numFrames m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 56 flags: FLAGS_NONE enum: 
    // m_numBlocks m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 60 flags: FLAGS_NONE enum: 
    // m_maxFramesPerBlock m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 64 flags: FLAGS_NONE enum: 
    // m_maskAndQuantizationSize m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 68 flags: FLAGS_NONE enum: 
    // m_blockDuration m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 72 flags: FLAGS_NONE enum: 
    // m_blockInverseDuration m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 76 flags: FLAGS_NONE enum: 
    // m_frameDuration m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_blockOffsets m_class:  Type.TYPE_ARRAY Type.TYPE_UINT32 arrSize: 0 offset: 88 flags: FLAGS_NONE enum: 
    // m_floatBlockOffsets m_class:  Type.TYPE_ARRAY Type.TYPE_UINT32 arrSize: 0 offset: 104 flags: FLAGS_NONE enum: 
    // m_transformOffsets m_class:  Type.TYPE_ARRAY Type.TYPE_UINT32 arrSize: 0 offset: 120 flags: FLAGS_NONE enum: 
    // m_floatOffsets m_class:  Type.TYPE_ARRAY Type.TYPE_UINT32 arrSize: 0 offset: 136 flags: FLAGS_NONE enum: 
    // m_data m_class:  Type.TYPE_ARRAY Type.TYPE_UINT8 arrSize: 0 offset: 152 flags: FLAGS_NONE enum: 
    // m_endian m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 168 flags: FLAGS_NONE enum: 
    /// \brief Stores the serialized spline clip shared by binary HKX and HKX3 XML.
    /// \details The readers retain the stored payload and layout fields. The spline decoder reads them into a separate \ref SampledTransformClip. The encoder must stage the replacement payload and matching metadata before applying them together to this instance, which preserves existing binding references.
    public partial class hkaSplineCompressedAnimation : hkaAnimation, IEquatable<hkaSplineCompressedAnimation?>
    {
        /// \brief Stores the number of distinct sampled frames per transform track, counting shared block boundaries once.
        [field: HavokValueMember]
        public int m_numFrames { get; private set; }

        /// \brief Stores the number of encoded block windows addressed by \ref m_blockOffsets.
        [field: HavokValueMember]
        public int m_numBlocks { get; private set; }

        /// \brief Stores the compression block capacity in frames, including the shared boundary frame.
        /// \details This layout setting determines how sampled frames are split into blocks. A transform edit preserving float data must keep the existing block windows.
        [field: HavokValueMember]
        public int m_maxFramesPerBlock { get; private set; }

        /// \brief Stores the byte count from a block start to its transform payload.
        /// \details The prefix includes four mask bytes per transform track, one per float track, and padding to a four-byte boundary in the Skyrim SE layout.
        [field: HavokValueMember]
        public int m_maskAndQuantizationSize { get; private set; }

        /// \brief Stores the full block span in seconds, including for a clip whose last block is shorter.
        /// \details Adjacent blocks share one frame. The transform encoder preserves the stored timing bits.
        [field: HavokValueMember]
        public float m_blockDuration { get; private set; }

        /// \brief Stores the reciprocal of a positive \ref m_blockDuration, in inverse seconds.
        [field: HavokValueMember]
        public float m_blockInverseDuration { get; private set; }

        /// \brief Stores the uniform interval between frames in seconds, shared by all tracks.
        [field: HavokValueMember]
        public float m_frameDuration { get; private set; }

        /// \brief Stores the start of each block as a byte offset from the start of \ref m_data.
        [field: HavokValueMember]
        public ImmutableArray<uint> m_blockOffsets { get; private set; } = ImmutableArray<uint>.Empty;

        /// \brief Stores the float payload start as a byte offset from its own block start.
        /// \details Add the entry to the corresponding \ref m_blockOffsets entry to index \ref m_data. This offset can be present in clips with zero float tracks.
        [field: HavokValueMember]
        public ImmutableArray<uint> m_floatBlockOffsets { get; private set; } = ImmutableArray<uint>.Empty;

        /// \brief Stores the auxiliary transform offset table as serialized.
        /// \details Exact replay preserves its entries. Edited repacks verify the original block-relative track starts before rebuilding it.
        [field: HavokValueMember]
        public ImmutableArray<uint> m_transformOffsets { get; private set; } = ImmutableArray<uint>.Empty;

        /// \brief Stores the auxiliary float offset table as serialized.
        /// \details Exact replay preserves its entries. Edited repacks verify the original block-relative track starts before rebuilding it.
        [field: HavokValueMember]
        public ImmutableArray<uint> m_floatOffsets { get; private set; } = ImmutableArray<uint>.Empty;

        /// \brief Stores the compressed blocks, including masks, transform data, float data, and padding.
        /// \details The transform encoder must preserve the float masks and payload on the existing frame grid. Block offsets and alignment are recalculated when the transform payload changes.
        [field: HavokValueMember]
        public ImmutableArray<byte> m_data { get; private set; } = ImmutableArray<byte>.Empty;

        /// \brief Stores the compressed payload's endian marker. Skyrim SE uses zero for the little-endian payload.
        /// \details The packfile header carries its own endian flag.
        [field: HavokValueMember]
        public int m_endian { get; private set; }

        public override uint Signature { get; internal set; } = 0x792ee0bb;

        private WeakReference<PackFile>? _sourcePack;

        /// \brief Associates this animation with the source layout without extending the packfile's lifetime.
        internal void SetSourcePack(PackFile pack) => _sourcePack = new WeakReference<PackFile>(pack);

        /// \brief Checks the physical packfile layout with the replacement bytes before publishing a repack.
        internal void ValidateRepackLayout(ImmutableArray<byte> payload)
        {
            if (_sourcePack?.TryGetTarget(out var pack) == true)
                PackFileSerializer.ValidateSplineRepack(pack, this, payload);
        }

        /// \brief Publishes validated storage after all parsing, packing, and layout checks have succeeded.
        internal void ApplySplinePayload(SplineRecordLayout layout, byte[] payload) =>
            ApplySplinePayload(layout, ImmutableArray.CreateRange(payload));

        internal void ApplySplinePayload(SplineRecordLayout layout, ImmutableArray<byte> payload)
        {
            m_type = (int)layout.Format;
            m_duration = BitConverter.UInt32BitsToSingle(layout.DurationBits);
            m_numberOfTransformTracks = layout.TransformTrackCount;
            m_numberOfFloatTracks = layout.FloatTrackCount;
            m_numFrames = layout.FrameCount;
            m_numBlocks = layout.BlockCount;
            m_maxFramesPerBlock = layout.MaxFramesPerBlock;
            m_maskAndQuantizationSize = layout.MaskAndQuantizationSize;
            m_blockDuration = BitConverter.UInt32BitsToSingle(layout.BlockDurationBits);
            m_blockInverseDuration = BitConverter.UInt32BitsToSingle(layout.BlockInverseDurationBits);
            m_frameDuration = BitConverter.UInt32BitsToSingle(layout.FrameDurationBits);
            m_blockOffsets = layout.BlockOffsets;
            m_floatBlockOffsets = layout.FloatBlockOffsets;
            m_transformOffsets = layout.TransformOffsets;
            m_floatOffsets = layout.FloatOffsets;
            m_endian = layout.Endian;
            m_data = payload;
        }

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_numFrames = br.ReadInt32();
            m_numBlocks = br.ReadInt32();
            m_maxFramesPerBlock = br.ReadInt32();
            m_maskAndQuantizationSize = br.ReadInt32();
            m_blockDuration = br.ReadSingle();
            m_blockInverseDuration = br.ReadSingle();
            m_frameDuration = br.ReadSingle();
            br.Position += 4;
            m_blockOffsets = des.ReadUInt32Array(br).ToImmutableArray();
            m_floatBlockOffsets = des.ReadUInt32Array(br).ToImmutableArray();
            m_transformOffsets = des.ReadUInt32Array(br).ToImmutableArray();
            m_floatOffsets = des.ReadUInt32Array(br).ToImmutableArray();
            m_data = des.ReadByteArray(br).ToImmutableArray();
            m_endian = br.ReadInt32();
            br.Position += 4;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteInt32(m_numFrames);
            bw.WriteInt32(m_numBlocks);
            bw.WriteInt32(m_maxFramesPerBlock);
            bw.WriteInt32(m_maskAndQuantizationSize);
            bw.WriteSingle(m_blockDuration);
            bw.WriteSingle(m_blockInverseDuration);
            bw.WriteSingle(m_frameDuration);
            bw.Position += 4;
            s.WriteUInt32Array(bw, m_blockOffsets);
            s.WriteUInt32Array(bw, m_floatBlockOffsets);
            s.WriteUInt32Array(bw, m_transformOffsets);
            s.WriteUInt32Array(bw, m_floatOffsets);
            s.WriteByteArray(bw, s.GetSplineData(this));
            bw.WriteInt32(m_endian);
            bw.Position += 4;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            var layout = new SplineRecordLayout((AnimationType)m_type, xd.ReadInt32(xe, nameof(m_endian)),
                m_numberOfTransformTracks, m_numberOfFloatTracks,
                xd.ReadInt32(xe, nameof(m_numFrames)), xd.ReadInt32(xe, nameof(m_numBlocks)),
                xd.ReadInt32(xe, nameof(m_maxFramesPerBlock)), BitConverter.SingleToUInt32Bits(m_duration),
                BitConverter.SingleToUInt32Bits(xd.ReadSingle(xe, nameof(m_frameDuration))),
                BitConverter.SingleToUInt32Bits(xd.ReadSingle(xe, nameof(m_blockDuration))),
                BitConverter.SingleToUInt32Bits(xd.ReadSingle(xe, nameof(m_blockInverseDuration))),
                xd.ReadInt32(xe, nameof(m_maskAndQuantizationSize)), 0,
                xd.ReadUInt32Array(xe, nameof(m_blockOffsets)).ToImmutableArray(),
                xd.ReadUInt32Array(xe, nameof(m_floatBlockOffsets)).ToImmutableArray(),
                xd.ReadUInt32Array(xe, nameof(m_transformOffsets)).ToImmutableArray(),
                xd.ReadUInt32Array(xe, nameof(m_floatOffsets)).ToImmutableArray());
            var payload = xd.ReadSplineData(xe, nameof(m_data), layout);
            ApplySplinePayload(layout with { ByteCount = payload.Length }, payload);
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_numFrames), m_numFrames);
            xs.WriteNumber(xe, nameof(m_numBlocks), m_numBlocks);
            xs.WriteNumber(xe, nameof(m_maxFramesPerBlock), m_maxFramesPerBlock);
            xs.WriteNumber(xe, nameof(m_maskAndQuantizationSize), m_maskAndQuantizationSize);
            xs.WriteFloat(xe, nameof(m_blockDuration), m_blockDuration);
            xs.WriteFloat(xe, nameof(m_blockInverseDuration), m_blockInverseDuration);
            xs.WriteFloat(xe, nameof(m_frameDuration), m_frameDuration);
            xs.WriteNumberArray(xe, nameof(m_blockOffsets), m_blockOffsets);
            xs.WriteNumberArray(xe, nameof(m_floatBlockOffsets), m_floatBlockOffsets);
            xs.WriteNumberArray(xe, nameof(m_transformOffsets), m_transformOffsets);
            xs.WriteNumberArray(xe, nameof(m_floatOffsets), m_floatOffsets);
            xs.WriteSplineData(xe, nameof(m_data), this);
            xs.WriteNumber(xe, nameof(m_endian), m_endian);
        }

        public bool Equals(hkaSplineCompressedAnimation? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

