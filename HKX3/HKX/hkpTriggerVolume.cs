using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpTriggerVolume Signature: 0xa29a8d1a size: 88 flags: FLAGS_NONE

    // m_overlappingBodies m_class: hkpRigidBody Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 40 flags: FLAGS_NONE enum: 
    // m_eventQueue m_class: hkpTriggerVolumeEventInfo Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 56 flags: FLAGS_NONE enum: 
    // m_triggerBody m_class: hkpRigidBody Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 72 flags: FLAGS_NONE enum: 
    // m_sequenceNumber m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    public partial class hkpTriggerVolume : hkReferencedObject, IEquatable<hkpTriggerVolume?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkpRigidBody?> m_overlappingBodies { set; get; } = Array.Empty<hkpRigidBody?>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkpTriggerVolumeEventInfo> m_eventQueue { set; get; } = Array.Empty<hkpTriggerVolumeEventInfo>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpRigidBody? m_triggerBody { set; get; }
        [field: HavokValueMember]
        public uint m_sequenceNumber { set; get; }

        public override uint Signature { get; internal set; } = 0xa29a8d1a;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            br.Position += 24;
            m_overlappingBodies = des.ReadClassPointerArray<hkpRigidBody>(br);
            m_eventQueue = des.ReadClassArray<hkpTriggerVolumeEventInfo>(br);
            m_triggerBody = des.ReadClassPointer<hkpRigidBody>(br);
            m_sequenceNumber = br.ReadUInt32();
            br.Position += 4;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.Position += 24;
            s.WriteClassPointerArray(bw, m_overlappingBodies);
            s.WriteClassArray(bw, m_eventQueue, nameof(m_eventQueue));
            s.WriteClassPointer(bw, m_triggerBody);
            bw.WriteUInt32(m_sequenceNumber);
            bw.Position += 4;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_overlappingBodies = xd.ReadClassPointerArray<hkpRigidBody>(xe, nameof(m_overlappingBodies));
            m_eventQueue = xd.ReadClassArray<hkpTriggerVolumeEventInfo>(xe, nameof(m_eventQueue));
            m_triggerBody = xd.ReadClassPointer<hkpRigidBody>(xe, nameof(m_triggerBody));
            m_sequenceNumber = xd.ReadUInt32(xe, nameof(m_sequenceNumber));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointerArray(xe, nameof(m_overlappingBodies), m_overlappingBodies);
            xs.WriteClassArray(xe, nameof(m_eventQueue), m_eventQueue);
            xs.WriteClassPointer(xe, nameof(m_triggerBody), m_triggerBody);
            xs.WriteNumber(xe, nameof(m_sequenceNumber), m_sequenceNumber);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpTriggerVolume);
        }

        public bool Equals(hkpTriggerVolume? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

