using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkaSkeletonLocalFrameOnBone Signature: 0x52e8043 size: 16 flags: FLAGS_NONE

    // m_localFrame m_class: hkLocalFrame Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_boneIndex m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    internal partial class hkaSkeletonLocalFrameOnBone : IHavokObject, IEquatable<hkaSkeletonLocalFrameOnBone?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkLocalFrame? m_localFrame { set; get; }
        [field: HavokValueMember]
        public int m_boneIndex { set; get; }

        public virtual uint Signature { get; internal set; } = 0x52e8043;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_localFrame = des.ReadClassPointer<hkLocalFrame>(br);
            m_boneIndex = br.ReadInt32();
            br.Position += 4;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteClassPointer(bw, m_localFrame);
            bw.WriteInt32(m_boneIndex);
            bw.Position += 4;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_localFrame = xd.ReadClassPointer<hkLocalFrame>(xe, nameof(m_localFrame));
            m_boneIndex = xd.ReadInt32(xe, nameof(m_boneIndex));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClassPointer(xe, nameof(m_localFrame), m_localFrame);
            xs.WriteNumber(xe, nameof(m_boneIndex), m_boneIndex);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkaSkeletonLocalFrameOnBone);
        }

        public bool Equals(hkaSkeletonLocalFrameOnBone? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

