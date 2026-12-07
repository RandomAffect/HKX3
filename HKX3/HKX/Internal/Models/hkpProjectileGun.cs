using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace HKX3
{
    // hkpProjectileGun Signature: 0xb4f30148 size: 104 flags: FLAGS_NONE

    // m_maxProjectiles m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 56 flags: FLAGS_NONE enum: 
    // m_reloadTime m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 60 flags: FLAGS_NONE enum: 
    // m_reload m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 64 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_projectiles m_class:  Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 72 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_world m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 88 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_destructionWorld m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 96 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    internal partial class hkpProjectileGun : hkpFirstPersonGun, IEquatable<hkpProjectileGun?>
    {
        [field: HavokValueMember]
        public int m_maxProjectiles { set; get; }
        [field: HavokValueMember]
        public float m_reloadTime { set; get; }
        [field: HavokValueMember]
        private float m_reload { set; get; }
        private IList<object> m_projectiles { set; get; } = Array.Empty<object>();
        private object? m_world { set; get; }
        private object? m_destructionWorld { set; get; }

        /// \brief Lists the ignored projectiles array and world pointers in serialization order.
        private static readonly (string Name, bool IsArray)[] s_ignoredProjectileAndWorldSlots =
        [
            (nameof(m_projectiles), IsArray: true),
            (nameof(m_world), IsArray: false),
            (nameof(m_destructionWorld), IsArray: false),
        ];

        public override uint Signature { get; internal set; } = 0xb4f30148;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_maxProjectiles = br.ReadInt32();
            m_reloadTime = br.ReadSingle();
            m_reload = br.ReadSingle();
            br.Position += 4;
            des.ReadIgnoredSlots(br, s_ignoredProjectileAndWorldSlots);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteInt32(m_maxProjectiles);
            bw.WriteSingle(m_reloadTime);
            bw.WriteSingle(m_reload);
            bw.Position += 4;
            s.WriteIgnoredSlots(bw, s_ignoredProjectileAndWorldSlots);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_maxProjectiles = xd.ReadInt32(xe, nameof(m_maxProjectiles));
            m_reloadTime = xd.ReadSingle(xe, nameof(m_reloadTime));
            m_reload = xd.ReadSingle(xe, nameof(m_reload));
            xd.ReadIgnoredSlots(xe, s_ignoredProjectileAndWorldSlots);
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_maxProjectiles), m_maxProjectiles);
            xs.WriteFloat(xe, nameof(m_reloadTime), m_reloadTime);
            xs.WriteFloat(xe, nameof(m_reload), m_reload);
            xs.WriteIgnoredSlots(xe, s_ignoredProjectileAndWorldSlots);
        }

        public bool Equals(hkpProjectileGun? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

