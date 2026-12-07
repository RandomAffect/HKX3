using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbWorldFromModelModeData Signature: 0xa3af8783 size: 8 flags: FLAGS_NONE

    // m_poseMatchingBone0 m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_poseMatchingBone1 m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 2 flags: FLAGS_NONE enum: 
    // m_poseMatchingBone2 m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    // m_mode m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 6 flags: FLAGS_NONE enum: WorldFromModelMode
    internal partial class hkbWorldFromModelModeData : IHavokObject, IEquatable<hkbWorldFromModelModeData?>
    {
        [field: HavokValueMember]
        public short m_poseMatchingBone0 { set; get; }
        [field: HavokValueMember]
        public short m_poseMatchingBone1 { set; get; }
        [field: HavokValueMember]
        public short m_poseMatchingBone2 { set; get; }
        [field: HavokValueMember]
        public sbyte m_mode { set; get; }

        public virtual uint Signature { get; internal set; } = 0xa3af8783;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_poseMatchingBone0 = br.ReadInt16();
            m_poseMatchingBone1 = br.ReadInt16();
            m_poseMatchingBone2 = br.ReadInt16();
            m_mode = br.ReadSByte();
            br.Position += 1;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteInt16(m_poseMatchingBone0);
            bw.WriteInt16(m_poseMatchingBone1);
            bw.WriteInt16(m_poseMatchingBone2);
            bw.WriteSByte(m_mode);
            bw.Position += 1;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_poseMatchingBone0 = xd.ReadInt16(xe, nameof(m_poseMatchingBone0));
            m_poseMatchingBone1 = xd.ReadInt16(xe, nameof(m_poseMatchingBone1));
            m_poseMatchingBone2 = xd.ReadInt16(xe, nameof(m_poseMatchingBone2));
            m_mode = xd.ReadFlag<WorldFromModelMode, sbyte>(xe, nameof(m_mode));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_poseMatchingBone0), m_poseMatchingBone0);
            xs.WriteNumber(xe, nameof(m_poseMatchingBone1), m_poseMatchingBone1);
            xs.WriteNumber(xe, nameof(m_poseMatchingBone2), m_poseMatchingBone2);
            xs.WriteEnum<WorldFromModelMode, sbyte>(xe, nameof(m_mode), m_mode);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbWorldFromModelModeData);
        }

        public bool Equals(hkbWorldFromModelModeData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

