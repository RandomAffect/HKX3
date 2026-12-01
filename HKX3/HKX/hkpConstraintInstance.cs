using System;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpConstraintInstance Signature: 0x34eba5f size: 112 flags: FLAGS_NONE

    // m_owner m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 16 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_data m_class: hkpConstraintData Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_constraintModifiers m_class: hkpModifierConstraintAtom Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_entities m_class: hkpEntity Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 2 offset: 40 flags: FLAGS_NONE enum: 
    // m_priority m_class:  Type.TYPE_ENUM Type.TYPE_UINT8 arrSize: 0 offset: 56 flags: FLAGS_NONE enum: ConstraintPriority
    // m_wantRuntime m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 57 flags: FLAGS_NONE enum: 
    // m_destructionRemapInfo m_class:  Type.TYPE_ENUM Type.TYPE_UINT8 arrSize: 0 offset: 58 flags: FLAGS_NONE enum: OnDestructionRemapInfo
    // m_listeners m_class: hkpConstraintInstanceSmallArraySerializeOverrideType Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 64 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_name m_class:  Type.TYPE_STRINGPTR Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_userData m_class:  Type.TYPE_ULONG Type.TYPE_VOID arrSize: 0 offset: 88 flags: FLAGS_NONE enum: 
    // m_internal m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 96 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_uid m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 104 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkpConstraintInstance : hkReferencedObject, IEquatable<hkpConstraintInstance?>
    {
        private const int EntityCount = 2;

        private object? m_owner { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpConstraintData? m_data { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpModifierConstraintAtom? m_constraintModifiers { set; get; }
        [HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [HavokValueMember]
        private readonly hkpEntity?[] m_entities = new hkpEntity?[EntityCount];

        /// \brief Gets or sets the entity pointer in one of the two constraint slots.
        /// \throws IndexOutOfRangeException If the index is outside the constraint slots.
        public hkpEntity? this[int index]
        {
            get => m_entities[index];
            set => m_entities[index] = value;
        }

        [field: HavokValueMember]
        public byte m_priority { set; get; }
        [field: HavokValueMember]
        public bool m_wantRuntime { set; get; }
        [field: HavokValueMember]
        public byte m_destructionRemapInfo { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpConstraintInstanceSmallArraySerializeOverrideType m_listeners { set; get; } = new();
        [field: HavokValueMember]
        public string? m_name { set; get; } = "";
        [field: HavokValueMember]
        public ulong m_userData { set; get; }
        private object? m_internal { set; get; }
        [field: HavokValueMember]
        private uint m_uid { set; get; }

        public override uint Signature { set; get; } = 0x34eba5f;

        public override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            des.ReadEmptyPointer(br);
            m_data = des.ReadClassPointer<hkpConstraintData>(br);
            m_constraintModifiers = des.ReadClassPointer<hkpModifierConstraintAtom>(br);
            des.ReadClassPointerCStyleArray<hkpEntity>(br, EntityCount).CopyTo(m_entities, 0);
            m_priority = br.ReadByte();
            m_wantRuntime = br.ReadBoolean();
            m_destructionRemapInfo = br.ReadByte();
            br.Position += 5;
            m_listeners.Read(des, br);
            m_name = des.ReadStringPointer(br);
            m_userData = br.ReadUInt64();
            des.ReadEmptyPointer(br);
            m_uid = br.ReadUInt32();
            br.Position += 4;
        }

        public override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteVoidPointer(bw);
            s.WriteClassPointer(bw, m_data);
            s.WriteClassPointer(bw, m_constraintModifiers);
            s.WriteClassPointerCStyleArray(bw, m_entities);
            bw.WriteByte(m_priority);
            bw.WriteBoolean(m_wantRuntime);
            bw.WriteByte(m_destructionRemapInfo);
            bw.Position += 5;
            m_listeners.Write(s, bw);
            s.WriteStringPointer(bw, m_name);
            bw.WriteUInt64(m_userData);
            s.WriteVoidPointer(bw);
            bw.WriteUInt32(m_uid);
            bw.Position += 4;
        }

        public override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            xd.ReadEmptyPointer(xe, nameof(m_owner));
            m_data = xd.ReadClassPointer<hkpConstraintData>(xe, nameof(m_data));
            m_constraintModifiers = xd.ReadClassPointer<hkpModifierConstraintAtom>(xe, nameof(m_constraintModifiers));
            xd.ReadClassPointerCStyleArray<hkpEntity>(xe, nameof(m_entities), EntityCount).CopyTo(m_entities, 0);
            m_priority = xd.ReadFlag<ConstraintPriority, byte>(xe, nameof(m_priority));
            m_wantRuntime = xd.ReadBoolean(xe, nameof(m_wantRuntime));
            m_destructionRemapInfo = xd.ReadFlag<OnDestructionRemapInfo, byte>(xe, nameof(m_destructionRemapInfo));
            m_listeners = xd.ReadClass<hkpConstraintInstanceSmallArraySerializeOverrideType>(xe, nameof(m_listeners));
            m_name = xd.ReadString(xe, nameof(m_name));
            m_userData = xd.ReadUInt64(xe, nameof(m_userData));
            xd.ReadEmptyPointer(xe, nameof(m_internal));
            m_uid = xd.ReadUInt32(xe, nameof(m_uid));
        }

        public override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteEmptyPointer(xe, nameof(m_owner));
            xs.WriteClassPointer(xe, nameof(m_data), m_data);
            xs.WriteClassPointer(xe, nameof(m_constraintModifiers), m_constraintModifiers);
            xs.WriteClassPointerArray(xe, nameof(m_entities), m_entities, fixedLength: EntityCount);
            xs.WriteEnum<ConstraintPriority, byte>(xe, nameof(m_priority), m_priority);
            xs.WriteBoolean(xe, nameof(m_wantRuntime), m_wantRuntime);
            xs.WriteEnum<OnDestructionRemapInfo, byte>(xe, nameof(m_destructionRemapInfo), m_destructionRemapInfo);
            xs.WriteClass(xe, nameof(m_listeners), m_listeners);
            xs.WriteString(xe, nameof(m_name), m_name);
            xs.WriteNumber(xe, nameof(m_userData), m_userData);
            xs.WriteEmptyPointer(xe, nameof(m_internal));
            xs.WriteNumber(xe, nameof(m_uid), m_uid);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpConstraintInstance);
        }

        public bool Equals(hkpConstraintInstance? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

