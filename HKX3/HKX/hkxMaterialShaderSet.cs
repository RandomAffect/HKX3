using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkxMaterialShaderSet Signature: 0x154650f3 size: 32 flags: FLAGS_NONE

    // m_shaders m_class: hkxMaterialShader Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkxMaterialShaderSet : hkReferencedObject, IEquatable<hkxMaterialShaderSet?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkxMaterialShader?> m_shaders { set; get; } = Array.Empty<hkxMaterialShader?>();

        public override uint Signature { get; internal set; } = 0x154650f3;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_shaders = des.ReadClassPointerArray<hkxMaterialShader>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointerArray(bw, m_shaders);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_shaders = xd.ReadClassPointerArray<hkxMaterialShader>(xe, nameof(m_shaders));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointerArray(xe, nameof(m_shaders), m_shaders);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkxMaterialShaderSet);
        }

        public bool Equals(hkxMaterialShaderSet? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

