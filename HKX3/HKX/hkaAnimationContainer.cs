using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkaAnimationContainer Signature: 0x8dc20333 size: 96 flags: FLAGS_NONE

    // m_skeletons m_class: hkaSkeleton Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_animations m_class: hkaAnimation Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_bindings m_class: hkaAnimationBinding Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    // m_attachments m_class: hkaBoneAttachment Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 64 flags: FLAGS_NONE enum: 
    // m_skins m_class: hkaMeshBinding Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    public partial class hkaAnimationContainer : hkReferencedObject, IEquatable<hkaAnimationContainer?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkaSkeleton?> m_skeletons { set; get; } = Array.Empty<hkaSkeleton?>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkaAnimation?> m_animations { set; get; } = Array.Empty<hkaAnimation?>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkaAnimationBinding?> m_bindings { set; get; } = Array.Empty<hkaAnimationBinding?>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkaBoneAttachment?> m_attachments { set; get; } = Array.Empty<hkaBoneAttachment?>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkaMeshBinding?> m_skins { set; get; } = Array.Empty<hkaMeshBinding?>();

        public override uint Signature { get; internal set; } = 0x8dc20333;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_skeletons = des.ReadClassPointerArray<hkaSkeleton>(br);
            m_animations = des.ReadClassPointerArray<hkaAnimation>(br);
            m_bindings = des.ReadClassPointerArray<hkaAnimationBinding>(br);
            m_attachments = des.ReadClassPointerArray<hkaBoneAttachment>(br);
            m_skins = des.ReadClassPointerArray<hkaMeshBinding>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointerArray(bw, m_skeletons);
            s.WriteClassPointerArray(bw, m_animations);
            s.WriteClassPointerArray(bw, m_bindings);
            s.WriteClassPointerArray(bw, m_attachments);
            s.WriteClassPointerArray(bw, m_skins);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_skeletons = xd.ReadClassPointerArray<hkaSkeleton>(xe, nameof(m_skeletons));
            m_animations = xd.ReadClassPointerArray<hkaAnimation>(xe, nameof(m_animations));
            m_bindings = xd.ReadClassPointerArray<hkaAnimationBinding>(xe, nameof(m_bindings));
            m_attachments = xd.ReadClassPointerArray<hkaBoneAttachment>(xe, nameof(m_attachments));
            m_skins = xd.ReadClassPointerArray<hkaMeshBinding>(xe, nameof(m_skins));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointerArray(xe, nameof(m_skeletons), m_skeletons);
            xs.WriteClassPointerArray(xe, nameof(m_animations), m_animations);
            xs.WriteClassPointerArray(xe, nameof(m_bindings), m_bindings);
            xs.WriteClassPointerArray(xe, nameof(m_attachments), m_attachments);
            xs.WriteClassPointerArray(xe, nameof(m_skins), m_skins);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkaAnimationContainer);
        }

        public bool Equals(hkaAnimationContainer? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

