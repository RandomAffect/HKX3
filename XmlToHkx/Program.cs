using HKX2;
using HKX2.CommandLine;

return ConversionCommand.Run(args, "xml-to-hkx", "Havok packfile XML", ".hkx",
    stream => Util.ReadXmlPackFile(stream, HKXHeader.SkyrimSE()), Util.WriteHKX);
