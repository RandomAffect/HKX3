using System;
using System.Xml.Linq;

namespace HKX2
{
    // hkpFastMeshShape Signatire: 0x3d3da311 size: 128 flags: FLAGS_NONE


    public partial class hkpFastMeshShape : hkpMeshShape, IEquatable<hkpFastMeshShape?>
    {


        public override uint Signature { set; get; } = 0x3d3da311;

        public override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
        }

        public override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
        }

        public override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
        }

        public override void WriteXML(XMLSerializer xs, XElement xe)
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

