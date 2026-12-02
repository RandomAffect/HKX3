using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpDisplayBindingData Signature: 0xdc46c906 size: 48 flags: FLAGS_NONE

    // m_rigidBodyBindings m_class: hkpDisplayBindingDataRigidBody Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_physicsSystemBindings m_class: hkpDisplayBindingDataPhysicsSystem Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    public partial class hkpDisplayBindingData : hkReferencedObject, IEquatable<hkpDisplayBindingData?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkpDisplayBindingDataRigidBody?> m_rigidBodyBindings { set; get; } = Array.Empty<hkpDisplayBindingDataRigidBody?>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkpDisplayBindingDataPhysicsSystem?> m_physicsSystemBindings { set; get; } = Array.Empty<hkpDisplayBindingDataPhysicsSystem?>();

        public override uint Signature { get; internal set; } = 0xdc46c906;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_rigidBodyBindings = des.ReadClassPointerArray<hkpDisplayBindingDataRigidBody>(br);
            m_physicsSystemBindings = des.ReadClassPointerArray<hkpDisplayBindingDataPhysicsSystem>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointerArray(bw, m_rigidBodyBindings);
            s.WriteClassPointerArray(bw, m_physicsSystemBindings);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_rigidBodyBindings = xd.ReadClassPointerArray<hkpDisplayBindingDataRigidBody>(xe, nameof(m_rigidBodyBindings));
            m_physicsSystemBindings = xd.ReadClassPointerArray<hkpDisplayBindingDataPhysicsSystem>(xe, nameof(m_physicsSystemBindings));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointerArray(xe, nameof(m_rigidBodyBindings), m_rigidBodyBindings);
            xs.WriteClassPointerArray(xe, nameof(m_physicsSystemBindings), m_physicsSystemBindings);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpDisplayBindingData);
        }

        public bool Equals(hkpDisplayBindingData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

