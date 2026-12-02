using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpCollidable Signature: 0x9a0e42a5 size: 112 flags: FLAGS_NONE

    // m_ownerOffset m_class:  Type.TYPE_INT8 Type.TYPE_VOID arrSize: 0 offset: 32 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_forceCollideOntoPpu m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 33 flags: FLAGS_NONE enum: 
    // m_shapeSizeOnSpu m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 34 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_broadPhaseHandle m_class: hkpTypedBroadPhaseHandle Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 36 flags: FLAGS_NONE enum: 
    // m_boundingVolumeData m_class: hkpCollidableBoundingVolumeData Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 48 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_allowedPenetrationDepth m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 104 flags: FLAGS_NONE enum: 
    public partial class hkpCollidable : hkpCdBody, IEquatable<hkpCollidable?>
    {
        [field: HavokValueMember]
        private sbyte m_ownerOffset { set; get; }
        [field: HavokValueMember]
        public byte m_forceCollideOntoPpu { set; get; }
        [field: HavokValueMember]
        private ushort m_shapeSizeOnSpu { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpTypedBroadPhaseHandle m_broadPhaseHandle { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        private hkpCollidableBoundingVolumeData m_boundingVolumeData { set; get; } = new();
        [field: HavokValueMember]
        public float m_allowedPenetrationDepth { set; get; }

        public override uint Signature { get; internal set; } = 0x9a0e42a5;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_ownerOffset = br.ReadSByte();
            m_forceCollideOntoPpu = br.ReadByte();
            m_shapeSizeOnSpu = br.ReadUInt16();
            m_broadPhaseHandle.Read(des, br);
            m_boundingVolumeData.Read(des, br);
            m_allowedPenetrationDepth = br.ReadSingle();
            br.Position += 4;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteSByte(m_ownerOffset);
            bw.WriteByte(m_forceCollideOntoPpu);
            bw.WriteUInt16(m_shapeSizeOnSpu);
            m_broadPhaseHandle.Write(s, bw);
            m_boundingVolumeData.Write(s, bw);
            bw.WriteSingle(m_allowedPenetrationDepth);
            bw.Position += 4;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_ownerOffset = xd.ReadSByte(xe, nameof(m_ownerOffset));
            m_forceCollideOntoPpu = xd.ReadByte(xe, nameof(m_forceCollideOntoPpu));
            m_shapeSizeOnSpu = xd.ReadUInt16(xe, nameof(m_shapeSizeOnSpu));
            m_broadPhaseHandle = xd.ReadClass<hkpTypedBroadPhaseHandle>(xe, nameof(m_broadPhaseHandle));
            m_boundingVolumeData = xd.ReadClass<hkpCollidableBoundingVolumeData>(xe, nameof(m_boundingVolumeData));
            m_allowedPenetrationDepth = xd.ReadSingle(xe, nameof(m_allowedPenetrationDepth));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_ownerOffset), m_ownerOffset);
            xs.WriteNumber(xe, nameof(m_forceCollideOntoPpu), m_forceCollideOntoPpu);
            xs.WriteNumber(xe, nameof(m_shapeSizeOnSpu), m_shapeSizeOnSpu);
            xs.WriteClass<hkpTypedBroadPhaseHandle>(xe, nameof(m_broadPhaseHandle), m_broadPhaseHandle);
            xs.WriteClass(xe, nameof(m_boundingVolumeData), m_boundingVolumeData);
            xs.WriteFloat(xe, nameof(m_allowedPenetrationDepth), m_allowedPenetrationDepth);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpCollidable);
        }

        public bool Equals(hkpCollidable? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

