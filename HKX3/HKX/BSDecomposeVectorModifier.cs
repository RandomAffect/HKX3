using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // BSDecomposeVectorModifier Signature: 0x31f6b8b6 size: 112 flags: FLAGS_NONE

    // m_vector m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_x m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 96 flags: FLAGS_NONE enum: 
    // m_y m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 100 flags: FLAGS_NONE enum: 
    // m_z m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 104 flags: FLAGS_NONE enum: 
    // m_w m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 108 flags: FLAGS_NONE enum: 
    public partial class BSDecomposeVectorModifier : hkbModifier, IEquatable<BSDecomposeVectorModifier?>
    {
        [field: HavokValueMember]
        public Vector4 m_vector { set; get; }
        [field: HavokValueMember]
        public float m_x { set; get; }
        [field: HavokValueMember]
        public float m_y { set; get; }
        [field: HavokValueMember]
        public float m_z { set; get; }
        [field: HavokValueMember]
        public float m_w { set; get; }

        public override uint Signature { get; internal set; } = 0x31f6b8b6;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_vector = br.ReadVector4();
            m_x = br.ReadSingle();
            m_y = br.ReadSingle();
            m_z = br.ReadSingle();
            m_w = br.ReadSingle();
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteVector4(m_vector);
            bw.WriteSingle(m_x);
            bw.WriteSingle(m_y);
            bw.WriteSingle(m_z);
            bw.WriteSingle(m_w);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_vector = xd.ReadVector4(xe, nameof(m_vector));
            m_x = xd.ReadSingle(xe, nameof(m_x));
            m_y = xd.ReadSingle(xe, nameof(m_y));
            m_z = xd.ReadSingle(xe, nameof(m_z));
            m_w = xd.ReadSingle(xe, nameof(m_w));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteVector4(xe, nameof(m_vector), m_vector);
            xs.WriteFloat(xe, nameof(m_x), m_x);
            xs.WriteFloat(xe, nameof(m_y), m_y);
            xs.WriteFloat(xe, nameof(m_z), m_z);
            xs.WriteFloat(xe, nameof(m_w), m_w);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as BSDecomposeVectorModifier);
        }

        public bool Equals(BSDecomposeVectorModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

