using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // BSIStateManagerModifier Signature: 0x6cb24f2e size: 128 flags: FLAGS_NONE

    // m_iStateVar m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_stateData m_class: BSIStateManagerModifierBSiStateData Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 88 flags: FLAGS_NONE enum: 
    // m_myStateListener m_class: BSIStateManagerModifierBSIStateManagerStateListener Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 104 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class BSIStateManagerModifier : hkbModifier, IEquatable<BSIStateManagerModifier?>
    {
        [field: HavokValueMember]
        public int m_iStateVar { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<BSIStateManagerModifierBSiStateData> m_stateData { set; get; } = Array.Empty<BSIStateManagerModifierBSiStateData>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        private BSIStateManagerModifierBSIStateManagerStateListener m_myStateListener { set; get; } = new();

        public override uint Signature { get; internal set; } = 0x6cb24f2e;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_iStateVar = br.ReadInt32();
            br.Position += 4;
            m_stateData = des.ReadClassArray<BSIStateManagerModifierBSiStateData>(br);
            m_myStateListener.Read(des, br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteInt32(m_iStateVar);
            bw.Position += 4;
            s.WriteClassArray(bw, m_stateData, nameof(m_stateData));
            m_myStateListener.Write(s, bw);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_iStateVar = xd.ReadInt32(xe, nameof(m_iStateVar));
            m_stateData = xd.ReadClassArray<BSIStateManagerModifierBSiStateData>(xe, nameof(m_stateData));
            m_myStateListener = xd.ReadClass<BSIStateManagerModifierBSIStateManagerStateListener>(xe, nameof(m_myStateListener));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_iStateVar), m_iStateVar);
            xs.WriteClassArray(xe, nameof(m_stateData), m_stateData);
            xs.WriteClass(xe, nameof(m_myStateListener), m_myStateListener);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as BSIStateManagerModifier);
        }

        public bool Equals(BSIStateManagerModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

