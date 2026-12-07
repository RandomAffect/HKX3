using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbFootIkGains Signature: 0xa681b7f0 size: 48 flags: FLAGS_NONE

    // m_onOffGain m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_groundAscendingGain m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    // m_groundDescendingGain m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_footPlantedGain m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 12 flags: FLAGS_NONE enum: 
    // m_footRaisedGain m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_footUnlockGain m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 20 flags: FLAGS_NONE enum: 
    // m_worldFromModelFeedbackGain m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_errorUpDownBias m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 28 flags: FLAGS_NONE enum: 
    // m_alignWorldFromModelGain m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_hipOrientationGain m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 36 flags: FLAGS_NONE enum: 
    // m_maxKneeAngleDifference m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 40 flags: FLAGS_NONE enum: 
    // m_ankleOrientationGain m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 44 flags: FLAGS_NONE enum: 
    internal partial class hkbFootIkGains : IHavokObject, IEquatable<hkbFootIkGains?>
    {
        [field: HavokValueMember]
        public float m_onOffGain { set; get; }
        [field: HavokValueMember]
        public float m_groundAscendingGain { set; get; }
        [field: HavokValueMember]
        public float m_groundDescendingGain { set; get; }
        [field: HavokValueMember]
        public float m_footPlantedGain { set; get; }
        [field: HavokValueMember]
        public float m_footRaisedGain { set; get; }
        [field: HavokValueMember]
        public float m_footUnlockGain { set; get; }
        [field: HavokValueMember]
        public float m_worldFromModelFeedbackGain { set; get; }
        [field: HavokValueMember]
        public float m_errorUpDownBias { set; get; }
        [field: HavokValueMember]
        public float m_alignWorldFromModelGain { set; get; }
        [field: HavokValueMember]
        public float m_hipOrientationGain { set; get; }
        [field: HavokValueMember]
        public float m_maxKneeAngleDifference { set; get; }
        [field: HavokValueMember]
        public float m_ankleOrientationGain { set; get; }

        public virtual uint Signature { get; internal set; } = 0xa681b7f0;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_onOffGain = br.ReadSingle();
            m_groundAscendingGain = br.ReadSingle();
            m_groundDescendingGain = br.ReadSingle();
            m_footPlantedGain = br.ReadSingle();
            m_footRaisedGain = br.ReadSingle();
            m_footUnlockGain = br.ReadSingle();
            m_worldFromModelFeedbackGain = br.ReadSingle();
            m_errorUpDownBias = br.ReadSingle();
            m_alignWorldFromModelGain = br.ReadSingle();
            m_hipOrientationGain = br.ReadSingle();
            m_maxKneeAngleDifference = br.ReadSingle();
            m_ankleOrientationGain = br.ReadSingle();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteSingle(m_onOffGain);
            bw.WriteSingle(m_groundAscendingGain);
            bw.WriteSingle(m_groundDescendingGain);
            bw.WriteSingle(m_footPlantedGain);
            bw.WriteSingle(m_footRaisedGain);
            bw.WriteSingle(m_footUnlockGain);
            bw.WriteSingle(m_worldFromModelFeedbackGain);
            bw.WriteSingle(m_errorUpDownBias);
            bw.WriteSingle(m_alignWorldFromModelGain);
            bw.WriteSingle(m_hipOrientationGain);
            bw.WriteSingle(m_maxKneeAngleDifference);
            bw.WriteSingle(m_ankleOrientationGain);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_onOffGain = xd.ReadSingle(xe, nameof(m_onOffGain));
            m_groundAscendingGain = xd.ReadSingle(xe, nameof(m_groundAscendingGain));
            m_groundDescendingGain = xd.ReadSingle(xe, nameof(m_groundDescendingGain));
            m_footPlantedGain = xd.ReadSingle(xe, nameof(m_footPlantedGain));
            m_footRaisedGain = xd.ReadSingle(xe, nameof(m_footRaisedGain));
            m_footUnlockGain = xd.ReadSingle(xe, nameof(m_footUnlockGain));
            m_worldFromModelFeedbackGain = xd.ReadSingle(xe, nameof(m_worldFromModelFeedbackGain));
            m_errorUpDownBias = xd.ReadSingle(xe, nameof(m_errorUpDownBias));
            m_alignWorldFromModelGain = xd.ReadSingle(xe, nameof(m_alignWorldFromModelGain));
            m_hipOrientationGain = xd.ReadSingle(xe, nameof(m_hipOrientationGain));
            m_maxKneeAngleDifference = xd.ReadSingle(xe, nameof(m_maxKneeAngleDifference));
            m_ankleOrientationGain = xd.ReadSingle(xe, nameof(m_ankleOrientationGain));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteFloat(xe, nameof(m_onOffGain), m_onOffGain);
            xs.WriteFloat(xe, nameof(m_groundAscendingGain), m_groundAscendingGain);
            xs.WriteFloat(xe, nameof(m_groundDescendingGain), m_groundDescendingGain);
            xs.WriteFloat(xe, nameof(m_footPlantedGain), m_footPlantedGain);
            xs.WriteFloat(xe, nameof(m_footRaisedGain), m_footRaisedGain);
            xs.WriteFloat(xe, nameof(m_footUnlockGain), m_footUnlockGain);
            xs.WriteFloat(xe, nameof(m_worldFromModelFeedbackGain), m_worldFromModelFeedbackGain);
            xs.WriteFloat(xe, nameof(m_errorUpDownBias), m_errorUpDownBias);
            xs.WriteFloat(xe, nameof(m_alignWorldFromModelGain), m_alignWorldFromModelGain);
            xs.WriteFloat(xe, nameof(m_hipOrientationGain), m_hipOrientationGain);
            xs.WriteFloat(xe, nameof(m_maxKneeAngleDifference), m_maxKneeAngleDifference);
            xs.WriteFloat(xe, nameof(m_ankleOrientationGain), m_ankleOrientationGain);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbFootIkGains);
        }

        public bool Equals(hkbFootIkGains? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

