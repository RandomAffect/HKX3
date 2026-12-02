using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpPhysicsSystem Signature: 0xff724c17 size: 104 flags: FLAGS_NONE

    // m_rigidBodies m_class: hkpRigidBody Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_constraints m_class: hkpConstraintInstance Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_actions m_class: hkpAction Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    // m_phantoms m_class: hkpPhantom Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 64 flags: FLAGS_NONE enum: 
    // m_name m_class:  Type.TYPE_STRINGPTR Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_userData m_class:  Type.TYPE_ULONG Type.TYPE_VOID arrSize: 0 offset: 88 flags: FLAGS_NONE enum: 
    // m_active m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 96 flags: FLAGS_NONE enum: 
    public partial class hkpPhysicsSystem : hkReferencedObject, IEquatable<hkpPhysicsSystem?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkpRigidBody?> m_rigidBodies { set; get; } = Array.Empty<hkpRigidBody?>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkpConstraintInstance?> m_constraints { set; get; } = Array.Empty<hkpConstraintInstance?>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkpAction?> m_actions { set; get; } = Array.Empty<hkpAction?>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkpPhantom?> m_phantoms { set; get; } = Array.Empty<hkpPhantom?>();
        [field: HavokValueMember]
        public string? m_name { set; get; } = "";
        [field: HavokValueMember]
        public ulong m_userData { set; get; }
        [field: HavokValueMember]
        public bool m_active { set; get; }

        public override uint Signature { get; internal set; } = 0xff724c17;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_rigidBodies = des.ReadClassPointerArray<hkpRigidBody>(br);
            m_constraints = des.ReadClassPointerArray<hkpConstraintInstance>(br);
            m_actions = des.ReadClassPointerArray<hkpAction>(br);
            m_phantoms = des.ReadClassPointerArray<hkpPhantom>(br);
            m_name = des.ReadStringPointer(br);
            m_userData = br.ReadUInt64();
            m_active = br.ReadBoolean();
            br.Position += 7;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointerArray(bw, m_rigidBodies);
            s.WriteClassPointerArray(bw, m_constraints);
            s.WriteClassPointerArray(bw, m_actions);
            s.WriteClassPointerArray(bw, m_phantoms);
            s.WriteStringPointer(bw, m_name);
            bw.WriteUInt64(m_userData);
            bw.WriteBoolean(m_active);
            bw.Position += 7;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_rigidBodies = xd.ReadClassPointerArray<hkpRigidBody>(xe, nameof(m_rigidBodies));
            m_constraints = xd.ReadClassPointerArray<hkpConstraintInstance>(xe, nameof(m_constraints));
            m_actions = xd.ReadClassPointerArray<hkpAction>(xe, nameof(m_actions));
            m_phantoms = xd.ReadClassPointerArray<hkpPhantom>(xe, nameof(m_phantoms));
            m_name = xd.ReadString(xe, nameof(m_name));
            m_userData = xd.ReadUInt64(xe, nameof(m_userData));
            m_active = xd.ReadBoolean(xe, nameof(m_active));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointerArray(xe, nameof(m_rigidBodies), m_rigidBodies);
            xs.WriteClassPointerArray(xe, nameof(m_constraints), m_constraints);
            xs.WriteClassPointerArray(xe, nameof(m_actions), m_actions);
            xs.WriteClassPointerArray(xe, nameof(m_phantoms), m_phantoms);
            xs.WriteString(xe, nameof(m_name), m_name);
            xs.WriteNumber(xe, nameof(m_userData), m_userData);
            xs.WriteBoolean(xe, nameof(m_active), m_active);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpPhysicsSystem);
        }

        public bool Equals(hkpPhysicsSystem? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

