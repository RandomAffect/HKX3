using System;
using System.Xml.Linq;

namespace HKX3
{
    // BSIStateManagerModifierBSiStateData Signature: 0x6b8a15fc size: 16 flags: FLAGS_NONE

    // m_pStateMachine m_class: hkbGenerator Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_StateID m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_iStateToSetAs m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 12 flags: FLAGS_NONE enum: 
    internal partial class BSIStateManagerModifierBSiStateData : IHavokObject, IEquatable<BSIStateManagerModifierBSiStateData?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbGenerator? m_pStateMachine { set; get; }
        [field: HavokValueMember]
        public int m_StateID { set; get; }
        [field: HavokValueMember]
        public int m_iStateToSetAs { set; get; }

        public virtual uint Signature { get; internal set; } = 0x6b8a15fc;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_pStateMachine = des.ReadClassPointer<hkbGenerator>(br);
            m_StateID = br.ReadInt32();
            m_iStateToSetAs = br.ReadInt32();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteClassPointer(bw, m_pStateMachine);
            bw.WriteInt32(m_StateID);
            bw.WriteInt32(m_iStateToSetAs);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_pStateMachine = xd.ReadClassPointer<hkbGenerator>(xe, nameof(m_pStateMachine));
            m_StateID = xd.ReadInt32(xe, nameof(m_StateID));
            m_iStateToSetAs = xd.ReadInt32(xe, nameof(m_iStateToSetAs));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClassPointer(xe, nameof(m_pStateMachine), m_pStateMachine);
            xs.WriteNumber(xe, nameof(m_StateID), m_StateID);
            xs.WriteNumber(xe, nameof(m_iStateToSetAs), m_iStateToSetAs);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as BSIStateManagerModifierBSiStateData);
        }

        public bool Equals(BSIStateManagerModifierBSiStateData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

