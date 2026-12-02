using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpConstraintChainInstance Signature: 0x7a490753 size: 136 flags: FLAGS_NONE

    // m_chainedEntities m_class: hkpEntity Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 112 flags: FLAGS_NONE enum: 
    // m_action m_class: hkpConstraintChainInstanceAction Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 128 flags: FLAGS_NONE enum: 
    public partial class hkpConstraintChainInstance : hkpConstraintInstance, IEquatable<hkpConstraintChainInstance?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkpEntity?> m_chainedEntities { set; get; } = Array.Empty<hkpEntity?>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpConstraintChainInstanceAction? m_action { set; get; }

        public override uint Signature { get; internal set; } = 0x7a490753;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_chainedEntities = des.ReadClassPointerArray<hkpEntity>(br);
            m_action = des.ReadClassPointer<hkpConstraintChainInstanceAction>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointerArray(bw, m_chainedEntities);
            s.WriteClassPointer(bw, m_action);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_chainedEntities = xd.ReadClassPointerArray<hkpEntity>(xe, nameof(m_chainedEntities));
            m_action = xd.ReadClassPointer<hkpConstraintChainInstanceAction>(xe, nameof(m_action));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointerArray(xe, nameof(m_chainedEntities), m_chainedEntities);
            xs.WriteClassPointer(xe, nameof(m_action), m_action);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpConstraintChainInstance);
        }

        public bool Equals(hkpConstraintChainInstance? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

