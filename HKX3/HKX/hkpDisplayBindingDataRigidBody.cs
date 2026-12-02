using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpDisplayBindingDataRigidBody Signature: 0xfe16e2a3 size: 96 flags: FLAGS_NONE

    // m_rigidBody m_class: hkpRigidBody Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_displayObjectPtr m_class: hkReferencedObject Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_rigidBodyFromDisplayObjectTransform m_class:  Type.TYPE_MATRIX4 Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    public partial class hkpDisplayBindingDataRigidBody : hkReferencedObject, IEquatable<hkpDisplayBindingDataRigidBody?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpRigidBody? m_rigidBody { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkReferencedObject? m_displayObjectPtr { set; get; }
        [field: HavokValueMember]
        public Matrix4x4 m_rigidBodyFromDisplayObjectTransform { set; get; }

        public override uint Signature { get; internal set; } = 0xfe16e2a3;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_rigidBody = des.ReadClassPointer<hkpRigidBody>(br);
            m_displayObjectPtr = des.ReadClassPointer<hkReferencedObject>(br);
            m_rigidBodyFromDisplayObjectTransform = des.ReadMatrix4(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointer(bw, m_rigidBody);
            s.WriteClassPointer(bw, m_displayObjectPtr);
            s.WriteMatrix4(bw, m_rigidBodyFromDisplayObjectTransform);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_rigidBody = xd.ReadClassPointer<hkpRigidBody>(xe, nameof(m_rigidBody));
            m_displayObjectPtr = xd.ReadClassPointer<hkReferencedObject>(xe, nameof(m_displayObjectPtr));
            m_rigidBodyFromDisplayObjectTransform = xd.ReadMatrix4(xe, nameof(m_rigidBodyFromDisplayObjectTransform));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_rigidBody), m_rigidBody);
            xs.WriteClassPointer(xe, nameof(m_displayObjectPtr), m_displayObjectPtr);
            xs.WriteMatrix4(xe, nameof(m_rigidBodyFromDisplayObjectTransform), m_rigidBodyFromDisplayObjectTransform);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpDisplayBindingDataRigidBody);
        }

        public bool Equals(hkpDisplayBindingDataRigidBody? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

