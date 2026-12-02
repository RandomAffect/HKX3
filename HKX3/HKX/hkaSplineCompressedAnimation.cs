using System;
using System.Collections.Generic;
using System.Linq;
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
    public partial class hkaSplineCompressedAnimation : hkaAnimation, IEquatable<hkaSplineCompressedAnimation?>
    {
        [field: HavokValueMember]
        public int m_numFrames { set; get; }
        [field: HavokValueMember]
        public int m_numBlocks { set; get; }
        [field: HavokValueMember]
        public int m_maxFramesPerBlock { set; get; }
        [field: HavokValueMember]
        public int m_maskAndQuantizationSize { set; get; }
        [field: HavokValueMember]
        public float m_blockDuration { set; get; }
        [field: HavokValueMember]
        public float m_blockInverseDuration { set; get; }
        [field: HavokValueMember]
        public float m_frameDuration { set; get; }
        [field: HavokValueMember]
        public IList<uint> m_blockOffsets { set; get; } = Array.Empty<uint>();
        [field: HavokValueMember]
        public IList<uint> m_floatBlockOffsets { set; get; } = Array.Empty<uint>();
        [field: HavokValueMember]
        public IList<uint> m_transformOffsets { set; get; } = Array.Empty<uint>();
        [field: HavokValueMember]
        public IList<uint> m_floatOffsets { set; get; } = Array.Empty<uint>();
        [field: HavokValueMember]
        public IList<byte> m_data { set; get; } = Array.Empty<byte>();
        [field: HavokValueMember]
        public int m_endian { set; get; }

        public override uint Signature { get; internal set; } = 0x792ee0bb;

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
            m_blockOffsets = des.ReadUInt32Array(br);
            m_floatBlockOffsets = des.ReadUInt32Array(br);
            m_transformOffsets = des.ReadUInt32Array(br);
            m_floatOffsets = des.ReadUInt32Array(br);
            m_data = des.ReadByteArray(br);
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
            s.WriteByteArray(bw, m_data);
            bw.WriteInt32(m_endian);
            bw.Position += 4;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_numFrames = xd.ReadInt32(xe, nameof(m_numFrames));
            m_numBlocks = xd.ReadInt32(xe, nameof(m_numBlocks));
            m_maxFramesPerBlock = xd.ReadInt32(xe, nameof(m_maxFramesPerBlock));
            m_maskAndQuantizationSize = xd.ReadInt32(xe, nameof(m_maskAndQuantizationSize));
            m_blockDuration = xd.ReadSingle(xe, nameof(m_blockDuration));
            m_blockInverseDuration = xd.ReadSingle(xe, nameof(m_blockInverseDuration));
            m_frameDuration = xd.ReadSingle(xe, nameof(m_frameDuration));
            m_blockOffsets = xd.ReadUInt32Array(xe, nameof(m_blockOffsets));
            m_floatBlockOffsets = xd.ReadUInt32Array(xe, nameof(m_floatBlockOffsets));
            m_transformOffsets = xd.ReadUInt32Array(xe, nameof(m_transformOffsets));
            m_floatOffsets = xd.ReadUInt32Array(xe, nameof(m_floatOffsets));
            m_data = xd.ReadByteArray(xe, nameof(m_data));
            m_endian = xd.ReadInt32(xe, nameof(m_endian));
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
            xs.WriteNumberArray(xe, nameof(m_data), m_data);
            xs.WriteNumber(xe, nameof(m_endian), m_endian);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkaSplineCompressedAnimation);
        }

        public bool Equals(hkaSplineCompressedAnimation? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

