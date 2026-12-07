using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpTriggerVolumeEventInfo Signature: 0xeb60f431 size: 24 flags: FLAGS_NONE

    // m_sortValue m_class:  Type.TYPE_UINT64 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_body m_class: hkpRigidBody Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_operation m_class:  Type.TYPE_ENUM Type.TYPE_INT32 arrSize: 0 offset: 16 flags: FLAGS_NONE enum: Operation
    internal partial class hkpTriggerVolumeEventInfo : IHavokObject, IEquatable<hkpTriggerVolumeEventInfo?>
    {
        [field: HavokValueMember]
        public ulong m_sortValue { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpRigidBody? m_body { set; get; }
        [field: HavokValueMember]
        public int m_operation { set; get; }

        public virtual uint Signature { get; internal set; } = 0xeb60f431;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_sortValue = br.ReadUInt64();
            m_body = des.ReadClassPointer<hkpRigidBody>(br);
            m_operation = br.ReadInt32();
            br.Position += 4;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteUInt64(m_sortValue);
            s.WriteClassPointer(bw, m_body);
            bw.WriteInt32(m_operation);
            bw.Position += 4;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_sortValue = xd.ReadUInt64(xe, nameof(m_sortValue));
            m_body = xd.ReadClassPointer<hkpRigidBody>(xe, nameof(m_body));
            m_operation = xd.ReadFlag<Operation, int>(xe, nameof(m_operation));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_sortValue), m_sortValue);
            xs.WriteClassPointer(xe, nameof(m_body), m_body);
            xs.WriteEnum<Operation, int>(xe, nameof(m_operation), m_operation);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpTriggerVolumeEventInfo);
        }

        public bool Equals(hkpTriggerVolumeEventInfo? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

