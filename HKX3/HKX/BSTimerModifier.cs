using System;
using System.Xml.Linq;

namespace HKX3
{
    // BSTimerModifier Signature: 0x531f3292 size: 112 flags: FLAGS_NONE

    // m_alarmTimeSeconds m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_alarmEvent m_class: hkbEventProperty Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 88 flags: FLAGS_NONE enum: 
    // m_resetAlarm m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 104 flags: FLAGS_NONE enum: 
    // m_secondsElapsed m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 108 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class BSTimerModifier : hkbModifier, IEquatable<BSTimerModifier?>
    {
        [field: HavokValueMember]
        public float m_alarmTimeSeconds { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbEventProperty m_alarmEvent { set; get; } = new();
        [field: HavokValueMember]
        public bool m_resetAlarm { set; get; }
        [field: HavokValueMember]
        private float m_secondsElapsed { set; get; }

        public override uint Signature { get; internal set; } = 0x531f3292;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_alarmTimeSeconds = br.ReadSingle();
            br.Position += 4;
            m_alarmEvent.Read(des, br);
            m_resetAlarm = br.ReadBoolean();
            br.Position += 3;
            m_secondsElapsed = br.ReadSingle();
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteSingle(m_alarmTimeSeconds);
            bw.Position += 4;
            m_alarmEvent.Write(s, bw);
            bw.WriteBoolean(m_resetAlarm);
            bw.Position += 3;
            bw.WriteSingle(m_secondsElapsed);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_alarmTimeSeconds = xd.ReadSingle(xe, nameof(m_alarmTimeSeconds));
            m_alarmEvent = xd.ReadClass<hkbEventProperty>(xe, nameof(m_alarmEvent));
            m_resetAlarm = xd.ReadBoolean(xe, nameof(m_resetAlarm));
            m_secondsElapsed = xd.ReadSingle(xe, nameof(m_secondsElapsed));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteFloat(xe, nameof(m_alarmTimeSeconds), m_alarmTimeSeconds);
            xs.WriteClass<hkbEventProperty>(xe, nameof(m_alarmEvent), m_alarmEvent);
            xs.WriteBoolean(xe, nameof(m_resetAlarm), m_resetAlarm);
            xs.WriteFloat(xe, nameof(m_secondsElapsed), m_secondsElapsed);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as BSTimerModifier);
        }

        public bool Equals(BSTimerModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

