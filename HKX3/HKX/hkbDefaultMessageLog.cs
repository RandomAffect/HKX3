using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbDefaultMessageLog Signature: 0x7bd5c66f size: 1 flags: FLAGS_NONE


    public partial class hkbDefaultMessageLog : IHavokObject, IEquatable<hkbDefaultMessageLog?>
    {
        [HavokValueMember]
        private readonly FixedArray<byte> unk0 = new(1);

        public virtual uint Signature { set; get; } = 0x7bd5c66f;

        public virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            unk0.CopyFrom(br.ReadBytes(1), nameof(unk0));
        }

        public virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteBytes(unk0.Storage);
        }

        public virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            unk0.CopyFrom(xd.ReadHexBytes(xe, nameof(unk0), 1), nameof(unk0));
        }

        public virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteHexBytes(xe, nameof(unk0), unk0.Storage, fixedLength: 1);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbDefaultMessageLog);
        }

        public bool Equals(hkbDefaultMessageLog? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

