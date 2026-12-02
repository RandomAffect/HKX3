using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbContext Signature: 0xe0c4d4a7 size: 80 flags: FLAGS_NONE

    // m_character m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 0 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_behavior m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 8 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_nodeToIndexMap m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 16 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_eventQueue m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 24 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_sharedEventQueue m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 32 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_generatorOutputListener m_class: hkbGeneratorOutputListener Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 40 flags: FLAGS_NONE enum: 
    // m_eventTriggeredTransition m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 48 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_world m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 56 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_attachmentManager m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 64 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_animationCache m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 72 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkbContext : IHavokObject, IEquatable<hkbContext?>
    {
        private object? m_character { set; get; }
        private object? m_behavior { set; get; }
        private object? m_nodeToIndexMap { set; get; }
        private object? m_eventQueue { set; get; }
        private object? m_sharedEventQueue { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbGeneratorOutputListener? m_generatorOutputListener { set; get; }
        [field: HavokValueMember]
        private bool m_eventTriggeredTransition { set; get; }
        private object? m_world { set; get; }
        private object? m_attachmentManager { set; get; }
        private object? m_animationCache { set; get; }

        public virtual uint Signature { get; internal set; } = 0xe0c4d4a7;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadEmptyPointer(br);
            des.ReadEmptyPointer(br);
            des.ReadEmptyPointer(br);
            des.ReadEmptyPointer(br);
            des.ReadEmptyPointer(br);
            m_generatorOutputListener = des.ReadClassPointer<hkbGeneratorOutputListener>(br);
            m_eventTriggeredTransition = br.ReadBoolean();
            br.Position += 7;
            des.ReadEmptyPointer(br);
            des.ReadEmptyPointer(br);
            des.ReadEmptyPointer(br);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteVoidPointer(bw);
            s.WriteVoidPointer(bw);
            s.WriteVoidPointer(bw);
            s.WriteVoidPointer(bw);
            s.WriteVoidPointer(bw);
            s.WriteClassPointer(bw, m_generatorOutputListener);
            bw.WriteBoolean(m_eventTriggeredTransition);
            bw.Position += 7;
            s.WriteVoidPointer(bw);
            s.WriteVoidPointer(bw);
            s.WriteVoidPointer(bw);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            xd.ReadEmptyPointer(xe, nameof(m_character));
            xd.ReadEmptyPointer(xe, nameof(m_behavior));
            xd.ReadEmptyPointer(xe, nameof(m_nodeToIndexMap));
            xd.ReadEmptyPointer(xe, nameof(m_eventQueue));
            xd.ReadEmptyPointer(xe, nameof(m_sharedEventQueue));
            m_generatorOutputListener = xd.ReadClassPointer<hkbGeneratorOutputListener>(xe, nameof(m_generatorOutputListener));
            m_eventTriggeredTransition = xd.ReadBoolean(xe, nameof(m_eventTriggeredTransition));
            xd.ReadEmptyPointer(xe, nameof(m_world));
            xd.ReadEmptyPointer(xe, nameof(m_attachmentManager));
            xd.ReadEmptyPointer(xe, nameof(m_animationCache));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteEmptyPointer(xe, nameof(m_character));
            xs.WriteEmptyPointer(xe, nameof(m_behavior));
            xs.WriteEmptyPointer(xe, nameof(m_nodeToIndexMap));
            xs.WriteEmptyPointer(xe, nameof(m_eventQueue));
            xs.WriteEmptyPointer(xe, nameof(m_sharedEventQueue));
            xs.WriteClassPointer(xe, nameof(m_generatorOutputListener), m_generatorOutputListener);
            xs.WriteBoolean(xe, nameof(m_eventTriggeredTransition), m_eventTriggeredTransition);
            xs.WriteEmptyPointer(xe, nameof(m_world));
            xs.WriteEmptyPointer(xe, nameof(m_attachmentManager));
            xs.WriteEmptyPointer(xe, nameof(m_animationCache));
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbContext);
        }

        public bool Equals(hkbContext? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

