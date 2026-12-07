using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpMaterial Signature: 0x33be6570 size: 12 flags: FLAGS_NONE

    // m_responseType m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 0 flags: FLAGS_NONE enum: ResponseType
    // m_rollingFrictionMultiplier m_class:  Type.TYPE_HALF Type.TYPE_VOID arrSize: 0 offset: 2 flags: FLAGS_NONE enum: 
    // m_friction m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    // m_restitution m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    internal partial class hkpMaterial : IHavokObject, IEquatable<hkpMaterial?>
    {
        [field: HavokValueMember]
        public sbyte m_responseType { set; get; }
        [field: HavokValueMember]
        public Half m_rollingFrictionMultiplier { set; get; }
        [field: HavokValueMember]
        public float m_friction { set; get; }
        [field: HavokValueMember]
        public float m_restitution { set; get; }

        public virtual uint Signature { get; internal set; } = 0x33be6570;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_responseType = br.ReadSByte();
            br.Position += 1;
            m_rollingFrictionMultiplier = br.ReadHalf();
            m_friction = br.ReadSingle();
            m_restitution = br.ReadSingle();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteSByte(m_responseType);
            bw.Position += 1;
            bw.WriteHalf(m_rollingFrictionMultiplier);
            bw.WriteSingle(m_friction);
            bw.WriteSingle(m_restitution);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_responseType = xd.ReadFlag<ResponseType, sbyte>(xe, nameof(m_responseType));
            m_rollingFrictionMultiplier = xd.ReadHalf(xe, nameof(m_rollingFrictionMultiplier));
            m_friction = xd.ReadSingle(xe, nameof(m_friction));
            m_restitution = xd.ReadSingle(xe, nameof(m_restitution));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteEnum<ResponseType, sbyte>(xe, nameof(m_responseType), m_responseType);
            xs.WriteFloat(xe, nameof(m_rollingFrictionMultiplier), m_rollingFrictionMultiplier);
            xs.WriteFloat(xe, nameof(m_friction), m_friction);
            xs.WriteFloat(xe, nameof(m_restitution), m_restitution);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpMaterial);
        }

        public bool Equals(hkpMaterial? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

