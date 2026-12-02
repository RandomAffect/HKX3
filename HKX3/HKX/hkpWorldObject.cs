using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpWorldObject Signature: 0x49fb6f2e size: 208 flags: FLAGS_NONE

    // m_world m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 16 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_userData m_class:  Type.TYPE_ULONG Type.TYPE_VOID arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_collidable m_class: hkpLinkedCollidable Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_multiThreadCheck m_class: hkMultiThreadCheck Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 160 flags: FLAGS_NONE enum: 
    // m_name m_class:  Type.TYPE_STRINGPTR Type.TYPE_VOID arrSize: 0 offset: 176 flags: FLAGS_NONE enum: 
    // m_properties m_class: hkpProperty Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 184 flags: FLAGS_NONE enum: 
    // m_treeData m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 200 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkpWorldObject : hkReferencedObject, IEquatable<hkpWorldObject?>
    {
        private object? m_world { set; get; }
        [field: HavokValueMember]
        public ulong m_userData { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpLinkedCollidable m_collidable { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        private hkMultiThreadCheck m_multiThreadCheck { set; get; } = new();
        [field: HavokValueMember]
        public string? m_name { set; get; } = "";
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkpProperty> m_properties { set; get; } = Array.Empty<hkpProperty>();
        private object? m_treeData { set; get; }

        public override uint Signature { get; internal set; } = 0x49fb6f2e;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            des.ReadEmptyPointer(br);
            m_userData = br.ReadUInt64();
            m_collidable.Read(des, br);
            m_multiThreadCheck.Read(des, br);
            br.Position += 4;
            m_name = des.ReadStringPointer(br);
            m_properties = des.ReadClassArray<hkpProperty>(br);
            des.ReadEmptyPointer(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteVoidPointer(bw);
            bw.WriteUInt64(m_userData);
            m_collidable.Write(s, bw);
            m_multiThreadCheck.Write(s, bw);
            bw.Position += 4;
            s.WriteStringPointer(bw, m_name);
            s.WriteClassArray(bw, m_properties, nameof(m_properties));
            s.WriteVoidPointer(bw);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            xd.ReadEmptyPointer(xe, nameof(m_world));
            m_userData = xd.ReadUInt64(xe, nameof(m_userData));
            m_collidable = xd.ReadClass<hkpLinkedCollidable>(xe, nameof(m_collidable));
            m_multiThreadCheck = xd.ReadClass<hkMultiThreadCheck>(xe, nameof(m_multiThreadCheck));
            m_name = xd.ReadString(xe, nameof(m_name));
            m_properties = xd.ReadClassArray<hkpProperty>(xe, nameof(m_properties));
            xd.ReadEmptyPointer(xe, nameof(m_treeData));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteEmptyPointer(xe, nameof(m_world));
            xs.WriteNumber(xe, nameof(m_userData), m_userData);
            xs.WriteClass<hkpLinkedCollidable>(xe, nameof(m_collidable), m_collidable);
            xs.WriteClass<hkMultiThreadCheck>(xe, nameof(m_multiThreadCheck), m_multiThreadCheck);
            xs.WriteString(xe, nameof(m_name), m_name);
            xs.WriteClassArray(xe, nameof(m_properties), m_properties);
            xs.WriteEmptyPointer(xe, nameof(m_treeData));
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpWorldObject);
        }

        public bool Equals(hkpWorldObject? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

