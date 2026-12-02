using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkMoppBvTreeShapeBase Signature: 0x7c338c66 size: 80 flags: FLAGS_NONE

    // m_code m_class: hkpMoppCode Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 40 flags: FLAGS_NONE enum: 
    // m_moppData m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 48 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_moppDataSize m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 56 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_codeInfoCopy m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 64 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkMoppBvTreeShapeBase : hkpBvTreeShape, IEquatable<hkMoppBvTreeShapeBase?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpMoppCode? m_code { set; get; }
        private object? m_moppData { set; get; }
        [field: HavokValueMember]
        private uint m_moppDataSize { set; get; }
        [field: HavokValueMember]
        private Vector4 m_codeInfoCopy { set; get; }

        public override uint Signature { get; internal set; } = 0x7c338c66;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_code = des.ReadClassPointer<hkpMoppCode>(br);
            des.ReadEmptyPointer(br);
            m_moppDataSize = br.ReadUInt32();
            br.Position += 4;
            m_codeInfoCopy = br.ReadVector4();
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointer(bw, m_code);
            s.WriteVoidPointer(bw);
            bw.WriteUInt32(m_moppDataSize);
            bw.Position += 4;
            bw.WriteVector4(m_codeInfoCopy);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_code = xd.ReadClassPointer<hkpMoppCode>(xe, nameof(m_code));
            xd.ReadEmptyPointer(xe, nameof(m_moppData));
            m_moppDataSize = xd.ReadUInt32(xe, nameof(m_moppDataSize));
            m_codeInfoCopy = xd.ReadVector4(xe, nameof(m_codeInfoCopy));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_code), m_code);
            xs.WriteEmptyPointer(xe, nameof(m_moppData));
            xs.WriteNumber(xe, nameof(m_moppDataSize), m_moppDataSize);
            xs.WriteVector4(xe, nameof(m_codeInfoCopy), m_codeInfoCopy);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkMoppBvTreeShapeBase);
        }

        public bool Equals(hkMoppBvTreeShapeBase? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

