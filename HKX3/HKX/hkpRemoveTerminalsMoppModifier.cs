using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpRemoveTerminalsMoppModifier Signature: 0x91367f03 size: 48 flags: FLAGS_NONE

    // m_removeInfo m_class:  Type.TYPE_ARRAY Type.TYPE_UINT32 arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_tempShapesToRemove m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 40 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkpRemoveTerminalsMoppModifier : hkReferencedObject, IEquatable<hkpRemoveTerminalsMoppModifier?>
    {
        [field: HavokValueMember]
        public IList<uint> m_removeInfo { set; get; } = Array.Empty<uint>();
        private object? m_tempShapesToRemove { set; get; }

        public override uint Signature { get; internal set; } = 0x91367f03;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            br.Position += 8;
            m_removeInfo = des.ReadUInt32Array(br);
            des.ReadEmptyPointer(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.Position += 8;
            s.WriteUInt32Array(bw, m_removeInfo);
            s.WriteVoidPointer(bw);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_removeInfo = xd.ReadUInt32Array(xe, nameof(m_removeInfo));
            xd.ReadEmptyPointer(xe, nameof(m_tempShapesToRemove));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumberArray(xe, nameof(m_removeInfo), m_removeInfo);
            xs.WriteEmptyPointer(xe, nameof(m_tempShapesToRemove));
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpRemoveTerminalsMoppModifier);
        }

        public bool Equals(hkpRemoveTerminalsMoppModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

