using System;
using System.Xml.Linq;

namespace HKX2
{
    // hkbBlendCurveUtils Signatire: 0x23041af0 size: 1 flags: FLAGS_NONE


    public partial class hkbBlendCurveUtils : IHavokObject, IEquatable<hkbBlendCurveUtils?>
    {
        private byte[] unk0 = new byte[1];

        public virtual uint Signature { set; get; } = 0x23041af0;

        public virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            unk0 = br.ReadBytes(1);
        }

        public virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteBytes(unk0);
        }

        public virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            unk0 = xd.ReadHexBytes(xe, nameof(unk0), 1);
        }

        public virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteHexBytes(xe, nameof(unk0), unk0);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbBlendCurveUtils);
        }

        public bool Equals(hkbBlendCurveUtils? other)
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

