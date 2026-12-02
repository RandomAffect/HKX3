using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkbEventsFromRangeModifierInternalState Signature: 0xcc47b48d size: 32 flags: FLAGS_NONE

    // m_wasActiveInPreviousFrame m_class:  Type.TYPE_ARRAY Type.TYPE_BOOL arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkbEventsFromRangeModifierInternalState : hkReferencedObject, IEquatable<hkbEventsFromRangeModifierInternalState?>
    {
        [field: HavokValueMember]
        public IList<bool> m_wasActiveInPreviousFrame { set; get; } = Array.Empty<bool>();

        public override uint Signature { get; internal set; } = 0xcc47b48d;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_wasActiveInPreviousFrame = des.ReadBooleanArray(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteBooleanArray(bw, m_wasActiveInPreviousFrame);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_wasActiveInPreviousFrame = xd.ReadBooleanArray(xe, nameof(m_wasActiveInPreviousFrame));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteBooleanArray(xe, nameof(m_wasActiveInPreviousFrame), m_wasActiveInPreviousFrame);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbEventsFromRangeModifierInternalState);
        }

        public bool Equals(hkbEventsFromRangeModifierInternalState? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

