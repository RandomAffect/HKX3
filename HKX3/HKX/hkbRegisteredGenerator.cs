using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkbRegisteredGenerator Signature: 0x58b1d082 size: 96 flags: FLAGS_NONE

    // m_generator m_class: hkbGenerator Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    // m_relativePosition m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 64 flags: FLAGS_NONE enum: 
    // m_relativeDirection m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    public partial class hkbRegisteredGenerator : hkbBindable, IEquatable<hkbRegisteredGenerator?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbGenerator? m_generator { set; get; }
        [field: HavokValueMember]
        public Vector4 m_relativePosition { set; get; }
        [field: HavokValueMember]
        public Vector4 m_relativeDirection { set; get; }

        public override uint Signature { get; internal set; } = 0x58b1d082;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_generator = des.ReadClassPointer<hkbGenerator>(br);
            br.Position += 8;
            m_relativePosition = br.ReadVector4();
            m_relativeDirection = br.ReadVector4();
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointer(bw, m_generator);
            bw.Position += 8;
            bw.WriteVector4(m_relativePosition);
            bw.WriteVector4(m_relativeDirection);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_generator = xd.ReadClassPointer<hkbGenerator>(xe, nameof(m_generator));
            m_relativePosition = xd.ReadVector4(xe, nameof(m_relativePosition));
            m_relativeDirection = xd.ReadVector4(xe, nameof(m_relativeDirection));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_generator), m_generator);
            xs.WriteVector4(xe, nameof(m_relativePosition), m_relativePosition);
            xs.WriteVector4(xe, nameof(m_relativeDirection), m_relativeDirection);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbRegisteredGenerator);
        }

        public bool Equals(hkbRegisteredGenerator? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

