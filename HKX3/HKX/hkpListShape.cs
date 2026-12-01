using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpListShape Signature: 0xa1937cbd size: 144 flags: FLAGS_NONE

    // m_childInfo m_class: hkpListShapeChildInfo Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    // m_flags m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 64 flags: FLAGS_NONE enum: 
    // m_numDisabledChildren m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 66 flags: FLAGS_NONE enum: 
    // m_aabbHalfExtents m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_aabbCenter m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 96 flags: FLAGS_NONE enum: 
    // m_enabledChildren m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 8 offset: 112 flags: FLAGS_NONE enum: 
    public partial class hkpListShape : hkpShapeCollection, IEquatable<hkpListShape?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkpListShapeChildInfo> m_childInfo { set; get; } = Array.Empty<hkpListShapeChildInfo>();
        [field: HavokValueMember]
        public ushort m_flags { set; get; }
        [field: HavokValueMember]
        public ushort m_numDisabledChildren { set; get; }
        [field: HavokValueMember]
        public Vector4 m_aabbHalfExtents { set; get; }
        [field: HavokValueMember]
        public Vector4 m_aabbCenter { set; get; }
        [field: HavokValueMember]
        public FixedArray<uint> m_enabledChildren { get; } = new(8);

        public override uint Signature { set; get; } = 0xa1937cbd;

        public override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_childInfo = des.ReadClassArray<hkpListShapeChildInfo>(br);
            m_flags = br.ReadUInt16();
            m_numDisabledChildren = br.ReadUInt16();
            br.Position += 12;
            m_aabbHalfExtents = br.ReadVector4();
            m_aabbCenter = br.ReadVector4();
            m_enabledChildren.CopyFrom(des.ReadUInt32CStyleArray(br, 8), nameof(m_enabledChildren));
        }

        public override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassArray(bw, m_childInfo, nameof(m_childInfo));
            bw.WriteUInt16(m_flags);
            bw.WriteUInt16(m_numDisabledChildren);
            bw.Position += 12;
            bw.WriteVector4(m_aabbHalfExtents);
            bw.WriteVector4(m_aabbCenter);
            s.WriteUInt32CStyleArray(bw, m_enabledChildren.Storage);
        }

        public override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_childInfo = xd.ReadClassArray<hkpListShapeChildInfo>(xe, nameof(m_childInfo));
            m_flags = xd.ReadUInt16(xe, nameof(m_flags));
            m_numDisabledChildren = xd.ReadUInt16(xe, nameof(m_numDisabledChildren));
            m_aabbHalfExtents = xd.ReadVector4(xe, nameof(m_aabbHalfExtents));
            m_aabbCenter = xd.ReadVector4(xe, nameof(m_aabbCenter));
            m_enabledChildren.CopyFrom(xd.ReadUInt32CStyleArray(xe, nameof(m_enabledChildren), 8), nameof(m_enabledChildren));
        }

        public override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassArray(xe, nameof(m_childInfo), m_childInfo);
            xs.WriteNumber(xe, nameof(m_flags), m_flags);
            xs.WriteNumber(xe, nameof(m_numDisabledChildren), m_numDisabledChildren);
            xs.WriteVector4(xe, nameof(m_aabbHalfExtents), m_aabbHalfExtents);
            xs.WriteVector4(xe, nameof(m_aabbCenter), m_aabbCenter);
            xs.WriteNumberArray(xe, nameof(m_enabledChildren), m_enabledChildren.Storage, fixedLength: 8);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpListShape);
        }

        public bool Equals(hkpListShape? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

