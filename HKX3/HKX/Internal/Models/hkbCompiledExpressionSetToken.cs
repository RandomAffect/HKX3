using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbCompiledExpressionSetToken Signature: 0xc6aaccc8 size: 8 flags: FLAGS_NONE

    // m_data m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_type m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 4 flags: FLAGS_NONE enum: TokenType
    // m_operator m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 5 flags: FLAGS_NONE enum: Operator
    internal partial class hkbCompiledExpressionSetToken : IHavokObject, IEquatable<hkbCompiledExpressionSetToken?>
    {
        [field: HavokValueMember]
        public float m_data { set; get; }
        [field: HavokValueMember]
        public sbyte m_type { set; get; }
        [field: HavokValueMember]
        public sbyte m_operator { set; get; }

        public virtual uint Signature { get; internal set; } = 0xc6aaccc8;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_data = br.ReadSingle();
            m_type = br.ReadSByte();
            m_operator = br.ReadSByte();
            br.Position += 2;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteSingle(m_data);
            bw.WriteSByte(m_type);
            bw.WriteSByte(m_operator);
            bw.Position += 2;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_data = xd.ReadSingle(xe, nameof(m_data));
            m_type = xd.ReadFlag<TokenType, sbyte>(xe, nameof(m_type));
            m_operator = xd.ReadFlag<Operator, sbyte>(xe, nameof(m_operator));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteFloat(xe, nameof(m_data), m_data);
            xs.WriteEnum<TokenType, sbyte>(xe, nameof(m_type), m_type);
            xs.WriteEnum<Operator, sbyte>(xe, nameof(m_operator), m_operator);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbCompiledExpressionSetToken);
        }

        public bool Equals(hkbCompiledExpressionSetToken? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

