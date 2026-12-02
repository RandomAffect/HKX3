using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbReferencePoseGenerator Signature: 0x26a5675a size: 80 flags: FLAGS_NONE

    // m_skeleton m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 72 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkbReferencePoseGenerator : hkbGenerator, IEquatable<hkbReferencePoseGenerator?>
    {
        private object? m_skeleton { set; get; }

        public override uint Signature { get; internal set; } = 0x26a5675a;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            des.ReadEmptyPointer(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteVoidPointer(bw);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            xd.ReadEmptyPointer(xe, nameof(m_skeleton));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteEmptyPointer(xe, nameof(m_skeleton));
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbReferencePoseGenerator);
        }

        public bool Equals(hkbReferencePoseGenerator? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

