using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace HKX3
{
    // hkpCachingShapePhantom Signature: 0xcf227f58 size: 448 flags: FLAGS_NONE

    // m_collisionDetails m_class:  Type.TYPE_ARRAY Type.TYPE_VOID arrSize: 0 offset: 416 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_orderDirty m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 432 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkpCachingShapePhantom : hkpShapePhantom, IEquatable<hkpCachingShapePhantom?>
    {
        private IList<object> m_collisionDetails { set; get; } = Array.Empty<object>();
        [field: HavokValueMember]
        private bool m_orderDirty { set; get; }

        public override uint Signature { get; internal set; } = 0xcf227f58;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            des.ReadEmptyArray(br);
            m_orderDirty = br.ReadBoolean();
            br.Position += 15;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteVoidArray(bw);
            bw.WriteBoolean(m_orderDirty);
            bw.Position += 15;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            xd.ReadEmptyArray(xe, nameof(m_collisionDetails));
            m_orderDirty = xd.ReadBoolean(xe, nameof(m_orderDirty));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteEmptyArray(xe, nameof(m_collisionDetails));
            xs.WriteBoolean(xe, nameof(m_orderDirty), m_orderDirty);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpCachingShapePhantom);
        }

        public bool Equals(hkpCachingShapePhantom? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

