using HKX2;
using HKX2.CommandLine;

return ConversionCommand.Run(args, "hkx-to-xml", "Skyrim SE HKX", ".xml", Util.ReadHKX, Util.WriteXml);
