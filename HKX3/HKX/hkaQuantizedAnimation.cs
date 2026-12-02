using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkaQuantizedAnimation Signature: 0x3920f053 size: 88 flags: FLAGS_NONE

    // m_data m_class:  Type.TYPE_ARRAY Type.TYPE_UINT8 arrSize: 0 offset: 56 flags: FLAGS_NONE enum: 
    // m_endian m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 72 flags: FLAGS_NONE enum: 
    // m_skeleton m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 80 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkaQuantizedAnimation : hkaAnimation, IEquatable<hkaQuantizedAnimation?>
    {
        [field: HavokValueMember]
        public IList<byte> m_data { set; get; } = Array.Empty<byte>();
        [field: HavokValueMember]
        public uint m_endian { set; get; }
        private object? m_skeleton { set; get; }

        public override uint Signature { get; internal set; } = 0x3920f053;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_data = des.ReadByteArray(br);
            m_endian = br.ReadUInt32();
            br.Position += 4;
            des.ReadEmptyPointer(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteByteArray(bw, m_data);
            bw.WriteUInt32(m_endian);
            bw.Position += 4;
            s.WriteVoidPointer(bw);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_data = xd.ReadByteArray(xe, nameof(m_data));
            m_endian = xd.ReadUInt32(xe, nameof(m_endian));
            xd.ReadEmptyPointer(xe, nameof(m_skeleton));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumberArray(xe, nameof(m_data), m_data);
            xs.WriteNumber(xe, nameof(m_endian), m_endian);
            xs.WriteEmptyPointer(xe, nameof(m_skeleton));
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkaQuantizedAnimation);
        }

        public bool Equals(hkaQuantizedAnimation? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

