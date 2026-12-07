using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpStiffSpringChainDataConstraintInfo Signature: 0xc624a180 size: 48 flags: FLAGS_NONE

    // m_pivotInA m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_pivotInB m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_springLength m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    internal partial class hkpStiffSpringChainDataConstraintInfo : IHavokObject, IEquatable<hkpStiffSpringChainDataConstraintInfo?>
    {
        [field: HavokValueMember]
        public Vector4 m_pivotInA { set; get; }
        [field: HavokValueMember]
        public Vector4 m_pivotInB { set; get; }
        [field: HavokValueMember]
        public float m_springLength { set; get; }

        public virtual uint Signature { get; internal set; } = 0xc624a180;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_pivotInA = br.ReadVector4();
            m_pivotInB = br.ReadVector4();
            m_springLength = br.ReadSingle();
            br.Position += 12;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteVector4(m_pivotInA);
            bw.WriteVector4(m_pivotInB);
            bw.WriteSingle(m_springLength);
            bw.Position += 12;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_pivotInA = xd.ReadVector4(xe, nameof(m_pivotInA));
            m_pivotInB = xd.ReadVector4(xe, nameof(m_pivotInB));
            m_springLength = xd.ReadSingle(xe, nameof(m_springLength));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteVector4(xe, nameof(m_pivotInA), m_pivotInA);
            xs.WriteVector4(xe, nameof(m_pivotInB), m_pivotInB);
            xs.WriteFloat(xe, nameof(m_springLength), m_springLength);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpStiffSpringChainDataConstraintInfo);
        }

        public bool Equals(hkpStiffSpringChainDataConstraintInfo? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

