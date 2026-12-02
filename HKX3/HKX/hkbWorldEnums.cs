using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbWorldEnums Signature: 0x25640b46 size: 1 flags: FLAGS_NONE


    public partial class hkbWorldEnums : IHavokObject, IEquatable<hkbWorldEnums?>
    {
        [HavokValueMember]
        private readonly FixedArray<byte> unk0 = new(1);

        public virtual uint Signature { get; internal set; } = 0x25640b46;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            br.ReadBytes(unk0.Storage);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteBytes(unk0.Storage);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            xd.ReadHexBytes(xe, nameof(unk0), unk0.Storage);
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteHexBytes(xe, nameof(unk0), unk0.Storage, fixedLength: 1);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbWorldEnums);
        }

        public bool Equals(hkbWorldEnums? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

