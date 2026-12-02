using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace HKX3
{
    // hkpPhantom Signature: 0x9b7e6f86 size: 240 flags: FLAGS_NONE

    // m_overlapListeners m_class:  Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 208 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_phantomListeners m_class:  Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 224 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkpPhantom : hkpWorldObject, IEquatable<hkpPhantom?>
    {
        private IList<object> m_overlapListeners { set; get; } = Array.Empty<object>();
        private IList<object> m_phantomListeners { set; get; } = Array.Empty<object>();

        public override uint Signature { get; internal set; } = 0x9b7e6f86;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            des.ReadEmptyArray(br);
            des.ReadEmptyArray(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteVoidArray(bw);
            s.WriteVoidArray(bw);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            xd.ReadEmptyArray(xe, nameof(m_overlapListeners));
            xd.ReadEmptyArray(xe, nameof(m_phantomListeners));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteEmptyArray(xe, nameof(m_overlapListeners));
            xs.WriteEmptyArray(xe, nameof(m_phantomListeners));
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpPhantom);
        }

        public bool Equals(hkpPhantom? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

