using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpListShapeChildInfo Signature: 0x80df0f90 size: 32 flags: FLAGS_NONE

    // m_shape m_class: hkpShape Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 0 flags: ALIGN_16|FLAGS_NONE enum: 
    // m_collisionFilterInfo m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_shapeSize m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 12 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_numChildShapes m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 16 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    internal partial class hkpListShapeChildInfo : IHavokObject, IEquatable<hkpListShapeChildInfo?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpShape? m_shape { set; get; }
        [field: HavokValueMember]
        public uint m_collisionFilterInfo { set; get; }
        [field: HavokValueMember]
        private int m_shapeSize { set; get; }
        [field: HavokValueMember]
        private int m_numChildShapes { set; get; }

        public virtual uint Signature { get; internal set; } = 0x80df0f90;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_shape = des.ReadClassPointer<hkpShape>(br);
            m_collisionFilterInfo = br.ReadUInt32();
            m_shapeSize = br.ReadInt32();
            m_numChildShapes = br.ReadInt32();
            br.Position += 12;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteClassPointer(bw, m_shape);
            bw.WriteUInt32(m_collisionFilterInfo);
            bw.WriteInt32(m_shapeSize);
            bw.WriteInt32(m_numChildShapes);
            bw.Position += 12;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_shape = xd.ReadClassPointer<hkpShape>(xe, nameof(m_shape));
            m_collisionFilterInfo = xd.ReadUInt32(xe, nameof(m_collisionFilterInfo));
            m_shapeSize = xd.ReadInt32(xe, nameof(m_shapeSize));
            m_numChildShapes = xd.ReadInt32(xe, nameof(m_numChildShapes));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClassPointer(xe, nameof(m_shape), m_shape);
            xs.WriteNumber(xe, nameof(m_collisionFilterInfo), m_collisionFilterInfo);
            xs.WriteNumber(xe, nameof(m_shapeSize), m_shapeSize);
            xs.WriteNumber(xe, nameof(m_numChildShapes), m_numChildShapes);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpListShapeChildInfo);
        }

        public bool Equals(hkpListShapeChildInfo? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

