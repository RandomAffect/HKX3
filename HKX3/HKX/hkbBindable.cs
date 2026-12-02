using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace HKX3
{
    // hkbBindable Signature: 0x2c1432d7 size: 48 flags: FLAGS_NONE

    // m_variableBindingSet m_class: hkbVariableBindingSet Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_cachedBindables m_class:  Type.TYPE_ARRAY Type.TYPE_VOID arrSize: 0 offset: 24 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_areBindablesCached m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 40 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkbBindable : hkReferencedObject, IEquatable<hkbBindable?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbVariableBindingSet? m_variableBindingSet { set; get; }
        private IList<object> m_cachedBindables { set; get; } = Array.Empty<object>();
        [field: HavokValueMember]
        private bool m_areBindablesCached { set; get; }

        public override uint Signature { get; internal set; } = 0x2c1432d7;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_variableBindingSet = des.ReadClassPointer<hkbVariableBindingSet>(br);
            des.ReadEmptyArray(br);
            m_areBindablesCached = br.ReadBoolean();
            br.Position += 7;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointer(bw, m_variableBindingSet);
            s.WriteVoidArray(bw);
            bw.WriteBoolean(m_areBindablesCached);
            bw.Position += 7;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_variableBindingSet = xd.ReadClassPointer<hkbVariableBindingSet>(xe, nameof(m_variableBindingSet));
            xd.ReadEmptyArray(xe, nameof(m_cachedBindables));
            m_areBindablesCached = xd.ReadBoolean(xe, nameof(m_areBindablesCached));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_variableBindingSet), m_variableBindingSet);
            xs.WriteEmptyArray(xe, nameof(m_cachedBindables));
            xs.WriteBoolean(xe, nameof(m_areBindablesCached), m_areBindablesCached);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbBindable);
        }

        public bool Equals(hkbBindable? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

