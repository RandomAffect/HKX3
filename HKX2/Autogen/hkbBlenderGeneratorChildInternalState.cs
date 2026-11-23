using System;
using System.Xml.Linq;

namespace HKX2
{
    // hkbBlenderGeneratorChildInternalState Signatire: 0xff7327c0 size: 2 flags: FLAGS_NONE

    // m_isActive m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_syncNextFrame m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 1 flags: FLAGS_NONE enum: 
    public partial class hkbBlenderGeneratorChildInternalState : IHavokObject, IEquatable<hkbBlenderGeneratorChildInternalState?>
    {
        [field: HavokValueMember]
        public bool m_isActive { set; get; }
        [field: HavokValueMember]
        public bool m_syncNextFrame { set; get; }

        public virtual uint Signature { set; get; } = 0xff7327c0;

        public virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_isActive = br.ReadBoolean();
            m_syncNextFrame = br.ReadBoolean();
        }

        public virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteBoolean(m_isActive);
            bw.WriteBoolean(m_syncNextFrame);
        }

        public virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_isActive = xd.ReadBoolean(xe, nameof(m_isActive));
            m_syncNextFrame = xd.ReadBoolean(xe, nameof(m_syncNextFrame));
        }

        public virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteBoolean(xe, nameof(m_isActive), m_isActive);
            xs.WriteBoolean(xe, nameof(m_syncNextFrame), m_syncNextFrame);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbBlenderGeneratorChildInternalState);
        }

        public bool Equals(hkbBlenderGeneratorChildInternalState? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

