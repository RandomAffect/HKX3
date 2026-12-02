using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpAngConstraintAtom Signature: 0x35bb3cd0 size: 4 flags: FLAGS_NONE

    // m_firstConstrainedAxis m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 2 flags: FLAGS_NONE enum: 
    // m_numConstrainedAxes m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 3 flags: FLAGS_NONE enum: 
    public partial class hkpAngConstraintAtom : hkpConstraintAtom, IEquatable<hkpAngConstraintAtom?>
    {
        [field: HavokValueMember]
        public byte m_firstConstrainedAxis { set; get; }
        [field: HavokValueMember]
        public byte m_numConstrainedAxes { set; get; }

        public override uint Signature { get; internal set; } = 0x35bb3cd0;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_firstConstrainedAxis = br.ReadByte();
            m_numConstrainedAxes = br.ReadByte();
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteByte(m_firstConstrainedAxis);
            bw.WriteByte(m_numConstrainedAxes);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_firstConstrainedAxis = xd.ReadByte(xe, nameof(m_firstConstrainedAxis));
            m_numConstrainedAxes = xd.ReadByte(xe, nameof(m_numConstrainedAxes));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_firstConstrainedAxis), m_firstConstrainedAxis);
            xs.WriteNumber(xe, nameof(m_numConstrainedAxes), m_numConstrainedAxes);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpAngConstraintAtom);
        }

        public bool Equals(hkpAngConstraintAtom? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

