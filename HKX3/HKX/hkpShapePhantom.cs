using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpShapePhantom Signature: 0xcb22fbcd size: 416 flags: FLAGS_NONE

    // m_motionState m_class: hkMotionState Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 240 flags: FLAGS_NONE enum: 
    public partial class hkpShapePhantom : hkpPhantom, IEquatable<hkpShapePhantom?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkMotionState m_motionState { set; get; } = new();

        public override uint Signature { get; internal set; } = 0xcb22fbcd;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_motionState.Read(des, br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            m_motionState.Write(s, bw);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_motionState = xd.ReadClass<hkMotionState>(xe, nameof(m_motionState));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClass<hkMotionState>(xe, nameof(m_motionState), m_motionState);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpShapePhantom);
        }

        public bool Equals(hkpShapePhantom? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

