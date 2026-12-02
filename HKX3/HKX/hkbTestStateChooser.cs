using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbTestStateChooser Signature: 0xc0fcc436 size: 32 flags: FLAGS_NONE

    // m_int m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_real m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 20 flags: FLAGS_NONE enum: 
    // m_string m_class:  Type.TYPE_STRINGPTR Type.TYPE_VOID arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    public partial class hkbTestStateChooser : hkbStateChooser, IEquatable<hkbTestStateChooser?>
    {
        [field: HavokValueMember]
        public int m_int { set; get; }
        [field: HavokValueMember]
        public float m_real { set; get; }
        [field: HavokValueMember]
        public string? m_string { set; get; } = "";

        public override uint Signature { get; internal set; } = 0xc0fcc436;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_int = br.ReadInt32();
            m_real = br.ReadSingle();
            m_string = des.ReadStringPointer(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteInt32(m_int);
            bw.WriteSingle(m_real);
            s.WriteStringPointer(bw, m_string);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_int = xd.ReadInt32(xe, nameof(m_int));
            m_real = xd.ReadSingle(xe, nameof(m_real));
            m_string = xd.ReadString(xe, nameof(m_string));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_int), m_int);
            xs.WriteFloat(xe, nameof(m_real), m_real);
            xs.WriteString(xe, nameof(m_string), m_string);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbTestStateChooser);
        }

        public bool Equals(hkbTestStateChooser? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

