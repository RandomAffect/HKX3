using System;
using System.Xml.Linq;

namespace HKX2
{
    // hkpCollidableCollidableFilter Signatire: 0xe0708a00 size: 8 flags: FLAGS_NONE


    public partial class hkpCollidableCollidableFilter : IHavokObject, IEquatable<hkpCollidableCollidableFilter?>
    {
        private byte[] unk0 = new byte[8];

        public virtual uint Signature { set; get; } = 0xe0708a00;

        public virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            unk0 = br.ReadBytes(8);
        }

        public virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteBytes(unk0);
        }

        public virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            unk0 = xd.ReadHexBytes(xe, nameof(unk0), 8);
        }

        public virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteHexBytes(xe, nameof(unk0), unk0);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpCollidableCollidableFilter);
        }

        public bool Equals(hkpCollidableCollidableFilter? other)
        {
            return other is not null &&
                   Signature == other.Signature; ;
        }

        public override int GetHashCode()
        {
            var hashcode = new HashCode();

            hashcode.Add(Signature);
            return hashcode.ToHashCode();
        }
    }
}

