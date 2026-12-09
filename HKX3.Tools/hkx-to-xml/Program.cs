using HKX3;
using HKX3.CommandLine;

return ConversionCommand.Run(args, "hkx-to-xml", "Skyrim SE HKX", ".xml", ConversionCommand.SidecarMode.Read,
    Util.ReadHKXWithLayout, (pack, stream, _) => Util.WriteXML(pack, stream));
