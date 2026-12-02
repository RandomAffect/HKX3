using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkaMeshBinding Signature: 0x81d9950b size: 72 flags: FLAGS_NONE

    // m_mesh m_class: hkxMesh Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_originalSkeletonName m_class:  Type.TYPE_STRINGPTR Type.TYPE_VOID arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_skeleton m_class: hkaSkeleton Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_mappings m_class: hkaMeshBindingMapping Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 40 flags: FLAGS_NONE enum: 
    // m_boneFromSkinMeshTransforms m_class:  Type.TYPE_ARRAY Type.TYPE_TRANSFORM arrSize: 0 offset: 56 flags: FLAGS_NONE enum: 
    public partial class hkaMeshBinding : hkReferencedObject, IEquatable<hkaMeshBinding?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkxMesh? m_mesh { set; get; }
        [field: HavokValueMember]
        public string? m_originalSkeletonName { set; get; } = "";
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkaSkeleton? m_skeleton { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkaMeshBindingMapping> m_mappings { set; get; } = Array.Empty<hkaMeshBindingMapping>();
        [field: HavokValueMember]
        public IList<Matrix4x4> m_boneFromSkinMeshTransforms { set; get; } = Array.Empty<Matrix4x4>();

        public override uint Signature { get; internal set; } = 0x81d9950b;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_mesh = des.ReadClassPointer<hkxMesh>(br);
            m_originalSkeletonName = des.ReadStringPointer(br);
            m_skeleton = des.ReadClassPointer<hkaSkeleton>(br);
            m_mappings = des.ReadClassArray<hkaMeshBindingMapping>(br);
            m_boneFromSkinMeshTransforms = des.ReadTransformArray(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointer(bw, m_mesh);
            s.WriteStringPointer(bw, m_originalSkeletonName);
            s.WriteClassPointer(bw, m_skeleton);
            s.WriteClassArray(bw, m_mappings, nameof(m_mappings));
            s.WriteTransformArray(bw, m_boneFromSkinMeshTransforms);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_mesh = xd.ReadClassPointer<hkxMesh>(xe, nameof(m_mesh));
            m_originalSkeletonName = xd.ReadString(xe, nameof(m_originalSkeletonName));
            m_skeleton = xd.ReadClassPointer<hkaSkeleton>(xe, nameof(m_skeleton));
            m_mappings = xd.ReadClassArray<hkaMeshBindingMapping>(xe, nameof(m_mappings));
            m_boneFromSkinMeshTransforms = xd.ReadTransformArray(xe, nameof(m_boneFromSkinMeshTransforms));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_mesh), m_mesh);
            xs.WriteString(xe, nameof(m_originalSkeletonName), m_originalSkeletonName);
            xs.WriteClassPointer(xe, nameof(m_skeleton), m_skeleton);
            xs.WriteClassArray(xe, nameof(m_mappings), m_mappings);
            xs.WriteTransformArray(xe, nameof(m_boneFromSkinMeshTransforms), m_boneFromSkinMeshTransforms);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkaMeshBinding);
        }

        public bool Equals(hkaMeshBinding? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

