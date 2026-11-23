using System.Xml.Linq;

namespace HKX3
{
    public interface IHavokObject
    {
        public uint Signature { set; get; }

        public void Read(PackFileDeserializer des, BinaryReaderEx br);

        public void Write(PackFileSerializer s, BinaryWriterEx bw);
        public void WriteXML(XMLSerializer xs, XElement xe);
        public void ReadXML(XMLDeserializer xd, XElement xe);
    }
}