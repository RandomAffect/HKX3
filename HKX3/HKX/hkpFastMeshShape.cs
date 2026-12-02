using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpFastMeshShape Signature: 0x3d3da311 size: 128 flags: FLAGS_NONE


    public partial class hkpFastMeshShape : hkpMeshShape, IEquatable<hkpFastMeshShape?>
    {


        public override uint Signature { get; internal set; } = 0x3d3da311;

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
            return Equals(obj as hkpFastMeshShape);
        }

        public bool Equals(hkpFastMeshShape? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

