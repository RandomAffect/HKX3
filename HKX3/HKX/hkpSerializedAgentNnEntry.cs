using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpSerializedAgentNnEntry Signature: 0x49ec7de3 size: 368 flags: FLAGS_NONE

    // m_bodyA m_class: hkpEntity Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_bodyB m_class: hkpEntity Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_bodyAId m_class:  Type.TYPE_ULONG Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_bodyBId m_class:  Type.TYPE_ULONG Type.TYPE_VOID arrSize: 0 offset: 40 flags: FLAGS_NONE enum: 
    // m_useEntityIds m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    // m_agentType m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 49 flags: FLAGS_NONE enum: SerializedAgentType
    // m_atom m_class: hkpSimpleContactConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 64 flags: FLAGS_NONE enum: 
    // m_propertiesStream m_class:  Type.TYPE_ARRAY Type.TYPE_UINT8 arrSize: 0 offset: 112 flags: FLAGS_NONE enum: 
    // m_contactPoints m_class: hkContactPoint Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 128 flags: FLAGS_NONE enum: 
    // m_cpIdMgr m_class:  Type.TYPE_ARRAY Type.TYPE_UINT8 arrSize: 0 offset: 144 flags: FLAGS_NONE enum: 
    // m_nnEntryData m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 160 offset: 160 flags: FLAGS_NONE enum: 
    // m_trackInfo m_class: hkpSerializedTrack1nInfo Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 320 flags: FLAGS_NONE enum: 
    // m_endianCheckBuffer m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 4 offset: 352 flags: FLAGS_NONE enum: 
    // m_version m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 356 flags: FLAGS_NONE enum: 
    public partial class hkpSerializedAgentNnEntry : hkReferencedObject, IEquatable<hkpSerializedAgentNnEntry?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpEntity? m_bodyA { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpEntity? m_bodyB { set; get; }
        [field: HavokValueMember]
        public ulong m_bodyAId { set; get; }
        [field: HavokValueMember]
        public ulong m_bodyBId { set; get; }
        [field: HavokValueMember]
        public bool m_useEntityIds { set; get; }
        [field: HavokValueMember]
        public sbyte m_agentType { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpSimpleContactConstraintAtom m_atom { set; get; } = new();
        [field: HavokValueMember]
        public IList<byte> m_propertiesStream { set; get; } = Array.Empty<byte>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkContactPoint> m_contactPoints { set; get; } = Array.Empty<hkContactPoint>();
        [field: HavokValueMember]
        public IList<byte> m_cpIdMgr { set; get; } = Array.Empty<byte>();
        [field: HavokValueMember]
        public FixedArray<byte> m_nnEntryData { get; } = new(160);
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpSerializedTrack1nInfo m_trackInfo { set; get; } = new();
        [field: HavokValueMember]
        public FixedArray<byte> m_endianCheckBuffer { get; } = new(4);
        [field: HavokValueMember]
        public uint m_version { set; get; }

        public override uint Signature { set; get; } = 0x49ec7de3;

        public override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_bodyA = des.ReadClassPointer<hkpEntity>(br);
            m_bodyB = des.ReadClassPointer<hkpEntity>(br);
            m_bodyAId = br.ReadUInt64();
            m_bodyBId = br.ReadUInt64();
            m_useEntityIds = br.ReadBoolean();
            m_agentType = br.ReadSByte();
            br.Position += 14;
            m_atom.Read(des, br);
            m_propertiesStream = des.ReadByteArray(br);
            m_contactPoints = des.ReadClassArray<hkContactPoint>(br);
            m_cpIdMgr = des.ReadByteArray(br);
            m_nnEntryData.CopyFrom(des.ReadByteCStyleArray(br, 160), nameof(m_nnEntryData));
            m_trackInfo.Read(des, br);
            m_endianCheckBuffer.CopyFrom(des.ReadByteCStyleArray(br, 4), nameof(m_endianCheckBuffer));
            m_version = br.ReadUInt32();
            br.Position += 8;
        }

        public override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointer(bw, m_bodyA);
            s.WriteClassPointer(bw, m_bodyB);
            bw.WriteUInt64(m_bodyAId);
            bw.WriteUInt64(m_bodyBId);
            bw.WriteBoolean(m_useEntityIds);
            bw.WriteSByte(m_agentType);
            bw.Position += 14;
            m_atom.Write(s, bw);
            s.WriteByteArray(bw, m_propertiesStream);
            s.WriteClassArray(bw, m_contactPoints, nameof(m_contactPoints));
            s.WriteByteArray(bw, m_cpIdMgr);
            s.WriteByteCStyleArray(bw, m_nnEntryData.Storage);
            m_trackInfo.Write(s, bw);
            s.WriteByteCStyleArray(bw, m_endianCheckBuffer.Storage);
            bw.WriteUInt32(m_version);
            bw.Position += 8;
        }

        public override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_bodyA = xd.ReadClassPointer<hkpEntity>(xe, nameof(m_bodyA));
            m_bodyB = xd.ReadClassPointer<hkpEntity>(xe, nameof(m_bodyB));
            m_bodyAId = xd.ReadUInt64(xe, nameof(m_bodyAId));
            m_bodyBId = xd.ReadUInt64(xe, nameof(m_bodyBId));
            m_useEntityIds = xd.ReadBoolean(xe, nameof(m_useEntityIds));
            m_agentType = xd.ReadFlag<SerializedAgentType, sbyte>(xe, nameof(m_agentType));
            m_atom = xd.ReadClass<hkpSimpleContactConstraintAtom>(xe, nameof(m_atom));
            m_propertiesStream = xd.ReadByteArray(xe, nameof(m_propertiesStream));
            m_contactPoints = xd.ReadClassArray<hkContactPoint>(xe, nameof(m_contactPoints));
            m_cpIdMgr = xd.ReadByteArray(xe, nameof(m_cpIdMgr));
            m_nnEntryData.CopyFrom(xd.ReadByteCStyleArray(xe, nameof(m_nnEntryData), 160), nameof(m_nnEntryData));
            m_trackInfo = xd.ReadClass<hkpSerializedTrack1nInfo>(xe, nameof(m_trackInfo));
            m_endianCheckBuffer.CopyFrom(xd.ReadByteCStyleArray(xe, nameof(m_endianCheckBuffer), 4), nameof(m_endianCheckBuffer));
            m_version = xd.ReadUInt32(xe, nameof(m_version));
        }

        public override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_bodyA), m_bodyA);
            xs.WriteClassPointer(xe, nameof(m_bodyB), m_bodyB);
            xs.WriteNumber(xe, nameof(m_bodyAId), m_bodyAId);
            xs.WriteNumber(xe, nameof(m_bodyBId), m_bodyBId);
            xs.WriteBoolean(xe, nameof(m_useEntityIds), m_useEntityIds);
            xs.WriteEnum<SerializedAgentType, sbyte>(xe, nameof(m_agentType), m_agentType);
            xs.WriteClass<hkpSimpleContactConstraintAtom>(xe, nameof(m_atom), m_atom);
            xs.WriteNumberArray(xe, nameof(m_propertiesStream), m_propertiesStream);
            xs.WriteClassArray(xe, nameof(m_contactPoints), m_contactPoints);
            xs.WriteNumberArray(xe, nameof(m_cpIdMgr), m_cpIdMgr);
            xs.WriteNumberArray(xe, nameof(m_nnEntryData), m_nnEntryData.Storage, fixedLength: 160);
            xs.WriteClass<hkpSerializedTrack1nInfo>(xe, nameof(m_trackInfo), m_trackInfo);
            xs.WriteNumberArray(xe, nameof(m_endianCheckBuffer), m_endianCheckBuffer.Storage, fixedLength: 4);
            xs.WriteNumber(xe, nameof(m_version), m_version);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpSerializedAgentNnEntry);
        }

        public bool Equals(hkpSerializedAgentNnEntry? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

