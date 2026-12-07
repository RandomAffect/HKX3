using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpGenericConstraintDataSchemeConstraintInfo Signature: 0xd6421f19 size: 16 flags: FLAGS_NONE

    // m_maxSizeOfSchema m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_sizeOfSchemas m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    // m_numSolverResults m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_numSolverElemTemps m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 12 flags: FLAGS_NONE enum: 
    internal partial class hkpGenericConstraintDataSchemeConstraintInfo : IHavokObject, IEquatable<hkpGenericConstraintDataSchemeConstraintInfo?>
    {
        [field: HavokValueMember]
        public int m_maxSizeOfSchema { set; get; }
        [field: HavokValueMember]
        public int m_sizeOfSchemas { set; get; }
        [field: HavokValueMember]
        public int m_numSolverResults { set; get; }
        [field: HavokValueMember]
        public int m_numSolverElemTemps { set; get; }

        public virtual uint Signature { get; internal set; } = 0xd6421f19;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_maxSizeOfSchema = br.ReadInt32();
            m_sizeOfSchemas = br.ReadInt32();
            m_numSolverResults = br.ReadInt32();
            m_numSolverElemTemps = br.ReadInt32();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteInt32(m_maxSizeOfSchema);
            bw.WriteInt32(m_sizeOfSchemas);
            bw.WriteInt32(m_numSolverResults);
            bw.WriteInt32(m_numSolverElemTemps);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_maxSizeOfSchema = xd.ReadInt32(xe, nameof(m_maxSizeOfSchema));
            m_sizeOfSchemas = xd.ReadInt32(xe, nameof(m_sizeOfSchemas));
            m_numSolverResults = xd.ReadInt32(xe, nameof(m_numSolverResults));
            m_numSolverElemTemps = xd.ReadInt32(xe, nameof(m_numSolverElemTemps));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_maxSizeOfSchema), m_maxSizeOfSchema);
            xs.WriteNumber(xe, nameof(m_sizeOfSchemas), m_sizeOfSchemas);
            xs.WriteNumber(xe, nameof(m_numSolverResults), m_numSolverResults);
            xs.WriteNumber(xe, nameof(m_numSolverElemTemps), m_numSolverElemTemps);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpGenericConstraintDataSchemeConstraintInfo);
        }

        public bool Equals(hkpGenericConstraintDataSchemeConstraintInfo? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

