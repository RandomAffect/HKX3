using System;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpSimpleContactConstraintDataInfo Signature: 0xb59d1734 size: 32 flags: FLAGS_NONE

    // m_flags m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 0 flags: ALIGN_16|FLAGS_NONE enum: 
    // m_index m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 2 flags: FLAGS_NONE enum: 
    // m_internalData0 m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    // m_rollingFrictionMultiplier m_class:  Type.TYPE_HALF Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_internalData1 m_class:  Type.TYPE_HALF Type.TYPE_VOID arrSize: 0 offset: 10 flags: FLAGS_NONE enum: 
    // m_data m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 5 offset: 12 flags: FLAGS_NONE enum: 
    public partial class hkpSimpleContactConstraintDataInfo : IHavokObject, IEquatable<hkpSimpleContactConstraintDataInfo?>
    {
        [field: HavokValueMember]
        public ushort m_flags { set; get; }
        [field: HavokValueMember]
        public ushort m_index { set; get; }
        [field: HavokValueMember]
        public float m_internalData0 { set; get; }
        [field: HavokValueMember]
        public Half m_rollingFrictionMultiplier { set; get; }
        [field: HavokValueMember]
        public Half m_internalData1 { set; get; }
        [field: HavokValueMember]
        public FixedArray<uint> m_data { get; } = new(5);

        public virtual uint Signature { get; internal set; } = 0xb59d1734;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_flags = br.ReadUInt16();
            m_index = br.ReadUInt16();
            m_internalData0 = br.ReadSingle();
            m_rollingFrictionMultiplier = br.ReadHalf();
            m_internalData1 = br.ReadHalf();
            des.ReadUInt32CStyleArray(br, m_data.Storage);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteUInt16(m_flags);
            bw.WriteUInt16(m_index);
            bw.WriteSingle(m_internalData0);
            bw.WriteHalf(m_rollingFrictionMultiplier);
            bw.WriteHalf(m_internalData1);
            s.WriteUInt32CStyleArray(bw, m_data.Storage);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_flags = xd.ReadUInt16(xe, nameof(m_flags));
            m_index = xd.ReadUInt16(xe, nameof(m_index));
            m_internalData0 = xd.ReadSingle(xe, nameof(m_internalData0));
            m_rollingFrictionMultiplier = xd.ReadHalf(xe, nameof(m_rollingFrictionMultiplier));
            m_internalData1 = xd.ReadHalf(xe, nameof(m_internalData1));
            xd.ReadUInt32CStyleArray(xe, nameof(m_data), m_data.Storage);
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_flags), m_flags);
            xs.WriteNumber(xe, nameof(m_index), m_index);
            xs.WriteFloat(xe, nameof(m_internalData0), m_internalData0);
            xs.WriteFloat(xe, nameof(m_rollingFrictionMultiplier), m_rollingFrictionMultiplier);
            xs.WriteFloat(xe, nameof(m_internalData1), m_internalData1);
            xs.WriteNumberArray(xe, nameof(m_data), m_data.Storage, fixedLength: 5);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpSimpleContactConstraintDataInfo);
        }

        public bool Equals(hkpSimpleContactConstraintDataInfo? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

