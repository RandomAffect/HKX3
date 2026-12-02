using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkaAnimationBinding Signature: 0x66eac971 size: 72 flags: FLAGS_NONE

    // m_originalSkeletonName m_class:  Type.TYPE_STRINGPTR Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_animation m_class: hkaAnimation Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_transformTrackToBoneIndices m_class:  Type.TYPE_ARRAY Type.TYPE_INT16 arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_floatTrackToFloatSlotIndices m_class:  Type.TYPE_ARRAY Type.TYPE_INT16 arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    // m_blendHint m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 64 flags: FLAGS_NONE enum: BlendHint
    public partial class hkaAnimationBinding : hkReferencedObject, IEquatable<hkaAnimationBinding?>
    {
        [field: HavokValueMember]
        public string? m_originalSkeletonName { set; get; } = "";
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkaAnimation? m_animation { set; get; }
        [field: HavokValueMember]
        public IList<short> m_transformTrackToBoneIndices { set; get; } = Array.Empty<short>();
        [field: HavokValueMember]
        public IList<short> m_floatTrackToFloatSlotIndices { set; get; } = Array.Empty<short>();
        [field: HavokValueMember]
        public sbyte m_blendHint { set; get; }

        public override uint Signature { get; internal set; } = 0x66eac971;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_originalSkeletonName = des.ReadStringPointer(br);
            m_animation = des.ReadClassPointer<hkaAnimation>(br);
            m_transformTrackToBoneIndices = des.ReadInt16Array(br);
            m_floatTrackToFloatSlotIndices = des.ReadInt16Array(br);
            m_blendHint = br.ReadSByte();
            br.Position += 7;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteStringPointer(bw, m_originalSkeletonName);
            s.WriteClassPointer(bw, m_animation);
            s.WriteInt16Array(bw, m_transformTrackToBoneIndices);
            s.WriteInt16Array(bw, m_floatTrackToFloatSlotIndices);
            bw.WriteSByte(m_blendHint);
            bw.Position += 7;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_originalSkeletonName = xd.ReadString(xe, nameof(m_originalSkeletonName));
            m_animation = xd.ReadClassPointer<hkaAnimation>(xe, nameof(m_animation));
            m_transformTrackToBoneIndices = xd.ReadInt16Array(xe, nameof(m_transformTrackToBoneIndices));
            m_floatTrackToFloatSlotIndices = xd.ReadInt16Array(xe, nameof(m_floatTrackToFloatSlotIndices));
            m_blendHint = xd.ReadFlag<BlendHint, sbyte>(xe, nameof(m_blendHint));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteString(xe, nameof(m_originalSkeletonName), m_originalSkeletonName);
            xs.WriteClassPointer(xe, nameof(m_animation), m_animation);
            xs.WriteNumberArray(xe, nameof(m_transformTrackToBoneIndices), m_transformTrackToBoneIndices);
            xs.WriteNumberArray(xe, nameof(m_floatTrackToFloatSlotIndices), m_floatTrackToFloatSlotIndices);
            xs.WriteEnum<BlendHint, sbyte>(xe, nameof(m_blendHint), m_blendHint);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkaAnimationBinding);
        }

        public bool Equals(hkaAnimationBinding? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

