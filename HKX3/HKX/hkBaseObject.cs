using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkBaseObject Signature: 0xe0708a00 size: 8 flags: FLAGS_NONE



    public partial class hkBaseObject : IHavokObject, IEquatable<hkBaseObject?>
    {
        public virtual uint Signature { set; get; } = 0xe0708a00;

        public virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            br.PreservePadding(br.Position + (br.USizeLong ? sizeof(ulong) : sizeof(uint)));
            br.ReadUSize();
        }

        public virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteUnusedUSize();
        }

        public virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {

        }

        public virtual void WriteXML(XMLSerializer xs, XElement xe)
        {

        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkBaseObject);
        }

        public bool Equals(hkBaseObject? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

