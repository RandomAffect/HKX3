using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace HKX3
{
    // hkpLinkedCollidable Signature: 0xe1a81497 size: 128 flags: FLAGS_NONE

    // m_collisionEntries m_class:  Type.TYPE_ARRAY Type.TYPE_VOID arrSize: 0 offset: 112 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkpLinkedCollidable : hkpCollidable, IEquatable<hkpLinkedCollidable?>
    {
        private IList<object> m_collisionEntries { set; get; } = Array.Empty<object>();

        public override uint Signature { get; internal set; } = 0xe1a81497;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            des.ReadEmptyArray(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteVoidArray(bw);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            xd.ReadEmptyArray(xe, nameof(m_collisionEntries));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteEmptyArray(xe, nameof(m_collisionEntries));
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpLinkedCollidable);
        }

        public bool Equals(hkpLinkedCollidable? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

