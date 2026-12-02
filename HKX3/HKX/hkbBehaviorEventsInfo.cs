using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkbBehaviorEventsInfo Signature: 0x66840004 size: 48 flags: FLAGS_NONE

    // m_characterId m_class:  Type.TYPE_UINT64 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_externalEventIds m_class:  Type.TYPE_ARRAY Type.TYPE_INT16 arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_padding m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 40 flags: FLAGS_NONE enum: 
    public partial class hkbBehaviorEventsInfo : hkReferencedObject, IEquatable<hkbBehaviorEventsInfo?>
    {
        [field: HavokValueMember]
        public ulong m_characterId { set; get; }
        [field: HavokValueMember]
        public IList<short> m_externalEventIds { set; get; } = Array.Empty<short>();
        [field: HavokValueMember]
        private int m_padding { set; get; }

        public override uint Signature { get; internal set; } = 0x66840004;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_characterId = br.ReadUInt64();
            m_externalEventIds = des.ReadInt16Array(br);
            m_padding = br.ReadInt32();
            br.Position += 4;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteUInt64(m_characterId);
            s.WriteInt16Array(bw, m_externalEventIds);
            bw.WriteInt32(m_padding);
            bw.Position += 4;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_characterId = xd.ReadUInt64(xe, nameof(m_characterId));
            m_externalEventIds = xd.ReadInt16Array(xe, nameof(m_externalEventIds));
            m_padding = xd.ReadInt32(xe, nameof(m_padding));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_characterId), m_characterId);
            xs.WriteNumberArray(xe, nameof(m_externalEventIds), m_externalEventIds);
            xs.WriteNumber(xe, nameof(m_padding), m_padding);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbBehaviorEventsInfo);
        }

        public bool Equals(hkbBehaviorEventsInfo? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

