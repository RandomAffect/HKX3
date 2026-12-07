using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbEvaluateExpressionModifierInternalExpressionData Signature: 0xb8686f6b size: 2 flags: FLAGS_NONE

    // m_raisedEvent m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_wasTrueInPreviousFrame m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 1 flags: FLAGS_NONE enum: 
    internal partial class hkbEvaluateExpressionModifierInternalExpressionData : IHavokObject, IEquatable<hkbEvaluateExpressionModifierInternalExpressionData?>
    {
        [field: HavokValueMember]
        public bool m_raisedEvent { set; get; }
        [field: HavokValueMember]
        public bool m_wasTrueInPreviousFrame { set; get; }

        public virtual uint Signature { get; internal set; } = 0xb8686f6b;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_raisedEvent = br.ReadBoolean();
            m_wasTrueInPreviousFrame = br.ReadBoolean();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteBoolean(m_raisedEvent);
            bw.WriteBoolean(m_wasTrueInPreviousFrame);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_raisedEvent = xd.ReadBoolean(xe, nameof(m_raisedEvent));
            m_wasTrueInPreviousFrame = xd.ReadBoolean(xe, nameof(m_wasTrueInPreviousFrame));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteBoolean(xe, nameof(m_raisedEvent), m_raisedEvent);
            xs.WriteBoolean(xe, nameof(m_wasTrueInPreviousFrame), m_wasTrueInPreviousFrame);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbEvaluateExpressionModifierInternalExpressionData);
        }

        public bool Equals(hkbEvaluateExpressionModifierInternalExpressionData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

