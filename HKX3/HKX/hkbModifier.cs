using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbModifier Signature: 0x96ec5ced size: 80 flags: FLAGS_NONE

    // m_enable m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 72 flags: FLAGS_NONE enum: 
    // m_padModifier m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 3 offset: 73 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkbModifier : hkbNode, IEquatable<hkbModifier?>
    {
        [field: HavokValueMember]
        public bool m_enable { set; get; }
        [field: HavokValueMember]
        public FixedArray<bool> m_padModifier { get; } = new(3);

        public override uint Signature { set; get; } = 0x96ec5ced;

        public override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_enable = br.ReadBoolean();
            m_padModifier.CopyFrom(des.ReadBooleanCStyleArray(br, 3), nameof(m_padModifier));
            br.Position += 4;
        }

        public override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteBoolean(m_enable);
            s.WriteBooleanCStyleArray(bw, m_padModifier.Storage);
            bw.Position += 4;
        }

        public override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_enable = xd.ReadBoolean(xe, nameof(m_enable));
            m_padModifier.CopyFrom(xd.ReadBooleanCStyleArray(xe, nameof(m_padModifier), 3, allowOmitted: true), nameof(m_padModifier));
        }

        public override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteBoolean(xe, nameof(m_enable), m_enable);
            xs.WriteBooleanArray(xe, nameof(m_padModifier), m_padModifier.Storage, fixedLength: 3);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbModifier);
        }

        public bool Equals(hkbModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

