using System;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpPointToPathConstraintData Signature: 0x8e7cb5da size: 192 flags: FLAGS_NONE

    // m_atoms m_class: hkpBridgeAtoms Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_path m_class: hkpParametricCurve Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    // m_maxFrictionForce m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 56 flags: FLAGS_NONE enum: 
    // m_angularConstrainedDOF m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 60 flags: FLAGS_NONE enum: OrientationConstraintType
    // m_transform_OS_KS m_class:  Type.TYPE_TRANSFORM Type.TYPE_VOID arrSize: 2 offset: 64 flags: FLAGS_NONE enum: 
    public partial class hkpPointToPathConstraintData : hkpConstraintData, IEquatable<hkpPointToPathConstraintData?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpBridgeAtoms m_atoms { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpParametricCurve? m_path { set; get; }
        [field: HavokValueMember]
        public float m_maxFrictionForce { set; get; }
        [field: HavokValueMember]
        public sbyte m_angularConstrainedDOF { set; get; }
        [field: HavokValueMember]
        public FixedArray<Matrix4x4> m_transform_OS_KS { get; } = new(2);

        public override uint Signature { set; get; } = 0x8e7cb5da;

        public override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_atoms.Read(des, br);
            m_path = des.ReadClassPointer<hkpParametricCurve>(br);
            m_maxFrictionForce = br.ReadSingle();
            m_angularConstrainedDOF = br.ReadSByte();
            br.Position += 3;
            m_transform_OS_KS.CopyFrom(des.ReadTransformCStyleArray(br, 2), nameof(m_transform_OS_KS));
        }

        public override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            m_atoms.Write(s, bw);
            s.WriteClassPointer(bw, m_path);
            bw.WriteSingle(m_maxFrictionForce);
            bw.WriteSByte(m_angularConstrainedDOF);
            bw.Position += 3;
            s.WriteTransformCStyleArray(bw, m_transform_OS_KS.Storage);
        }

        public override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_atoms = xd.ReadClass<hkpBridgeAtoms>(xe, nameof(m_atoms));
            m_path = xd.ReadClassPointer<hkpParametricCurve>(xe, nameof(m_path));
            m_maxFrictionForce = xd.ReadSingle(xe, nameof(m_maxFrictionForce));
            m_angularConstrainedDOF = xd.ReadFlag<OrientationConstraintType, sbyte>(xe, nameof(m_angularConstrainedDOF));
            m_transform_OS_KS.CopyFrom(xd.ReadTransformCStyleArray(xe, nameof(m_transform_OS_KS), 2), nameof(m_transform_OS_KS));
        }

        public override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClass<hkpBridgeAtoms>(xe, nameof(m_atoms), m_atoms);
            xs.WriteClassPointer(xe, nameof(m_path), m_path);
            xs.WriteFloat(xe, nameof(m_maxFrictionForce), m_maxFrictionForce);
            xs.WriteEnum<OrientationConstraintType, sbyte>(xe, nameof(m_angularConstrainedDOF), m_angularConstrainedDOF);
            xs.WriteTransformArray(xe, nameof(m_transform_OS_KS), m_transform_OS_KS.Storage, fixedLength: 2);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpPointToPathConstraintData);
        }

        public bool Equals(hkpPointToPathConstraintData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

