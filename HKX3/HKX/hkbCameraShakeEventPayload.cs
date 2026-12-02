using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbCameraShakeEventPayload Signature: 0x64136982 size: 24 flags: FLAGS_NONE

    // m_amplitude m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_halfLife m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 20 flags: FLAGS_NONE enum: 
    public partial class hkbCameraShakeEventPayload : hkbEventPayload, IEquatable<hkbCameraShakeEventPayload?>
    {
        [field: HavokValueMember]
        public float m_amplitude { set; get; }
        [field: HavokValueMember]
        public float m_halfLife { set; get; }

        public override uint Signature { get; internal set; } = 0x64136982;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_amplitude = br.ReadSingle();
            m_halfLife = br.ReadSingle();
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteSingle(m_amplitude);
            bw.WriteSingle(m_halfLife);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_amplitude = xd.ReadSingle(xe, nameof(m_amplitude));
            m_halfLife = xd.ReadSingle(xe, nameof(m_halfLife));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteFloat(xe, nameof(m_amplitude), m_amplitude);
            xs.WriteFloat(xe, nameof(m_halfLife), m_halfLife);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbCameraShakeEventPayload);
        }

        public bool Equals(hkbCameraShakeEventPayload? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

