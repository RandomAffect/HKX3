using System;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkHalf8 Signature: 0x7684dc80 size: 16 flags: FLAGS_NONE

    // m_quad m_class:  Type.TYPE_HALF Type.TYPE_VOID arrSize: 8 offset: 0 flags: ALIGN_16|FLAGS_NONE enum: 
    public partial class hkHalf8 : IHavokObject, IEquatable<hkHalf8?>
    {
        [field: HavokValueMember]
        public FixedArray<Half> m_quad { get; } = new(8);

        public virtual uint Signature { set; get; } = 0x7684dc80;

        public virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_quad.CopyFrom(des.ReadHalfCStyleArray(br, 8), nameof(m_quad));
        }

        public virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteHalfCStyleArray(bw, m_quad.Storage);
        }

        public virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_quad.CopyFrom(xd.ReadHalfCStyleArray(xe, nameof(m_quad), 8), nameof(m_quad));
        }

        public virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteFloatArray(xe, nameof(m_quad), m_quad.Storage, fixedLength: 8);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkHalf8);
        }

        public bool Equals(hkHalf8? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

