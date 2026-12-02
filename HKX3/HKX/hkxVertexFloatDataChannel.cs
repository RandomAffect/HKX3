using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkxVertexFloatDataChannel Signature: 0xbeeb397c size: 40 flags: FLAGS_NONE

    // m_perVertexFloats m_class:  Type.TYPE_ARRAY Type.TYPE_REAL arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_dimensions m_class:  Type.TYPE_ENUM Type.TYPE_UINT8 arrSize: 0 offset: 32 flags: FLAGS_NONE enum: VertexFloatDimensions
    public partial class hkxVertexFloatDataChannel : hkReferencedObject, IEquatable<hkxVertexFloatDataChannel?>
    {
        [field: HavokValueMember]
        public IList<float> m_perVertexFloats { set; get; } = Array.Empty<float>();
        [field: HavokValueMember]
        public byte m_dimensions { set; get; }

        public override uint Signature { get; internal set; } = 0xbeeb397c;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_perVertexFloats = des.ReadSingleArray(br);
            m_dimensions = br.ReadByte();
            br.Position += 7;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteSingleArray(bw, m_perVertexFloats);
            bw.WriteByte(m_dimensions);
            bw.Position += 7;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_perVertexFloats = xd.ReadSingleArray(xe, nameof(m_perVertexFloats));
            m_dimensions = xd.ReadFlag<VertexFloatDimensions, byte>(xe, nameof(m_dimensions));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteFloatArray(xe, nameof(m_perVertexFloats), m_perVertexFloats);
            xs.WriteEnum<VertexFloatDimensions, byte>(xe, nameof(m_dimensions), m_dimensions);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkxVertexFloatDataChannel);
        }

        public bool Equals(hkxVertexFloatDataChannel? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

