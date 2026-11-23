using HKX2;
using HKX2.CommandLine;

return ConversionCommand.Run(args, "hkx-to-xml", "Skyrim SE HKX", ".xml", ConversionCommand.SidecarMode.Read,
    Util.ReadHKX, (pack, stream, _) => Util.WriteXml(pack, stream));
