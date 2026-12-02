using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbGetUpModifierInternalState Signature: 0xd84cad4a size: 32 flags: FLAGS_NONE

    // m_timeSinceBegin m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_timeStep m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 20 flags: FLAGS_NONE enum: 
    // m_initNextModify m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    public partial class hkbGetUpModifierInternalState : hkReferencedObject, IEquatable<hkbGetUpModifierInternalState?>
    {
        [field: HavokValueMember]
        public float m_timeSinceBegin { set; get; }
        [field: HavokValueMember]
        public float m_timeStep { set; get; }
        [field: HavokValueMember]
        public bool m_initNextModify { set; get; }

        public override uint Signature { get; internal set; } = 0xd84cad4a;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_timeSinceBegin = br.ReadSingle();
            m_timeStep = br.ReadSingle();
            m_initNextModify = br.ReadBoolean();
            br.Position += 7;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteSingle(m_timeSinceBegin);
            bw.WriteSingle(m_timeStep);
            bw.WriteBoolean(m_initNextModify);
            bw.Position += 7;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_timeSinceBegin = xd.ReadSingle(xe, nameof(m_timeSinceBegin));
            m_timeStep = xd.ReadSingle(xe, nameof(m_timeStep));
            m_initNextModify = xd.ReadBoolean(xe, nameof(m_initNextModify));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteFloat(xe, nameof(m_timeSinceBegin), m_timeSinceBegin);
            xs.WriteFloat(xe, nameof(m_timeStep), m_timeStep);
            xs.WriteBoolean(xe, nameof(m_initNextModify), m_initNextModify);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbGetUpModifierInternalState);
        }

        public bool Equals(hkbGetUpModifierInternalState? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

