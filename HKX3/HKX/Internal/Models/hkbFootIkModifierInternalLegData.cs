using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkbFootIkModifierInternalLegData Signature: 0xe5ca3677 size: 32 flags: FLAGS_NONE

    // m_groundPosition m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_footIkSolver m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 16 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    internal partial class hkbFootIkModifierInternalLegData : IHavokObject, IEquatable<hkbFootIkModifierInternalLegData?>
    {
        [field: HavokValueMember]
        public Vector4 m_groundPosition { set; get; }
        private object? m_footIkSolver { set; get; }

        public virtual uint Signature { get; internal set; } = 0xe5ca3677;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_groundPosition = br.ReadVector4();
            des.ReadEmptyPointer(br);
            br.Position += 8;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteVector4(m_groundPosition);
            s.WriteVoidPointer(bw);
            bw.Position += 8;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_groundPosition = xd.ReadVector4(xe, nameof(m_groundPosition));
            xd.ReadEmptyPointer(xe, nameof(m_footIkSolver));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteVector4(xe, nameof(m_groundPosition), m_groundPosition);
            xs.WriteEmptyPointer(xe, nameof(m_footIkSolver));
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbFootIkModifierInternalLegData);
        }

        public bool Equals(hkbFootIkModifierInternalLegData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

