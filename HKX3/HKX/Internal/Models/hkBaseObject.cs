using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkBaseObject Signature: 0xe0708a00 size: 8 flags: FLAGS_NONE



    internal partial class hkBaseObject : IHavokObject, IEquatable<hkBaseObject?>
    {
        public virtual uint Signature { get; internal set; } = 0xe0708a00;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            br.PreservePadding(br.Position + (br.USizeLong ? sizeof(ulong) : sizeof(uint)));
            br.ReadUSize();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteUnusedUSize();
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {

        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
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

