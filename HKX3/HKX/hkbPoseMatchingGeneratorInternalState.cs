using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbPoseMatchingGeneratorInternalState Signature: 0x552d9dd4 size: 40 flags: FLAGS_NONE

    // m_currentMatch m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_bestMatch m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 20 flags: FLAGS_NONE enum: 
    // m_timeSinceBetterMatch m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_error m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 28 flags: FLAGS_NONE enum: 
    // m_resetCurrentMatchLocalTime m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    public partial class hkbPoseMatchingGeneratorInternalState : hkReferencedObject, IEquatable<hkbPoseMatchingGeneratorInternalState?>
    {
        [field: HavokValueMember]
        public int m_currentMatch { set; get; }
        [field: HavokValueMember]
        public int m_bestMatch { set; get; }
        [field: HavokValueMember]
        public float m_timeSinceBetterMatch { set; get; }
        [field: HavokValueMember]
        public float m_error { set; get; }
        [field: HavokValueMember]
        public bool m_resetCurrentMatchLocalTime { set; get; }

        public override uint Signature { get; internal set; } = 0x552d9dd4;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_currentMatch = br.ReadInt32();
            m_bestMatch = br.ReadInt32();
            m_timeSinceBetterMatch = br.ReadSingle();
            m_error = br.ReadSingle();
            m_resetCurrentMatchLocalTime = br.ReadBoolean();
            br.Position += 7;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteInt32(m_currentMatch);
            bw.WriteInt32(m_bestMatch);
            bw.WriteSingle(m_timeSinceBetterMatch);
            bw.WriteSingle(m_error);
            bw.WriteBoolean(m_resetCurrentMatchLocalTime);
            bw.Position += 7;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_currentMatch = xd.ReadInt32(xe, nameof(m_currentMatch));
            m_bestMatch = xd.ReadInt32(xe, nameof(m_bestMatch));
            m_timeSinceBetterMatch = xd.ReadSingle(xe, nameof(m_timeSinceBetterMatch));
            m_error = xd.ReadSingle(xe, nameof(m_error));
            m_resetCurrentMatchLocalTime = xd.ReadBoolean(xe, nameof(m_resetCurrentMatchLocalTime));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_currentMatch), m_currentMatch);
            xs.WriteNumber(xe, nameof(m_bestMatch), m_bestMatch);
            xs.WriteFloat(xe, nameof(m_timeSinceBetterMatch), m_timeSinceBetterMatch);
            xs.WriteFloat(xe, nameof(m_error), m_error);
            xs.WriteBoolean(xe, nameof(m_resetCurrentMatchLocalTime), m_resetCurrentMatchLocalTime);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbPoseMatchingGeneratorInternalState);
        }

        public bool Equals(hkbPoseMatchingGeneratorInternalState? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

