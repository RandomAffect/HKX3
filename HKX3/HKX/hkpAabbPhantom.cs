using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace HKX3
{
    // hkpAabbPhantom Signature: 0x2c5189dd size: 304 flags: FLAGS_NONE

    // m_aabb m_class: hkAabb Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 240 flags: FLAGS_NONE enum: 
    // m_overlappingCollidables m_class:  Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 272 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_orderDirty m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 288 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkpAabbPhantom : hkpPhantom, IEquatable<hkpAabbPhantom?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkAabb m_aabb { set; get; } = new();
        private IList<object> m_overlappingCollidables { set; get; } = Array.Empty<object>();
        [field: HavokValueMember]
        private bool m_orderDirty { set; get; }

        public override uint Signature { get; internal set; } = 0x2c5189dd;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_aabb.Read(des, br);
            des.ReadEmptyArray(br);
            m_orderDirty = br.ReadBoolean();
            br.Position += 15;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            m_aabb.Write(s, bw);
            s.WriteVoidArray(bw);
            bw.WriteBoolean(m_orderDirty);
            bw.Position += 15;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_aabb = xd.ReadClass<hkAabb>(xe, nameof(m_aabb));
            xd.ReadEmptyArray(xe, nameof(m_overlappingCollidables));
            m_orderDirty = xd.ReadBoolean(xe, nameof(m_orderDirty));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClass<hkAabb>(xe, nameof(m_aabb), m_aabb);
            xs.WriteEmptyArray(xe, nameof(m_overlappingCollidables));
            xs.WriteBoolean(xe, nameof(m_orderDirty), m_orderDirty);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpAabbPhantom);
        }

        public bool Equals(hkpAabbPhantom? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

