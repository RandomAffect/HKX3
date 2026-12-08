using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpBridgeAtoms Signature: 0xde152a4d size: 24 flags: FLAGS_NONE

    // m_bridgeAtom m_class: hkpBridgeConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    internal partial class hkpBridgeAtoms : IHavokObject, IEquatable<hkpBridgeAtoms?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpBridgeConstraintAtom m_bridgeAtom { set; get; } = new();

        public virtual uint Signature { get; internal set; } = 0xde152a4d;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadInlineObject(br, m_bridgeAtom, nameof(m_bridgeAtom));
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteInlineObject(bw, m_bridgeAtom, nameof(m_bridgeAtom));
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_bridgeAtom = xd.ReadClass<hkpBridgeConstraintAtom>(xe, nameof(m_bridgeAtom));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClass<hkpBridgeConstraintAtom>(xe, nameof(m_bridgeAtom), m_bridgeAtom);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpBridgeAtoms);
        }

        public bool Equals(hkpBridgeAtoms? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

