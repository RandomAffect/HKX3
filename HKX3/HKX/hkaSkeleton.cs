using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkaSkeleton Signature: 0x366e8220 size: 120 flags: FLAGS_NONE

    // m_name m_class:  Type.TYPE_STRINGPTR Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_parentIndices m_class:  Type.TYPE_ARRAY Type.TYPE_INT16 arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_bones m_class: hkaBone Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 40 flags: FLAGS_NONE enum: 
    // m_referencePose m_class:  Type.TYPE_ARRAY Type.TYPE_QSTRANSFORM arrSize: 0 offset: 56 flags: FLAGS_NONE enum: 
    // m_referenceFloats m_class:  Type.TYPE_ARRAY Type.TYPE_REAL arrSize: 0 offset: 72 flags: FLAGS_NONE enum: 
    // m_floatSlots m_class:  Type.TYPE_ARRAY Type.TYPE_STRINGPTR arrSize: 0 offset: 88 flags: FLAGS_NONE enum: 
    // m_localFrames m_class: hkaSkeletonLocalFrameOnBone Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 104 flags: FLAGS_NONE enum: 
    public partial class hkaSkeleton : hkReferencedObject, IEquatable<hkaSkeleton?>
    {
        [field: HavokValueMember]
        public string? m_name { set; get; } = "";
        [field: HavokValueMember]
        public IList<short> m_parentIndices { set; get; } = Array.Empty<short>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkaBone> m_bones { set; get; } = Array.Empty<hkaBone>();
        [field: HavokValueMember(HavokValueProjection.Matrix3)]
        public IList<Matrix4x4> m_referencePose { set; get; } = Array.Empty<Matrix4x4>();
        [field: HavokValueMember]
        public IList<float> m_referenceFloats { set; get; } = Array.Empty<float>();
        [field: HavokValueMember]
        public IList<string?> m_floatSlots { set; get; } = Array.Empty<string?>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkaSkeletonLocalFrameOnBone> m_localFrames { set; get; } = Array.Empty<hkaSkeletonLocalFrameOnBone>();

        public override uint Signature { get; internal set; } = 0x366e8220;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_name = des.ReadStringPointer(br);
            m_parentIndices = des.ReadInt16Array(br);
            m_bones = des.ReadClassArray<hkaBone>(br);
            m_referencePose = des.ReadQSTransformArray(br);
            m_referenceFloats = des.ReadSingleArray(br);
            m_floatSlots = des.ReadStringPointerArray(br);
            m_localFrames = des.ReadClassArray<hkaSkeletonLocalFrameOnBone>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteStringPointer(bw, m_name);
            s.WriteInt16Array(bw, m_parentIndices);
            s.WriteClassArray(bw, m_bones, nameof(m_bones));
            s.WriteQSTransformArray(bw, m_referencePose);
            s.WriteSingleArray(bw, m_referenceFloats);
            s.WriteStringPointerArray(bw, m_floatSlots);
            s.WriteClassArray(bw, m_localFrames, nameof(m_localFrames));
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_name = xd.ReadString(xe, nameof(m_name));
            m_parentIndices = xd.ReadInt16Array(xe, nameof(m_parentIndices));
            m_bones = xd.ReadClassArray<hkaBone>(xe, nameof(m_bones));
            m_referencePose = xd.ReadQSTransformArray(xe, nameof(m_referencePose));
            m_referenceFloats = xd.ReadSingleArray(xe, nameof(m_referenceFloats));
            m_floatSlots = xd.ReadStringArray(xe, nameof(m_floatSlots));
            m_localFrames = xd.ReadClassArray<hkaSkeletonLocalFrameOnBone>(xe, nameof(m_localFrames));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteString(xe, nameof(m_name), m_name);
            xs.WriteNumberArray(xe, nameof(m_parentIndices), m_parentIndices);
            xs.WriteClassArray(xe, nameof(m_bones), m_bones);
            xs.WriteQSTransformArray(xe, nameof(m_referencePose), m_referencePose);
            xs.WriteFloatArray(xe, nameof(m_referenceFloats), m_referenceFloats);
            xs.WriteStringArray(xe, nameof(m_floatSlots), m_floatSlots);
            xs.WriteClassArray(xe, nameof(m_localFrames), m_localFrames);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkaSkeleton);
        }

        public bool Equals(hkaSkeleton? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

