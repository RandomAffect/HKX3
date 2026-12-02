using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpRigidBody Signature: 0x75f8d805 size: 720 flags: FLAGS_NONE


    public partial class hkpRigidBody : hkpEntity, IEquatable<hkpRigidBody?>
    {


        public override uint Signature { get; internal set; } = 0x75f8d805;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpRigidBody);
        }

        public bool Equals(hkpRigidBody? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

