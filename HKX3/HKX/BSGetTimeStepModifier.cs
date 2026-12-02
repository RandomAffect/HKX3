using System;
using System.Xml.Linq;

namespace HKX3
{
    // BSGetTimeStepModifier Signature: 0xbda33bfe size: 88 flags: FLAGS_NONE

    // m_timeStep m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    public partial class BSGetTimeStepModifier : hkbModifier, IEquatable<BSGetTimeStepModifier?>
    {
        [field: HavokValueMember]
        public float m_timeStep { set; get; }

        public override uint Signature { get; internal set; } = 0xbda33bfe;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_timeStep = br.ReadSingle();
            br.Position += 4;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteSingle(m_timeStep);
            bw.Position += 4;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_timeStep = xd.ReadSingle(xe, nameof(m_timeStep));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteFloat(xe, nameof(m_timeStep), m_timeStep);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as BSGetTimeStepModifier);
        }

        public bool Equals(BSGetTimeStepModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

