using System;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpSetupStabilizationAtom Signature: 0xf05d137e size: 16 flags: FLAGS_NONE

    // m_enabled m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 2 flags: FLAGS_NONE enum: 
    // m_maxAngle m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    // m_padding m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 8 offset: 8 flags: FLAGS_NONE enum: 
    public partial class hkpSetupStabilizationAtom : hkpConstraintAtom, IEquatable<hkpSetupStabilizationAtom?>
    {
        [field: HavokValueMember]
        public bool m_enabled { set; get; }
        [field: HavokValueMember]
        public float m_maxAngle { set; get; }
        [field: HavokValueMember]
        private FixedArray<byte> m_padding { get; } = new(8);

        public override uint Signature { get; internal set; } = 0xf05d137e;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_enabled = br.ReadBoolean();
            br.Position += 1;
            m_maxAngle = br.ReadSingle();
            des.ReadByteCStyleArray(br, m_padding.Storage);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteBoolean(m_enabled);
            bw.Position += 1;
            bw.WriteSingle(m_maxAngle);
            s.WriteByteCStyleArray(bw, m_padding.Storage);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_enabled = xd.ReadBoolean(xe, nameof(m_enabled));
            m_maxAngle = xd.ReadSingle(xe, nameof(m_maxAngle));
            xd.ReadByteCStyleArray(xe, nameof(m_padding), m_padding.Storage);
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteBoolean(xe, nameof(m_enabled), m_enabled);
            xs.WriteFloat(xe, nameof(m_maxAngle), m_maxAngle);
            xs.WriteNumberArray(xe, nameof(m_padding), m_padding.Storage, fixedLength: 8);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpSetupStabilizationAtom);
        }

        public bool Equals(hkpSetupStabilizationAtom? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

