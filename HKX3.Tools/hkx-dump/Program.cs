using System;
using HKX3;
using HKX3.CommandLine;

const string command = "hkx-dump";
const string usage = "Usage: hkx-dump [--] FILE";

if (args is ["-h"] or ["--help"])
{
    Console.WriteLine(usage);
    Console.WriteLine("Print a Skyrim SE skeleton and its object UUIDs from binary HKX or HKX3 XML to standard output.");
    Console.WriteLine("  -h, --help  Show this help.");
    Console.WriteLine("Exit statuses: 0 success or help, 1 processing or file error, 2 invalid arguments.");
    return 0;
}

string? input = ConversionCommand.ReadInputPath(args, command, usage);
if (input is null)
    return 2;

try
{
    var model = SkeletonModel.ReadSkeleton(input, out var pack, out var binding);
    SkeletonDump.Write(model, pack, binding, Console.Out);
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine($"{command}: {input}: {error.Message}");
    return 1;
}
