using System;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpPoweredChainDataConstraintInfo Signature: 0xf88aee25 size: 96 flags: FLAGS_NONE

    // m_pivotInA m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_pivotInB m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_aTc m_class:  Type.TYPE_QUATERNION Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_bTc m_class:  Type.TYPE_QUATERNION Type.TYPE_VOID arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    // m_motors m_class: hkpConstraintMotor Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 3 offset: 64 flags: FLAGS_NONE enum: 
    // m_switchBodies m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 88 flags: FLAGS_NONE enum: 
    public partial class hkpPoweredChainDataConstraintInfo : IHavokObject, IEquatable<hkpPoweredChainDataConstraintInfo?>
    {
        [field: HavokValueMember]
        public Vector4 m_pivotInA { set; get; }
        [field: HavokValueMember]
        public Vector4 m_pivotInB { set; get; }
        [field: HavokValueMember]
        public Quaternion m_aTc { set; get; }
        [field: HavokValueMember]
        public Quaternion m_bTc { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public FixedArray<hkpConstraintMotor?> m_motors { get; } = new(3);
        [field: HavokValueMember]
        public bool m_switchBodies { set; get; }

        public virtual uint Signature { get; internal set; } = 0xf88aee25;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_pivotInA = br.ReadVector4();
            m_pivotInB = br.ReadVector4();
            m_aTc = des.ReadQuaternion(br);
            m_bTc = des.ReadQuaternion(br);
            des.ReadClassPointerCStyleArray<hkpConstraintMotor>(br, m_motors.Storage);
            m_switchBodies = br.ReadBoolean();
            br.Position += 7;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteVector4(m_pivotInA);
            bw.WriteVector4(m_pivotInB);
            s.WriteQuaternion(bw, m_aTc);
            s.WriteQuaternion(bw, m_bTc);
            s.WriteClassPointerCStyleArray(bw, m_motors.Storage);
            bw.WriteBoolean(m_switchBodies);
            bw.Position += 7;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_pivotInA = xd.ReadVector4(xe, nameof(m_pivotInA));
            m_pivotInB = xd.ReadVector4(xe, nameof(m_pivotInB));
            m_aTc = xd.ReadQuaternion(xe, nameof(m_aTc));
            m_bTc = xd.ReadQuaternion(xe, nameof(m_bTc));
            xd.ReadClassPointerCStyleArray<hkpConstraintMotor>(xe, nameof(m_motors), m_motors.Storage);
            m_switchBodies = xd.ReadBoolean(xe, nameof(m_switchBodies));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteVector4(xe, nameof(m_pivotInA), m_pivotInA);
            xs.WriteVector4(xe, nameof(m_pivotInB), m_pivotInB);
            xs.WriteQuaternion(xe, nameof(m_aTc), m_aTc);
            xs.WriteQuaternion(xe, nameof(m_bTc), m_bTc);
            xs.WriteClassPointerArray(xe, nameof(m_motors), m_motors.Storage, fixedLength: 3);
            xs.WriteBoolean(xe, nameof(m_switchBodies), m_switchBodies);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpPoweredChainDataConstraintInfo);
        }

        public bool Equals(hkpPoweredChainDataConstraintInfo? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

