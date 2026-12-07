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
    internal partial class hkbContext : IHavokObject, IEquatable<hkbContext?>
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

        /// \brief Names the ignored pointer slots starting at m_character in serialization order.
        private static readonly string[] s_ignoredPointersBeforeGeneratorOutputListener =
        [
            nameof(m_character),
            nameof(m_behavior),
            nameof(m_nodeToIndexMap),
            nameof(m_eventQueue),
            nameof(m_sharedEventQueue),
        ];

        /// \brief Names the ignored pointer slots starting at m_world in serialization order.
        private static readonly string[] s_ignoredPointersAfterEventTriggeredTransition =
        [
            nameof(m_world),
            nameof(m_attachmentManager),
            nameof(m_animationCache),
        ];

        public virtual uint Signature { get; internal set; } = 0xe0c4d4a7;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            foreach (var _ in s_ignoredPointersBeforeGeneratorOutputListener)
                des.ReadEmptyPointer(br);
            m_generatorOutputListener = des.ReadClassPointer<hkbGeneratorOutputListener>(br);
            m_eventTriggeredTransition = br.ReadBoolean();
            br.Position += 7;
            foreach (var _ in s_ignoredPointersAfterEventTriggeredTransition)
                des.ReadEmptyPointer(br);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            foreach (var _ in s_ignoredPointersBeforeGeneratorOutputListener)
                s.WriteVoidPointer(bw);
            s.WriteClassPointer(bw, m_generatorOutputListener);
            bw.WriteBoolean(m_eventTriggeredTransition);
            bw.Position += 7;
            foreach (var _ in s_ignoredPointersAfterEventTriggeredTransition)
                s.WriteVoidPointer(bw);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            foreach (var name in s_ignoredPointersBeforeGeneratorOutputListener)
                xd.ReadEmptyPointer(xe, name);
            m_generatorOutputListener = xd.ReadClassPointer<hkbGeneratorOutputListener>(xe, nameof(m_generatorOutputListener));
            m_eventTriggeredTransition = xd.ReadBoolean(xe, nameof(m_eventTriggeredTransition));
            foreach (var name in s_ignoredPointersAfterEventTriggeredTransition)
                xd.ReadEmptyPointer(xe, name);
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            foreach (var name in s_ignoredPointersBeforeGeneratorOutputListener)
                xs.WriteEmptyPointer(xe, name);
            xs.WriteClassPointer(xe, nameof(m_generatorOutputListener), m_generatorOutputListener);
            xs.WriteBoolean(xe, nameof(m_eventTriggeredTransition), m_eventTriggeredTransition);
            foreach (var name in s_ignoredPointersAfterEventTriggeredTransition)
                xs.WriteEmptyPointer(xe, name);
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

