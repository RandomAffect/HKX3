using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkbBehaviorGraphInternalState Signature: 0x8699b6eb size: 40 flags: FLAGS_NONE

    // m_nodeInternalStateInfos m_class: hkbNodeInternalStateInfo Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_variableValueSet m_class: hkbVariableValueSet Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    public partial class hkbBehaviorGraphInternalState : hkReferencedObject, IEquatable<hkbBehaviorGraphInternalState?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkbNodeInternalStateInfo?> m_nodeInternalStateInfos { set; get; } = Array.Empty<hkbNodeInternalStateInfo?>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbVariableValueSet? m_variableValueSet { set; get; }

        public override uint Signature { get; internal set; } = 0x8699b6eb;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_nodeInternalStateInfos = des.ReadClassPointerArray<hkbNodeInternalStateInfo>(br);
            m_variableValueSet = des.ReadClassPointer<hkbVariableValueSet>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointerArray(bw, m_nodeInternalStateInfos);
            s.WriteClassPointer(bw, m_variableValueSet);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_nodeInternalStateInfos = xd.ReadClassPointerArray<hkbNodeInternalStateInfo>(xe, nameof(m_nodeInternalStateInfos));
            m_variableValueSet = xd.ReadClassPointer<hkbVariableValueSet>(xe, nameof(m_variableValueSet));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointerArray(xe, nameof(m_nodeInternalStateInfos), m_nodeInternalStateInfos);
            xs.WriteClassPointer(xe, nameof(m_variableValueSet), m_variableValueSet);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbBehaviorGraphInternalState);
        }

        public bool Equals(hkbBehaviorGraphInternalState? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

