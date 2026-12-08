using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkxVertexDescription Signature: 0x2df6313d size: 16 flags: FLAGS_NONE

    // m_decls m_class: hkxVertexDescriptionElementDecl Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    internal partial class hkxVertexDescription : IHavokObject, IEquatable<hkxVertexDescription?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkxVertexDescriptionElementDecl> m_decls { set; get; } = Array.Empty<hkxVertexDescriptionElementDecl>();

        public virtual uint Signature { get; internal set; } = 0x2df6313d;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_decls = des.ReadClassArray<hkxVertexDescriptionElementDecl>(br, nameof(m_decls));
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteClassArray(bw, m_decls, nameof(m_decls));
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_decls = xd.ReadClassArray<hkxVertexDescriptionElementDecl>(xe, nameof(m_decls));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClassArray(xe, nameof(m_decls), m_decls);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkxVertexDescription);
        }

        public bool Equals(hkxVertexDescription? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

