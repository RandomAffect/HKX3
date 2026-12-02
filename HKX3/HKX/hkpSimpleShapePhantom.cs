using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace HKX3
{
    // hkpSimpleShapePhantom Signature: 0x32a2a8a8 size: 448 flags: FLAGS_NONE

    // m_collisionDetails m_class: hkpSimpleShapePhantomCollisionDetail Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 416 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_orderDirty m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 432 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkpSimpleShapePhantom : hkpShapePhantom, IEquatable<hkpSimpleShapePhantom?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        private IList<hkpSimpleShapePhantomCollisionDetail> m_collisionDetails { set; get; } = Array.Empty<hkpSimpleShapePhantomCollisionDetail>();
        [field: HavokValueMember]
        private bool m_orderDirty { set; get; }

        public override uint Signature { get; internal set; } = 0x32a2a8a8;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_collisionDetails = des.ReadClassArray<hkpSimpleShapePhantomCollisionDetail>(br);
            m_orderDirty = br.ReadBoolean();
            br.Position += 15;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassArray(bw, m_collisionDetails, nameof(m_collisionDetails));
            bw.WriteBoolean(m_orderDirty);
            bw.Position += 15;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_collisionDetails = xd.ReadClassArray<hkpSimpleShapePhantomCollisionDetail>(xe, nameof(m_collisionDetails));
            m_orderDirty = xd.ReadBoolean(xe, nameof(m_orderDirty));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassArray(xe, nameof(m_collisionDetails), m_collisionDetails);
            xs.WriteBoolean(xe, nameof(m_orderDirty), m_orderDirty);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpSimpleShapePhantom);
        }

        public bool Equals(hkpSimpleShapePhantom? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

