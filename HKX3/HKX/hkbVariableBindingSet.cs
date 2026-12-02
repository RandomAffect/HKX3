using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkbVariableBindingSet Signature: 0x338ad4ff size: 40 flags: FLAGS_NONE

    // m_bindings m_class: hkbVariableBindingSetBinding Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_indexOfBindingToEnable m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_hasOutputBinding m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 36 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkbVariableBindingSet : hkReferencedObject, IEquatable<hkbVariableBindingSet?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkbVariableBindingSetBinding> m_bindings { set; get; } = Array.Empty<hkbVariableBindingSetBinding>();
        [field: HavokValueMember]
        public int m_indexOfBindingToEnable { set; get; }
        [field: HavokValueMember]
        private bool m_hasOutputBinding { set; get; }

        public override uint Signature { get; internal set; } = 0x338ad4ff;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_bindings = des.ReadClassArray<hkbVariableBindingSetBinding>(br);
            m_indexOfBindingToEnable = br.ReadInt32();
            m_hasOutputBinding = br.ReadBoolean();
            br.Position += 3;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassArray(bw, m_bindings, nameof(m_bindings));
            bw.WriteInt32(m_indexOfBindingToEnable);
            bw.WriteBoolean(m_hasOutputBinding);
            bw.Position += 3;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_bindings = xd.ReadClassArray<hkbVariableBindingSetBinding>(xe, nameof(m_bindings));
            m_indexOfBindingToEnable = xd.ReadInt32(xe, nameof(m_indexOfBindingToEnable));
            m_hasOutputBinding = xd.ReadBoolean(xe, nameof(m_hasOutputBinding));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassArray(xe, nameof(m_bindings), m_bindings);
            xs.WriteNumber(xe, nameof(m_indexOfBindingToEnable), m_indexOfBindingToEnable);
            xs.WriteBoolean(xe, nameof(m_hasOutputBinding), m_hasOutputBinding);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbVariableBindingSet);
        }

        public bool Equals(hkbVariableBindingSet? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

