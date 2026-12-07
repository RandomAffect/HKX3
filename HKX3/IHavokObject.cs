using System.Xml.Linq;

namespace HKX3
{
    /// \brief A Havok model object whose binary and XML codecs run within a packfile operation.
    internal interface IHavokObject
    {
        /// \brief The stored Havok class signature used to identify standalone records.
        public uint Signature { get; internal set; }

        internal void Read(PackFileDeserializer des, BinaryReaderEx br);

        internal void Write(PackFileSerializer s, BinaryWriterEx bw);
        internal void WriteXML(XMLSerializer xs, XElement xe);
        internal void ReadXML(XMLDeserializer xd, XElement xe);
    }
}
