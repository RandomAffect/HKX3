using System;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpTriSampledHeightFieldBvTreeShape Signature: 0x58e1e585 size: 80 flags: FLAGS_NONE

    // m_childContainer m_class: hkpSingleShapeContainer Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 40 flags: FLAGS_NONE enum: 
    // m_childSize m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 56 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_wantAabbRejectionTest m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 60 flags: FLAGS_NONE enum: 
    // m_padding m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 12 offset: 61 flags: FLAGS_NONE enum: 
    public partial class hkpTriSampledHeightFieldBvTreeShape : hkpBvTreeShape, IEquatable<hkpTriSampledHeightFieldBvTreeShape?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpSingleShapeContainer m_childContainer { set; get; } = new();
        [field: HavokValueMember]
        private int m_childSize { set; get; }
        [field: HavokValueMember]
        public bool m_wantAabbRejectionTest { set; get; }
        [field: HavokValueMember]
        public FixedArray<byte> m_padding { get; } = new(12);

        public override uint Signature { set; get; } = 0x58e1e585;

        public override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_childContainer.Read(des, br);
            m_childSize = br.ReadInt32();
            m_wantAabbRejectionTest = br.ReadBoolean();
            m_padding.CopyFrom(des.ReadByteCStyleArray(br, 12), nameof(m_padding));
            br.Position += 7;
        }

        public override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            m_childContainer.Write(s, bw);
            bw.WriteInt32(m_childSize);
            bw.WriteBoolean(m_wantAabbRejectionTest);
            s.WriteByteCStyleArray(bw, m_padding.Storage);
            bw.Position += 7;
        }

        public override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_childContainer = xd.ReadClass<hkpSingleShapeContainer>(xe, nameof(m_childContainer));
            m_childSize = xd.ReadInt32(xe, nameof(m_childSize));
            m_wantAabbRejectionTest = xd.ReadBoolean(xe, nameof(m_wantAabbRejectionTest));
            m_padding.CopyFrom(xd.ReadByteCStyleArray(xe, nameof(m_padding), 12), nameof(m_padding));
        }

        public override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClass<hkpSingleShapeContainer>(xe, nameof(m_childContainer), m_childContainer);
            xs.WriteNumber(xe, nameof(m_childSize), m_childSize);
            xs.WriteBoolean(xe, nameof(m_wantAabbRejectionTest), m_wantAabbRejectionTest);
            xs.WriteNumberArray(xe, nameof(m_padding), m_padding.Storage, fixedLength: 12);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpTriSampledHeightFieldBvTreeShape);
        }

        public bool Equals(hkpTriSampledHeightFieldBvTreeShape? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

