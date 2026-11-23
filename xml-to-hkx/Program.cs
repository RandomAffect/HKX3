using HKX3;
using HKX3.CommandLine;

return ConversionCommand.Run(args, "xml-to-hkx", "Havok packfile XML", ".hkx", ConversionCommand.SidecarMode.Write,
    (stream, _) => Util.ReadXML(stream, HKXHeader.SkyrimSE()),
    (pack, stream, sidecar) =>
    {
        if (sidecar is null)
            Util.WriteHKX(pack, stream);
        else
            Util.WriteHKX(pack, stream, sidecar);
    });
