using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpPhysicsData Signature: 0xc2a461e4 size: 40 flags: FLAGS_NONE

    // m_worldCinfo m_class: hkpWorldCinfo Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_systems m_class: hkpPhysicsSystem Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    public partial class hkpPhysicsData : hkReferencedObject, IEquatable<hkpPhysicsData?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpWorldCinfo? m_worldCinfo { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkpPhysicsSystem?> m_systems { set; get; } = Array.Empty<hkpPhysicsSystem?>();

        public override uint Signature { get; internal set; } = 0xc2a461e4;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_worldCinfo = des.ReadClassPointer<hkpWorldCinfo>(br);
            m_systems = des.ReadClassPointerArray<hkpPhysicsSystem>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointer(bw, m_worldCinfo);
            s.WriteClassPointerArray(bw, m_systems);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_worldCinfo = xd.ReadClassPointer<hkpWorldCinfo>(xe, nameof(m_worldCinfo));
            m_systems = xd.ReadClassPointerArray<hkpPhysicsSystem>(xe, nameof(m_systems));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_worldCinfo), m_worldCinfo);
            xs.WriteClassPointerArray(xe, nameof(m_systems), m_systems);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpPhysicsData);
        }

        public bool Equals(hkpPhysicsData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

