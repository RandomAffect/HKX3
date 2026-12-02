using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace HKX3
{
    // hkpFirstPersonGun Signature: 0x852ab70b size: 56 flags: FLAGS_NONE

    // m_type m_class:  Type.TYPE_ENUM Type.TYPE_UINT8 arrSize: 0 offset: 16 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_name m_class:  Type.TYPE_STRINGPTR Type.TYPE_VOID arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_keyboardKey m_class:  Type.TYPE_ENUM Type.TYPE_UINT8 arrSize: 0 offset: 32 flags: FLAGS_NONE enum: KeyboardKey
    // m_listeners m_class:  Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 40 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkpFirstPersonGun : hkReferencedObject, IEquatable<hkpFirstPersonGun?>
    {
        [field: HavokValueMember]
        private byte m_type { set; get; }
        [field: HavokValueMember]
        public string? m_name { set; get; } = "";
        [field: HavokValueMember]
        public byte m_keyboardKey { set; get; }
        private IList<object> m_listeners { set; get; } = Array.Empty<object>();

        public override uint Signature { get; internal set; } = 0x852ab70b;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_type = br.ReadByte();
            br.Position += 7;
            m_name = des.ReadStringPointer(br);
            m_keyboardKey = br.ReadByte();
            br.Position += 7;
            des.ReadEmptyArray(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteByte(m_type);
            bw.Position += 7;
            s.WriteStringPointer(bw, m_name);
            bw.WriteByte(m_keyboardKey);
            bw.Position += 7;
            s.WriteVoidArray(bw);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_type = xd.ReadByte(xe, nameof(m_type));
            m_name = xd.ReadString(xe, nameof(m_name));
            m_keyboardKey = xd.ReadFlag<KeyboardKey, byte>(xe, nameof(m_keyboardKey));
            xd.ReadEmptyArray(xe, nameof(m_listeners));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_type), m_type);
            xs.WriteString(xe, nameof(m_name), m_name);
            xs.WriteEnum<KeyboardKey, byte>(xe, nameof(m_keyboardKey), m_keyboardKey);
            xs.WriteEmptyArray(xe, nameof(m_listeners));
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpFirstPersonGun);
        }

        public bool Equals(hkpFirstPersonGun? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

