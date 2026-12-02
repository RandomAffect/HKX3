using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkaKeyFrameHierarchyUtility Signature: 0x7bd5c66f size: 1 flags: FLAGS_NONE


    public partial class hkaKeyFrameHierarchyUtility : IHavokObject, IEquatable<hkaKeyFrameHierarchyUtility?>
    {
        [HavokValueMember]
        private readonly FixedArray<byte> unk0 = new(1);

        public virtual uint Signature { get; internal set; } = 0x7bd5c66f;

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

