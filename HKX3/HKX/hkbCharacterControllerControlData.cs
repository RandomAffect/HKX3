using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkbCharacterControllerControlData Signature: 0x5b6c03d9 size: 32 flags: FLAGS_NONE

    // m_desiredVelocity m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_verticalGain m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_horizontalCatchUpGain m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 20 flags: FLAGS_NONE enum: 
    // m_maxVerticalSeparation m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_maxHorizontalSeparation m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 28 flags: FLAGS_NONE enum: 
    internal partial class hkbCharacterControllerControlData : IHavokObject, IEquatable<hkbCharacterControllerControlData?>
    {
        [field: HavokValueMember]
        public Vector4 m_desiredVelocity { set; get; }
        [field: HavokValueMember]
        public float m_verticalGain { set; get; }
        [field: HavokValueMember]
        public float m_horizontalCatchUpGain { set; get; }
        [field: HavokValueMember]
        public float m_maxVerticalSeparation { set; get; }
        [field: HavokValueMember]
        public float m_maxHorizontalSeparation { set; get; }

        public virtual uint Signature { get; internal set; } = 0x5b6c03d9;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_desiredVelocity = br.ReadVector4();
            m_verticalGain = br.ReadSingle();
            m_horizontalCatchUpGain = br.ReadSingle();
            m_maxVerticalSeparation = br.ReadSingle();
            m_maxHorizontalSeparation = br.ReadSingle();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteVector4(m_desiredVelocity);
            bw.WriteSingle(m_verticalGain);
            bw.WriteSingle(m_horizontalCatchUpGain);
            bw.WriteSingle(m_maxVerticalSeparation);
            bw.WriteSingle(m_maxHorizontalSeparation);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_desiredVelocity = xd.ReadVector4(xe, nameof(m_desiredVelocity));
            m_verticalGain = xd.ReadSingle(xe, nameof(m_verticalGain));
            m_horizontalCatchUpGain = xd.ReadSingle(xe, nameof(m_horizontalCatchUpGain));
            m_maxVerticalSeparation = xd.ReadSingle(xe, nameof(m_maxVerticalSeparation));
            m_maxHorizontalSeparation = xd.ReadSingle(xe, nameof(m_maxHorizontalSeparation));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteVector4(xe, nameof(m_desiredVelocity), m_desiredVelocity);
            xs.WriteFloat(xe, nameof(m_verticalGain), m_verticalGain);
            xs.WriteFloat(xe, nameof(m_horizontalCatchUpGain), m_horizontalCatchUpGain);
            xs.WriteFloat(xe, nameof(m_maxVerticalSeparation), m_maxVerticalSeparation);
            xs.WriteFloat(xe, nameof(m_maxHorizontalSeparation), m_maxHorizontalSeparation);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbCharacterControllerControlData);
        }

        public bool Equals(hkbCharacterControllerControlData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

