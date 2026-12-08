using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkbFootIkControlsModifierLeg Signature: 0x9e17091a size: 48 flags: FLAGS_NONE

    // m_groundPosition m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_ungroundedEvent m_class: hkbEventProperty Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_verticalError m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_hitSomething m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 36 flags: FLAGS_NONE enum: 
    // m_isPlantedMS m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 37 flags: FLAGS_NONE enum: 
    internal partial class hkbFootIkControlsModifierLeg : IHavokObject, IEquatable<hkbFootIkControlsModifierLeg?>
    {
        [field: HavokValueMember]
        public Vector4 m_groundPosition { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbEventProperty m_ungroundedEvent { set; get; } = new();
        [field: HavokValueMember]
        public float m_verticalError { set; get; }
        [field: HavokValueMember]
        public bool m_hitSomething { set; get; }
        [field: HavokValueMember]
        public bool m_isPlantedMS { set; get; }

        public virtual uint Signature { get; internal set; } = 0x9e17091a;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_groundPosition = br.ReadVector4();
            des.ReadInlineObject(br, m_ungroundedEvent, nameof(m_ungroundedEvent));
            m_verticalError = br.ReadSingle();
            m_hitSomething = br.ReadBoolean();
            m_isPlantedMS = br.ReadBoolean();
            br.Position += 10;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteVector4(m_groundPosition);
            s.WriteInlineObject(bw, m_ungroundedEvent, nameof(m_ungroundedEvent));
            bw.WriteSingle(m_verticalError);
            bw.WriteBoolean(m_hitSomething);
            bw.WriteBoolean(m_isPlantedMS);
            bw.Position += 10;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_groundPosition = xd.ReadVector4(xe, nameof(m_groundPosition));
            m_ungroundedEvent = xd.ReadClass<hkbEventProperty>(xe, nameof(m_ungroundedEvent));
            m_verticalError = xd.ReadSingle(xe, nameof(m_verticalError));
            m_hitSomething = xd.ReadBoolean(xe, nameof(m_hitSomething));
            m_isPlantedMS = xd.ReadBoolean(xe, nameof(m_isPlantedMS));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteVector4(xe, nameof(m_groundPosition), m_groundPosition);
            xs.WriteClass<hkbEventProperty>(xe, nameof(m_ungroundedEvent), m_ungroundedEvent);
            xs.WriteFloat(xe, nameof(m_verticalError), m_verticalError);
            xs.WriteBoolean(xe, nameof(m_hitSomething), m_hitSomething);
            xs.WriteBoolean(xe, nameof(m_isPlantedMS), m_isPlantedMS);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbFootIkControlsModifierLeg);
        }

        public bool Equals(hkbFootIkControlsModifierLeg? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

