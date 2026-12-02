using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkbProjectData Signature: 0x13a39ba7 size: 48 flags: FLAGS_NONE

    // m_worldUpWS m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_stringData m_class: hkbProjectStringData Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_defaultEventMode m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 40 flags: FLAGS_NONE enum: EventMode
    public partial class hkbProjectData : hkReferencedObject, IEquatable<hkbProjectData?>
    {
        [field: HavokValueMember]
        public Vector4 m_worldUpWS { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbProjectStringData? m_stringData { set; get; }
        [field: HavokValueMember]
        public sbyte m_defaultEventMode { set; get; }

        public override uint Signature { get; internal set; } = 0x13a39ba7;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_worldUpWS = br.ReadVector4();
            m_stringData = des.ReadClassPointer<hkbProjectStringData>(br);
            m_defaultEventMode = br.ReadSByte();
            br.Position += 7;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteVector4(m_worldUpWS);
            s.WriteClassPointer(bw, m_stringData);
            bw.WriteSByte(m_defaultEventMode);
            bw.Position += 7;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_worldUpWS = xd.ReadVector4(xe, nameof(m_worldUpWS));
            m_stringData = xd.ReadClassPointer<hkbProjectStringData>(xe, nameof(m_stringData));
            m_defaultEventMode = xd.ReadFlag<EventMode, sbyte>(xe, nameof(m_defaultEventMode));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteVector4(xe, nameof(m_worldUpWS), m_worldUpWS);
            xs.WriteClassPointer(xe, nameof(m_stringData), m_stringData);
            xs.WriteEnum<EventMode, sbyte>(xe, nameof(m_defaultEventMode), m_defaultEventMode);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbProjectData);
        }

        public bool Equals(hkbProjectData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

