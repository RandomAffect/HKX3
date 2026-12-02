using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpSetLocalTranslationsConstraintAtom Signature: 0x5cbfcf4a size: 48 flags: FLAGS_NONE

    // m_translationA m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_translationB m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    public partial class hkpSetLocalTranslationsConstraintAtom : hkpConstraintAtom, IEquatable<hkpSetLocalTranslationsConstraintAtom?>
    {
        [field: HavokValueMember]
        public Vector4 m_translationA { set; get; }
        [field: HavokValueMember]
        public Vector4 m_translationB { set; get; }

        public override uint Signature { get; internal set; } = 0x5cbfcf4a;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            br.Position += 14;
            m_translationA = br.ReadVector4();
            m_translationB = br.ReadVector4();
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.Position += 14;
            bw.WriteVector4(m_translationA);
            bw.WriteVector4(m_translationB);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_translationA = xd.ReadVector4(xe, nameof(m_translationA));
            m_translationB = xd.ReadVector4(xe, nameof(m_translationB));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteVector4(xe, nameof(m_translationA), m_translationA);
            xs.WriteVector4(xe, nameof(m_translationB), m_translationB);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpSetLocalTranslationsConstraintAtom);
        }

        public bool Equals(hkpSetLocalTranslationsConstraintAtom? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

