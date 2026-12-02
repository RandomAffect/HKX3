using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkbSetWordVariableCommand Signature: 0xf3ae5fca size: 64 flags: FLAGS_NONE

    // m_quadValue m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_characterId m_class:  Type.TYPE_UINT64 Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_variableId m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 40 flags: FLAGS_NONE enum: 
    // m_value m_class: hkbVariableValue Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 44 flags: FLAGS_NONE enum: 
    // m_type m_class:  Type.TYPE_ENUM Type.TYPE_UINT8 arrSize: 0 offset: 48 flags: FLAGS_NONE enum: VariableType
    // m_global m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 49 flags: FLAGS_NONE enum: 
    public partial class hkbSetWordVariableCommand : hkReferencedObject, IEquatable<hkbSetWordVariableCommand?>
    {
        [field: HavokValueMember]
        public Vector4 m_quadValue { set; get; }
        [field: HavokValueMember]
        public ulong m_characterId { set; get; }
        [field: HavokValueMember]
        public int m_variableId { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbVariableValue m_value { set; get; } = new();
        [field: HavokValueMember]
        public byte m_type { set; get; }
        [field: HavokValueMember]
        public bool m_global { set; get; }

        public override uint Signature { get; internal set; } = 0xf3ae5fca;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_quadValue = br.ReadVector4();
            m_characterId = br.ReadUInt64();
            m_variableId = br.ReadInt32();
            m_value.Read(des, br);
            m_type = br.ReadByte();
            m_global = br.ReadBoolean();
            br.Position += 14;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteVector4(m_quadValue);
            bw.WriteUInt64(m_characterId);
            bw.WriteInt32(m_variableId);
            m_value.Write(s, bw);
            bw.WriteByte(m_type);
            bw.WriteBoolean(m_global);
            bw.Position += 14;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_quadValue = xd.ReadVector4(xe, nameof(m_quadValue));
            m_characterId = xd.ReadUInt64(xe, nameof(m_characterId));
            m_variableId = xd.ReadInt32(xe, nameof(m_variableId));
            m_value = xd.ReadClass<hkbVariableValue>(xe, nameof(m_value));
            m_type = xd.ReadFlag<VariableType, byte>(xe, nameof(m_type));
            m_global = xd.ReadBoolean(xe, nameof(m_global));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteVector4(xe, nameof(m_quadValue), m_quadValue);
            xs.WriteNumber(xe, nameof(m_characterId), m_characterId);
            xs.WriteNumber(xe, nameof(m_variableId), m_variableId);
            xs.WriteClass<hkbVariableValue>(xe, nameof(m_value), m_value);
            xs.WriteEnum<VariableType, byte>(xe, nameof(m_type), m_type);
            xs.WriteBoolean(xe, nameof(m_global), m_global);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbSetWordVariableCommand);
        }

        public bool Equals(hkbSetWordVariableCommand? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

