using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkaAnimation Signature: 0xa6fa7e88 size: 56 flags: FLAGS_NONE

    // m_type m_class:  Type.TYPE_ENUM Type.TYPE_INT32 arrSize: 0 offset: 16 flags: FLAGS_NONE enum: AnimationType
    // m_duration m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 20 flags: FLAGS_NONE enum: 
    // m_numberOfTransformTracks m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_numberOfFloatTracks m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 28 flags: FLAGS_NONE enum: 
    // m_extractedMotion m_class: hkaAnimatedReferenceFrame Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_annotationTracks m_class: hkaAnnotationTrack Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 40 flags: FLAGS_NONE enum: 
    public partial class hkaAnimation : hkReferencedObject, IEquatable<hkaAnimation?>
    {
        [field: HavokValueMember]
        public int m_type { set; get; }
        [field: HavokValueMember]
        public float m_duration { set; get; }
        [field: HavokValueMember]
        public int m_numberOfTransformTracks { set; get; }
        [field: HavokValueMember]
        public int m_numberOfFloatTracks { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkaAnimatedReferenceFrame? m_extractedMotion { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkaAnnotationTrack> m_annotationTracks { set; get; } = Array.Empty<hkaAnnotationTrack>();

        public override uint Signature { get; internal set; } = 0xa6fa7e88;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_type = br.ReadInt32();
            m_duration = br.ReadSingle();
            m_numberOfTransformTracks = br.ReadInt32();
            m_numberOfFloatTracks = br.ReadInt32();
            m_extractedMotion = des.ReadClassPointer<hkaAnimatedReferenceFrame>(br);
            m_annotationTracks = des.ReadClassArray<hkaAnnotationTrack>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteInt32(m_type);
            bw.WriteSingle(m_duration);
            bw.WriteInt32(m_numberOfTransformTracks);
            bw.WriteInt32(m_numberOfFloatTracks);
            s.WriteClassPointer(bw, m_extractedMotion);
            s.WriteClassArray(bw, m_annotationTracks, nameof(m_annotationTracks));
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_type = xd.ReadFlag<AnimationType, int>(xe, nameof(m_type));
            m_duration = xd.ReadSingle(xe, nameof(m_duration));
            m_numberOfTransformTracks = xd.ReadInt32(xe, nameof(m_numberOfTransformTracks));
            m_numberOfFloatTracks = xd.ReadInt32(xe, nameof(m_numberOfFloatTracks));
            m_extractedMotion = xd.ReadClassPointer<hkaAnimatedReferenceFrame>(xe, nameof(m_extractedMotion));
            m_annotationTracks = xd.ReadClassArray<hkaAnnotationTrack>(xe, nameof(m_annotationTracks));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteEnum<AnimationType, int>(xe, nameof(m_type), m_type);
            xs.WriteFloat(xe, nameof(m_duration), m_duration);
            xs.WriteNumber(xe, nameof(m_numberOfTransformTracks), m_numberOfTransformTracks);
            xs.WriteNumber(xe, nameof(m_numberOfFloatTracks), m_numberOfFloatTracks);
            xs.WriteClassPointer(xe, nameof(m_extractedMotion), m_extractedMotion);
            xs.WriteClassArray(xe, nameof(m_annotationTracks), m_annotationTracks);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkaAnimation);
        }

        public bool Equals(hkaAnimation? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

