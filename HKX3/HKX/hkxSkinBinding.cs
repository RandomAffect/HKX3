using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkxSkinBinding Signature: 0x5a93f338 size: 128 flags: FLAGS_NONE

    // m_mesh m_class: hkxMesh Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_nodeNames m_class:  Type.TYPE_ARRAY Type.TYPE_STRINGPTR arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_bindPose m_class:  Type.TYPE_ARRAY Type.TYPE_MATRIX4 arrSize: 0 offset: 40 flags: FLAGS_NONE enum: 
    // m_initSkinTransform m_class:  Type.TYPE_MATRIX4 Type.TYPE_VOID arrSize: 0 offset: 64 flags: FLAGS_NONE enum: 
    public partial class hkxSkinBinding : hkReferencedObject, IEquatable<hkxSkinBinding?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkxMesh? m_mesh { set; get; }
        [field: HavokValueMember]
        public IList<string?> m_nodeNames { set; get; } = Array.Empty<string?>();
        [field: HavokValueMember]
        public IList<Matrix4x4> m_bindPose { set; get; } = Array.Empty<Matrix4x4>();
        [field: HavokValueMember]
        public Matrix4x4 m_initSkinTransform { set; get; }

        public override uint Signature { get; internal set; } = 0x5a93f338;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_mesh = des.ReadClassPointer<hkxMesh>(br);
            m_nodeNames = des.ReadStringPointerArray(br);
            m_bindPose = des.ReadMatrix4Array(br);
            br.Position += 8;
            m_initSkinTransform = des.ReadMatrix4(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointer(bw, m_mesh);
            s.WriteStringPointerArray(bw, m_nodeNames);
            s.WriteMatrix4Array(bw, m_bindPose);
            bw.Position += 8;
            s.WriteMatrix4(bw, m_initSkinTransform);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_mesh = xd.ReadClassPointer<hkxMesh>(xe, nameof(m_mesh));
            m_nodeNames = xd.ReadStringArray(xe, nameof(m_nodeNames));
            m_bindPose = xd.ReadMatrix4Array(xe, nameof(m_bindPose));
            m_initSkinTransform = xd.ReadMatrix4(xe, nameof(m_initSkinTransform));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_mesh), m_mesh);
            xs.WriteStringArray(xe, nameof(m_nodeNames), m_nodeNames);
            xs.WriteMatrix4Array(xe, nameof(m_bindPose), m_bindPose);
            xs.WriteMatrix4(xe, nameof(m_initSkinTransform), m_initSkinTransform);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkxSkinBinding);
        }

        public bool Equals(hkxSkinBinding? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

