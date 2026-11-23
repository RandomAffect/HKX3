using HKX2;
using HKX2.CommandLine;

return ConversionCommand.RunInPlace(args, "sanitize-hkx",
    "Repair a Skyrim SE binary HKX packfile and overwrite it after the repaired bytes pass validation.",
    Util.ReadRepairedHKX, (bytes, stream) => stream.Write(bytes));
