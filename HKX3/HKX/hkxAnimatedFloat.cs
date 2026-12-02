using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkxAnimatedFloat Signature: 0xce8b2fbd size: 40 flags: FLAGS_NONE

    // m_floats m_class:  Type.TYPE_ARRAY Type.TYPE_REAL arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_hint m_class:  Type.TYPE_ENUM Type.TYPE_UINT8 arrSize: 0 offset: 32 flags: FLAGS_NONE enum: Hint
    public partial class hkxAnimatedFloat : hkReferencedObject, IEquatable<hkxAnimatedFloat?>
    {
        [field: HavokValueMember]
        public IList<float> m_floats { set; get; } = Array.Empty<float>();
        [field: HavokValueMember]
        public byte m_hint { set; get; }

        public override uint Signature { get; internal set; } = 0xce8b2fbd;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_floats = des.ReadSingleArray(br);
            m_hint = br.ReadByte();
            br.Position += 7;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteSingleArray(bw, m_floats);
            bw.WriteByte(m_hint);
            bw.Position += 7;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_floats = xd.ReadSingleArray(xe, nameof(m_floats));
            m_hint = xd.ReadFlag<Hint, byte>(xe, nameof(m_hint));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteFloatArray(xe, nameof(m_floats), m_floats);
            xs.WriteEnum<Hint, byte>(xe, nameof(m_hint), m_hint);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkxAnimatedFloat);
        }

        public bool Equals(hkxAnimatedFloat? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

