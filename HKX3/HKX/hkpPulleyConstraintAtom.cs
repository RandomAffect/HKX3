using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpPulleyConstraintAtom Signature: 0x94a08848 size: 64 flags: FLAGS_NONE

    // m_fixedPivotAinWorld m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_fixedPivotBinWorld m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_ropeLength m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    // m_leverageOnBodyB m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 52 flags: FLAGS_NONE enum: 
    public partial class hkpPulleyConstraintAtom : hkpConstraintAtom, IEquatable<hkpPulleyConstraintAtom?>
    {
        [field: HavokValueMember]
        public Vector4 m_fixedPivotAinWorld { set; get; }
        [field: HavokValueMember]
        public Vector4 m_fixedPivotBinWorld { set; get; }
        [field: HavokValueMember]
        public float m_ropeLength { set; get; }
        [field: HavokValueMember]
        public float m_leverageOnBodyB { set; get; }

        public override uint Signature { get; internal set; } = 0x94a08848;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            br.Position += 14;
            m_fixedPivotAinWorld = br.ReadVector4();
            m_fixedPivotBinWorld = br.ReadVector4();
            m_ropeLength = br.ReadSingle();
            m_leverageOnBodyB = br.ReadSingle();
            br.Position += 8;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.Position += 14;
            bw.WriteVector4(m_fixedPivotAinWorld);
            bw.WriteVector4(m_fixedPivotBinWorld);
            bw.WriteSingle(m_ropeLength);
            bw.WriteSingle(m_leverageOnBodyB);
            bw.Position += 8;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_fixedPivotAinWorld = xd.ReadVector4(xe, nameof(m_fixedPivotAinWorld));
            m_fixedPivotBinWorld = xd.ReadVector4(xe, nameof(m_fixedPivotBinWorld));
            m_ropeLength = xd.ReadSingle(xe, nameof(m_ropeLength));
            m_leverageOnBodyB = xd.ReadSingle(xe, nameof(m_leverageOnBodyB));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteVector4(xe, nameof(m_fixedPivotAinWorld), m_fixedPivotAinWorld);
            xs.WriteVector4(xe, nameof(m_fixedPivotBinWorld), m_fixedPivotBinWorld);
            xs.WriteFloat(xe, nameof(m_ropeLength), m_ropeLength);
            xs.WriteFloat(xe, nameof(m_leverageOnBodyB), m_leverageOnBodyB);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpPulleyConstraintAtom);
        }

        public bool Equals(hkpPulleyConstraintAtom? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

