using System;
using System.Xml.Linq;

namespace HKX3
{
    // BSIStateManagerModifierBSIStateManagerStateListener Signature: 0x99463586 size: 24 flags: FLAGS_NONE

    // m_pStateManager m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 16 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class BSIStateManagerModifierBSIStateManagerStateListener : hkbStateListener, IEquatable<BSIStateManagerModifierBSIStateManagerStateListener?>
    {
        private object? m_pStateManager { set; get; }

        public override uint Signature { get; internal set; } = 0x99463586;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            des.ReadEmptyPointer(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteVoidPointer(bw);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            xd.ReadEmptyPointer(xe, nameof(m_pStateManager));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteEmptyPointer(xe, nameof(m_pStateManager));
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as BSIStateManagerModifierBSIStateManagerStateListener);
        }

        public bool Equals(BSIStateManagerModifierBSIStateManagerStateListener? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

