using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkaKeyFrameHierarchyUtility Signature: 0x7bd5c66f size: 1 flags: FLAGS_NONE


    public partial class hkaKeyFrameHierarchyUtility : IHavokObject, IEquatable<hkaKeyFrameHierarchyUtility?>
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
            return Equals(obj as hkaKeyFrameHierarchyUtility);
        }

        public bool Equals(hkaKeyFrameHierarchyUtility? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

