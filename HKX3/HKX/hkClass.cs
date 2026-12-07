using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkClass Signature: 0x75585ef6 size: 80 flags: FLAGS_NONE

    // m_name m_class:  Type.TYPE_CSTRING Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_parent m_class: hkClass Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_objectSize m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_numImplementedInterfaces m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 20 flags: FLAGS_NONE enum: 
    // m_declaredEnums m_class: hkClassEnum Type.TYPE_SIMPLEARRAY Type.TYPE_STRUCT arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_declaredMembers m_class: hkClassMember Type.TYPE_SIMPLEARRAY Type.TYPE_STRUCT arrSize: 0 offset: 40 flags: FLAGS_NONE enum: 
    // m_defaults m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 56 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_attributes m_class: hkCustomAttributes Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 64 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_flags m_class:  Type.TYPE_FLAGS Type.TYPE_UINT32 arrSize: 0 offset: 72 flags: FLAGS_NONE enum: FlagValues
    // m_describedVersion m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 76 flags: FLAGS_NONE enum: 
    internal partial class hkClass : IHavokObject, IEquatable<hkClass?>
    {
        [field: HavokValueMember]
        public string? m_name { set; get; } = "";
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkClass? m_parent { set; get; }
        [field: HavokValueMember]
        public int m_objectSize { set; get; }
        [field: HavokValueMember]
        public int m_numImplementedInterfaces { set; get; }
        private object? m_declaredEnums { set; get; }
        private object? m_declaredMembers { set; get; }
        private object? m_defaults { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        private hkCustomAttributes? m_attributes { set; get; }
        [field: HavokValueMember]
        private uint m_flags { set; get; }
        [field: HavokValueMember]
        private int m_describedVersion { set; get; }

        public virtual uint Signature { get; internal set; } = 0x75585ef6;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_name = des.ReadCString(br);
            m_parent = des.ReadClassPointer<hkClass>(br);
            m_objectSize = br.ReadInt32();
            m_numImplementedInterfaces = br.ReadInt32();
            throw new NotImplementedException("TYPE_SIMPLEARRAY");
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteCString(bw, m_name);
            s.WriteClassPointer(bw, m_parent);
            bw.WriteInt32(m_objectSize);
            bw.WriteInt32(m_numImplementedInterfaces);
            throw new NotImplementedException("TYPE_SIMPLEARRAY");
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_name = xd.ReadString(xe, nameof(m_name));
            m_parent = xd.ReadClassPointer<hkClass>(xe, nameof(m_parent));
            m_objectSize = xd.ReadInt32(xe, nameof(m_objectSize));
            m_numImplementedInterfaces = xd.ReadInt32(xe, nameof(m_numImplementedInterfaces));
            throw new NotImplementedException("TYPE_SIMPLEARRAY");
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteString(xe, nameof(m_name), m_name);
            xs.WriteClassPointer(xe, nameof(m_parent), m_parent);
            xs.WriteNumber(xe, nameof(m_objectSize), m_objectSize);
            xs.WriteNumber(xe, nameof(m_numImplementedInterfaces), m_numImplementedInterfaces);
            throw new NotImplementedException("TYPE_SIMPLEARRAY");
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkClass);
        }

        public bool Equals(hkClass? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

