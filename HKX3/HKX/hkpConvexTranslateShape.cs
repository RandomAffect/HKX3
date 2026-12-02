using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpConvexTranslateShape Signature: 0x5ba0a5f7 size: 80 flags: FLAGS_NONE

    // m_translation m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 64 flags: FLAGS_NONE enum: 
    public partial class hkpConvexTranslateShape : hkpConvexTransformShapeBase, IEquatable<hkpConvexTranslateShape?>
    {
        [field: HavokValueMember]
        public Vector4 m_translation { set; get; }

        public override uint Signature { get; internal set; } = 0x5ba0a5f7;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_translation = br.ReadVector4();
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteVector4(m_translation);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_translation = xd.ReadVector4(xe, nameof(m_translation));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteVector4(xe, nameof(m_translation), m_translation);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpConvexTranslateShape);
        }

        public bool Equals(hkpConvexTranslateShape? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

