using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace HKX3
{
    // hkpEntity Signature: 0xa03c774b size: 720 flags: FLAGS_NONE

    // m_material m_class: hkpMaterial Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 208 flags: FLAGS_NONE enum: 
    // m_limitContactImpulseUtilAndFlag m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 224 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_damageMultiplier m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 232 flags: FLAGS_NONE enum: 
    // m_breakableBody m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 240 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_solverData m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 248 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_storageIndex m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 252 flags: FLAGS_NONE enum: 
    // m_contactPointCallbackDelay m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 254 flags: FLAGS_NONE enum: 
    // m_constraintsMaster m_class: hkpEntitySmallArraySerializeOverrideType Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 256 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_constraintsSlave m_class: hkpConstraintInstance Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 272 flags: SERIALIZE_IGNORED|NOT_OWNED|FLAGS_NONE enum: 
    // m_constraintRuntime m_class:  Type.TYPE_ARRAY Type.TYPE_UINT8 arrSize: 0 offset: 288 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_simulationIsland m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 304 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_autoRemoveLevel m_class:  Type.TYPE_INT8 Type.TYPE_VOID arrSize: 0 offset: 312 flags: FLAGS_NONE enum: 
    // m_numShapeKeysInContactPointProperties m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 313 flags: FLAGS_NONE enum: 
    // m_responseModifierFlags m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 314 flags: FLAGS_NONE enum: 
    // m_uid m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 316 flags: FLAGS_NONE enum: 
    // m_spuCollisionCallback m_class: hkpEntitySpuCollisionCallback Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 320 flags: FLAGS_NONE enum: 
    // m_motion m_class: hkpMaxSizeMotion Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 336 flags: FLAGS_NONE enum: 
    // m_contactListeners m_class: hkpEntitySmallArraySerializeOverrideType Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 656 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_actions m_class: hkpEntitySmallArraySerializeOverrideType Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 672 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_localFrame m_class: hkLocalFrame Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 688 flags: FLAGS_NONE enum: 
    // m_extendedListeners m_class: hkpEntityExtendedListeners Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 696 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_npData m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 704 flags: FLAGS_NONE enum: 
    internal partial class hkpEntity : hkpWorldObject, IEquatable<hkpEntity?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpMaterial m_material { set; get; } = new();
        private object? m_limitContactImpulseUtilAndFlag { set; get; }
        [field: HavokValueMember]
        public float m_damageMultiplier { set; get; }
        private object? m_breakableBody { set; get; }
        [field: HavokValueMember]
        private uint m_solverData { set; get; }
        [field: HavokValueMember]
        public ushort m_storageIndex { set; get; }
        [field: HavokValueMember]
        public ushort m_contactPointCallbackDelay { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        private hkpEntitySmallArraySerializeOverrideType m_constraintsMaster { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Ignored)]
        private IList<hkpConstraintInstance> m_constraintsSlave { set; get; } = new List<hkpConstraintInstance>();
        [field: HavokValueMember]
        private IList<byte> m_constraintRuntime { set; get; } = Array.Empty<byte>();
        private object? m_simulationIsland { set; get; }
        [field: HavokValueMember]
        public sbyte m_autoRemoveLevel { set; get; }
        [field: HavokValueMember]
        public byte m_numShapeKeysInContactPointProperties { set; get; }
        [field: HavokValueMember]
        public byte m_responseModifierFlags { set; get; }
        [field: HavokValueMember]
        public uint m_uid { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpEntitySpuCollisionCallback m_spuCollisionCallback { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpMaxSizeMotion m_motion { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        private hkpEntitySmallArraySerializeOverrideType m_contactListeners { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        private hkpEntitySmallArraySerializeOverrideType m_actions { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkLocalFrame? m_localFrame { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        private hkpEntityExtendedListeners? m_extendedListeners { set; get; }
        [field: HavokValueMember]
        public uint m_npData { set; get; }

        public override uint Signature { get; internal set; } = 0xa03c774b;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            des.ReadInlineObject(br, m_material, nameof(m_material));
            br.Position += 4;
            des.ReadEmptyPointer(br);
            m_damageMultiplier = br.ReadSingle();
            br.Position += 4;
            des.ReadEmptyPointer(br);
            m_solverData = br.ReadUInt32();
            m_storageIndex = br.ReadUInt16();
            m_contactPointCallbackDelay = br.ReadUInt16();
            des.ReadInlineObject(br, m_constraintsMaster, nameof(m_constraintsMaster));
            des.ReadEmptyArray(br);
            m_constraintRuntime = des.ReadByteArray(br);
            des.ReadEmptyPointer(br);
            m_autoRemoveLevel = br.ReadSByte();
            m_numShapeKeysInContactPointProperties = br.ReadByte();
            m_responseModifierFlags = br.ReadByte();
            br.Position += 1;
            m_uid = br.ReadUInt32();
            des.ReadInlineObject(br, m_spuCollisionCallback, nameof(m_spuCollisionCallback));
            des.ReadInlineObject(br, m_motion, nameof(m_motion));
            des.ReadInlineObject(br, m_contactListeners, nameof(m_contactListeners));
            des.ReadInlineObject(br, m_actions, nameof(m_actions));
            m_localFrame = des.ReadClassPointer<hkLocalFrame>(br);
            m_extendedListeners = des.ReadClassPointer<hkpEntityExtendedListeners>(br);
            m_npData = br.ReadUInt32();
            br.Position += 12;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteInlineObject(bw, m_material, nameof(m_material));
            bw.Position += 4;
            s.WriteVoidPointer(bw);
            bw.WriteSingle(m_damageMultiplier);
            bw.Position += 4;
            s.WriteVoidPointer(bw);
            bw.WriteUInt32(m_solverData);
            bw.WriteUInt16(m_storageIndex);
            bw.WriteUInt16(m_contactPointCallbackDelay);
            s.WriteInlineObject(bw, m_constraintsMaster, nameof(m_constraintsMaster));
            s.WriteVoidArray(bw);
            s.WriteByteArray(bw, m_constraintRuntime);
            s.WriteVoidPointer(bw);
            bw.WriteSByte(m_autoRemoveLevel);
            bw.WriteByte(m_numShapeKeysInContactPointProperties);
            bw.WriteByte(m_responseModifierFlags);
            bw.Position += 1;
            bw.WriteUInt32(m_uid);
            s.WriteInlineObject(bw, m_spuCollisionCallback, nameof(m_spuCollisionCallback));
            s.WriteInlineObject(bw, m_motion, nameof(m_motion));
            s.WriteInlineObject(bw, m_contactListeners, nameof(m_contactListeners));
            s.WriteInlineObject(bw, m_actions, nameof(m_actions));
            s.WriteClassPointer(bw, m_localFrame);
            s.WriteClassPointer(bw, m_extendedListeners);
            bw.WriteUInt32(m_npData);
            bw.Position += 12;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_material = xd.ReadClass<hkpMaterial>(xe, nameof(m_material));
            xd.ReadEmptyPointer(xe, nameof(m_limitContactImpulseUtilAndFlag));
            m_damageMultiplier = xd.ReadSingle(xe, nameof(m_damageMultiplier));
            xd.ReadEmptyPointer(xe, nameof(m_breakableBody));
            m_solverData = xd.ReadUInt32(xe, nameof(m_solverData));
            m_storageIndex = xd.ReadUInt16(xe, nameof(m_storageIndex));
            m_contactPointCallbackDelay = xd.ReadUInt16(xe, nameof(m_contactPointCallbackDelay));
            m_constraintsMaster = xd.ReadClass<hkpEntitySmallArraySerializeOverrideType>(xe, nameof(m_constraintsMaster));
            xd.ReadEmptyArray(xe, nameof(m_constraintsSlave));
            m_constraintRuntime = xd.ReadByteArray(xe, nameof(m_constraintRuntime));
            xd.ReadEmptyPointer(xe, nameof(m_simulationIsland));
            m_autoRemoveLevel = xd.ReadSByte(xe, nameof(m_autoRemoveLevel));
            m_numShapeKeysInContactPointProperties = xd.ReadByte(xe, nameof(m_numShapeKeysInContactPointProperties));
            m_responseModifierFlags = xd.ReadByte(xe, nameof(m_responseModifierFlags));
            m_uid = xd.ReadUInt32(xe, nameof(m_uid));
            m_spuCollisionCallback = xd.ReadClass<hkpEntitySpuCollisionCallback>(xe, nameof(m_spuCollisionCallback));
            m_motion = xd.ReadClass<hkpMaxSizeMotion>(xe, nameof(m_motion));
            m_contactListeners = xd.ReadClass<hkpEntitySmallArraySerializeOverrideType>(xe, nameof(m_contactListeners));
            m_actions = xd.ReadClass<hkpEntitySmallArraySerializeOverrideType>(xe, nameof(m_actions));
            m_localFrame = xd.ReadClassPointer<hkLocalFrame>(xe, nameof(m_localFrame));
            m_extendedListeners = xd.ReadClassPointer<hkpEntityExtendedListeners>(xe, nameof(m_extendedListeners));
            m_npData = xd.ReadUInt32(xe, nameof(m_npData));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClass<hkpMaterial>(xe, nameof(m_material), m_material);
            xs.WriteEmptyPointer(xe, nameof(m_limitContactImpulseUtilAndFlag));
            xs.WriteFloat(xe, nameof(m_damageMultiplier), m_damageMultiplier);
            xs.WriteEmptyPointer(xe, nameof(m_breakableBody));
            xs.WriteNumber(xe, nameof(m_solverData), m_solverData);
            xs.WriteNumber(xe, nameof(m_storageIndex), m_storageIndex);
            xs.WriteNumber(xe, nameof(m_contactPointCallbackDelay), m_contactPointCallbackDelay);
            xs.WriteClass(xe, nameof(m_constraintsMaster), m_constraintsMaster);
            xs.WriteEmptyArray(xe, nameof(m_constraintsSlave));
            xs.WriteNumberArray(xe, nameof(m_constraintRuntime), m_constraintRuntime);
            xs.WriteEmptyPointer(xe, nameof(m_simulationIsland));
            xs.WriteNumber(xe, nameof(m_autoRemoveLevel), m_autoRemoveLevel);
            xs.WriteNumber(xe, nameof(m_numShapeKeysInContactPointProperties), m_numShapeKeysInContactPointProperties);
            xs.WriteNumber(xe, nameof(m_responseModifierFlags), m_responseModifierFlags);
            xs.WriteNumber(xe, nameof(m_uid), m_uid);
            xs.WriteClass<hkpEntitySpuCollisionCallback>(xe, nameof(m_spuCollisionCallback), m_spuCollisionCallback);
            xs.WriteClass<hkpMaxSizeMotion>(xe, nameof(m_motion), m_motion);
            xs.WriteClass(xe, nameof(m_contactListeners), m_contactListeners);
            xs.WriteClass(xe, nameof(m_actions), m_actions);
            xs.WriteClassPointer(xe, nameof(m_localFrame), m_localFrame);
            xs.WriteClassPointer(xe, nameof(m_extendedListeners), m_extendedListeners);
            xs.WriteNumber(xe, nameof(m_npData), m_npData);
        }

        public bool Equals(hkpEntity? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

