using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbGeneratorSyncInfo Signature: 0xa3c341f8 size: 80 flags: FLAGS_NONE

    // m_syncPoints m_class: hkbGeneratorSyncInfoSyncPoint Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 8 offset: 0 flags: FLAGS_NONE enum: 
    // m_baseFrequency m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 64 flags: FLAGS_NONE enum: 
    // m_localTime m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 68 flags: FLAGS_NONE enum: 
    // m_playbackSpeed m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 72 flags: FLAGS_NONE enum: 
    // m_numSyncPoints m_class:  Type.TYPE_INT8 Type.TYPE_VOID arrSize: 0 offset: 76 flags: FLAGS_NONE enum: 
    // m_isCyclic m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 77 flags: FLAGS_NONE enum: 
    // m_isMirrored m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 78 flags: FLAGS_NONE enum: 
    // m_isAdditive m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 79 flags: FLAGS_NONE enum: 
    public partial class hkbGeneratorSyncInfo : IHavokObject, IEquatable<hkbGeneratorSyncInfo?>
    {
        private const int SyncPointCount = 8;

        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public FixedArray<hkbGeneratorSyncInfoSyncPoint> m_syncPoints { get; } =
            new(SyncPointCount, static () => new hkbGeneratorSyncInfoSyncPoint());
        [field: HavokValueMember]
        public float m_baseFrequency { set; get; }
        [field: HavokValueMember]
        public float m_localTime { set; get; }
        [field: HavokValueMember]
        public float m_playbackSpeed { set; get; }
        [field: HavokValueMember]
        public sbyte m_numSyncPoints { set; get; }
        [field: HavokValueMember]
        public bool m_isCyclic { set; get; }
        [field: HavokValueMember]
        public bool m_isMirrored { set; get; }
        [field: HavokValueMember]
        public bool m_isAdditive { set; get; }

        public virtual uint Signature { get; internal set; } = 0xa3c341f8;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadStructCStyleArray<hkbGeneratorSyncInfoSyncPoint>(br, m_syncPoints.Storage);
            br.Position += 8;
            m_baseFrequency = br.ReadSingle();
            m_localTime = br.ReadSingle();
            m_playbackSpeed = br.ReadSingle();
            m_numSyncPoints = br.ReadSByte();
            m_isCyclic = br.ReadBoolean();
            m_isMirrored = br.ReadBoolean();
            m_isAdditive = br.ReadBoolean();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteStructCStyleArray(bw, m_syncPoints.Storage, nameof(m_syncPoints));
            bw.Position += 8;
            bw.WriteSingle(m_baseFrequency);
            bw.WriteSingle(m_localTime);
            bw.WriteSingle(m_playbackSpeed);
            bw.WriteSByte(m_numSyncPoints);
            bw.WriteBoolean(m_isCyclic);
            bw.WriteBoolean(m_isMirrored);
            bw.WriteBoolean(m_isAdditive);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            xd.ReadClassCStyleArray<hkbGeneratorSyncInfoSyncPoint>(xe, nameof(m_syncPoints), m_syncPoints.Storage);
            m_baseFrequency = xd.ReadSingle(xe, nameof(m_baseFrequency));
            m_localTime = xd.ReadSingle(xe, nameof(m_localTime));
            m_playbackSpeed = xd.ReadSingle(xe, nameof(m_playbackSpeed));
            m_numSyncPoints = xd.ReadSByte(xe, nameof(m_numSyncPoints));
            m_isCyclic = xd.ReadBoolean(xe, nameof(m_isCyclic));
            m_isMirrored = xd.ReadBoolean(xe, nameof(m_isMirrored));
            m_isAdditive = xd.ReadBoolean(xe, nameof(m_isAdditive));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClassArray(xe, nameof(m_syncPoints), m_syncPoints.Storage, fixedLength: SyncPointCount);
            xs.WriteFloat(xe, nameof(m_baseFrequency), m_baseFrequency);
            xs.WriteFloat(xe, nameof(m_localTime), m_localTime);
            xs.WriteFloat(xe, nameof(m_playbackSpeed), m_playbackSpeed);
            xs.WriteNumber(xe, nameof(m_numSyncPoints), m_numSyncPoints);
            xs.WriteBoolean(xe, nameof(m_isCyclic), m_isCyclic);
            xs.WriteBoolean(xe, nameof(m_isMirrored), m_isMirrored);
            xs.WriteBoolean(xe, nameof(m_isAdditive), m_isAdditive);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbGeneratorSyncInfo);
        }

        public bool Equals(hkbGeneratorSyncInfo? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

