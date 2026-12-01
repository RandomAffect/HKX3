using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpCollidableCollidableFilter Signature: 0xe0708a00 size: 8 flags: FLAGS_NONE


    public partial class hkpCollidableCollidableFilter : IHavokObject, IEquatable<hkpCollidableCollidableFilter?>
    {
        [HavokValueMember]
        private readonly FixedArray<byte> unk0 = new(8);

        public virtual uint Signature { set; get; } = 0xe0708a00;

        public virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            unk0.CopyFrom(br.ReadBytes(8), nameof(unk0));
        }

        public virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteBytes(unk0.Storage);
        }

        public virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            unk0.CopyFrom(xd.ReadHexBytes(xe, nameof(unk0), 8), nameof(unk0));
        }

        public virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteHexBytes(xe, nameof(unk0), unk0.Storage, fixedLength: 8);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpCollidableCollidableFilter);
        }

        public bool Equals(hkpCollidableCollidableFilter? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

