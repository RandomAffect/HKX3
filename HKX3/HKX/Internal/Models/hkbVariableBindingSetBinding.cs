using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbVariableBindingSetBinding Signature: 0x4d592f72 size: 40 flags: FLAGS_NONE

    // m_memberPath m_class:  Type.TYPE_STRINGPTR Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_memberClass m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 8 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_offsetInObjectPlusOne m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 16 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_offsetInArrayPlusOne m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 20 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_rootVariableIndex m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 24 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_variableIndex m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 28 flags: FLAGS_NONE enum: 
    // m_bitIndex m_class:  Type.TYPE_INT8 Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_bindingType m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 33 flags: FLAGS_NONE enum: BindingType
    // m_memberType m_class:  Type.TYPE_ENUM Type.TYPE_UINT8 arrSize: 0 offset: 34 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_variableType m_class:  Type.TYPE_INT8 Type.TYPE_VOID arrSize: 0 offset: 35 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_flags m_class:  Type.TYPE_FLAGS Type.TYPE_INT8 arrSize: 0 offset: 36 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    internal partial class hkbVariableBindingSetBinding : IHavokObject, IEquatable<hkbVariableBindingSetBinding?>
    {
        [field: HavokValueMember]
        public string? m_memberPath { set; get; } = "";
        private object? m_memberClass { set; get; }
        [field: HavokValueMember]
        private int m_offsetInObjectPlusOne { set; get; }
        [field: HavokValueMember]
        private int m_offsetInArrayPlusOne { set; get; }
        [field: HavokValueMember]
        private int m_rootVariableIndex { set; get; }
        [field: HavokValueMember]
        public int m_variableIndex { set; get; }
        [field: HavokValueMember]
        public sbyte m_bitIndex { set; get; }
        [field: HavokValueMember]
        public sbyte m_bindingType { set; get; }
        [field: HavokValueMember]
        private byte m_memberType { set; get; }
        [field: HavokValueMember]
        private sbyte m_variableType { set; get; }
        [field: HavokValueMember]
        private sbyte m_flags { set; get; }

        public virtual uint Signature { get; internal set; } = 0x4d592f72;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_memberPath = des.ReadStringPointer(br);
            des.ReadEmptyPointer(br);
            m_offsetInObjectPlusOne = br.ReadInt32();
            m_offsetInArrayPlusOne = br.ReadInt32();
            m_rootVariableIndex = br.ReadInt32();
            m_variableIndex = br.ReadInt32();
            m_bitIndex = br.ReadSByte();
            m_bindingType = br.ReadSByte();
            m_memberType = br.ReadByte();
            m_variableType = br.ReadSByte();
            m_flags = br.ReadSByte();
            br.Position += 3;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteStringPointer(bw, m_memberPath);
            s.WriteVoidPointer(bw);
            bw.WriteInt32(m_offsetInObjectPlusOne);
            bw.WriteInt32(m_offsetInArrayPlusOne);
            bw.WriteInt32(m_rootVariableIndex);
            bw.WriteInt32(m_variableIndex);
            bw.WriteSByte(m_bitIndex);
            bw.WriteSByte(m_bindingType);
            bw.WriteByte(m_memberType);
            bw.WriteSByte(m_variableType);
            bw.WriteSByte(m_flags);
            bw.Position += 3;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_memberPath = xd.ReadString(xe, nameof(m_memberPath));
            xd.ReadEmptyPointer(xe, nameof(m_memberClass));
            m_offsetInObjectPlusOne = xd.ReadInt32(xe, nameof(m_offsetInObjectPlusOne));
            m_offsetInArrayPlusOne = xd.ReadInt32(xe, nameof(m_offsetInArrayPlusOne));
            m_rootVariableIndex = xd.ReadInt32(xe, nameof(m_rootVariableIndex));
            m_variableIndex = xd.ReadInt32(xe, nameof(m_variableIndex));
            m_bitIndex = xd.ReadSByte(xe, nameof(m_bitIndex));
            m_bindingType = xd.ReadFlag<BindingType, sbyte>(xe, nameof(m_bindingType));
            m_memberType = xd.ReadByte(xe, nameof(m_memberType));
            m_variableType = xd.ReadSByte(xe, nameof(m_variableType));
            m_flags = xd.ReadSByte(xe, nameof(m_flags));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteString(xe, nameof(m_memberPath), m_memberPath);
            xs.WriteEmptyPointer(xe, nameof(m_memberClass));
            xs.WriteNumber(xe, nameof(m_offsetInObjectPlusOne), m_offsetInObjectPlusOne);
            xs.WriteNumber(xe, nameof(m_offsetInArrayPlusOne), m_offsetInArrayPlusOne);
            xs.WriteNumber(xe, nameof(m_rootVariableIndex), m_rootVariableIndex);
            xs.WriteNumber(xe, nameof(m_variableIndex), m_variableIndex);
            xs.WriteNumber(xe, nameof(m_bitIndex), m_bitIndex);
            xs.WriteEnum<BindingType, sbyte>(xe, nameof(m_bindingType), m_bindingType);
            xs.WriteNumber(xe, nameof(m_memberType), m_memberType);
            xs.WriteNumber(xe, nameof(m_variableType), m_variableType);
            xs.WriteNumber(xe, nameof(m_flags), m_flags);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbVariableBindingSetBinding);
        }

        public bool Equals(hkbVariableBindingSetBinding? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

