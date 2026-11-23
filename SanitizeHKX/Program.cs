using HKX2;
using HKX2.CommandLine;

return ConversionCommand.RunInPlace(args, "SanitizeHKX",
    "Normalize Havok hkTransform fourth components and global fixup order, then overwrite the input HKX on success.",
    Util.ReadSanitizedHKX, (bytes, stream) => stream.Write(bytes));
