using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpSimpleShapePhantomCollisionDetail Signature: 0x98bfa6ce size: 8 flags: FLAGS_NOT_SERIALIZABLE

    // m_collidable m_class: hkpCollidable Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    internal partial class hkpSimpleShapePhantomCollisionDetail : IHavokObject, IEquatable<hkpSimpleShapePhantomCollisionDetail?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpCollidable? m_collidable { set; get; }

        public virtual uint Signature { get; internal set; } = 0x98bfa6ce;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_collidable = des.ReadClassPointer<hkpCollidable>(br);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteClassPointer(bw, m_collidable);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_collidable = xd.ReadClassPointer<hkpCollidable>(xe, nameof(m_collidable));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClassPointer(xe, nameof(m_collidable), m_collidable);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpSimpleShapePhantomCollisionDetail);
        }

        public bool Equals(hkpSimpleShapePhantomCollisionDetail? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

