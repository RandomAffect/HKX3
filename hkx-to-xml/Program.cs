using HKX3;
using HKX3.CommandLine;

return ConversionCommand.Run(args, "hkx-to-xml", "Skyrim SE HKX", ".xml", ConversionCommand.SidecarMode.Read,
    Util.ReadHKX, (pack, stream, _) => Util.WriteXML(pack, stream),
    writeStructuredSplines: (pack, stream, _) => Util.WriteXML(pack, stream, SplineXmlFormat.Structured));
