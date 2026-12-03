using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Xml;
using System.Xml.Linq;

namespace HKX3;

/// \brief Converts exact spline records to and from the versioned packfile XML payload.
internal static class SplineRecordXml
{
    private static readonly XNamespace Namespace = "urn:hkx3:spline";

    private static readonly string[] SelectorBits = ["BIT_ZERO", "BIT_ONE", "BIT_TWO", "BIT_THREE"];
    private static readonly string[] ScalarBits =
        ["CONSTANT_X", "CONSTANT_Y", "CONSTANT_Z", "BIT_THREE", "SPLINE_X", "SPLINE_Y", "SPLINE_Z", "BIT_SEVEN"];
    private static readonly string[] RotationBits =
        ["CONSTANT_X", "CONSTANT_Y", "CONSTANT_Z", "CONSTANT_W", "SPLINE_X", "SPLINE_Y", "SPLINE_Z", "SPLINE_W"];

    internal static XElement Write(SplineRecordSet records)
    {
        var root = new XElement(Namespace + "splineBlocks", new XAttribute("version", "1"),
            new XAttribute("byteCount", records.Layout.ByteCount));
        for (int blockIndex = 0; blockIndex < records.Blocks.Length; blockIndex++)
        {
            var block = records.Blocks[blockIndex];
            var element = new XElement(Namespace + "block", new XAttribute("index", blockIndex));
            root.Add(element);
            for (int track = 0; track < block.TransformTracks.Length; track++)
                element.Add(WriteTrack(block.TransformTracks[track], blockIndex, track));
            if (!block.FloatMasks.IsEmpty)
                element.Add(new XElement(Namespace + "floatMasks", FormatBytes(block.FloatMasks)));
            foreach (var padding in block.Padding.OrderBy(padding => padding.Offset))
                element.Add(new XElement(Namespace + "padding", new XAttribute("offset", padding.Offset),
                    FormatBytes(padding.Bytes)));
            if (block.FloatTail is { } tail)
                element.Add(new XElement(Namespace + "floatTail", FormatBytes(tail)));
        }

        return root;
    }

    private static XElement WriteTrack(SplineTransformTrackRecord track, int blockIndex, int trackIndex)
    {
        var encoding = track.Encoding;
        var element = new XElement(Namespace + "transformTrack", new XAttribute("index", trackIndex),
            new XAttribute("translationQuantization", FormatSelector(encoding.TranslationQuantization)),
            new XAttribute("rotationQuantization", FormatSelector(encoding.RotationQuantization)),
            new XAttribute("scaleQuantization", FormatSelector(encoding.ScaleQuantization)),
            new XAttribute("translationFlags", FormatBits((byte)encoding.TranslationFlags, ScalarBits)),
            new XAttribute("rotationFlags", FormatBits((byte)encoding.RotationFlags, RotationBits)),
            new XAttribute("scaleFlags", FormatBits((byte)encoding.ScaleFlags, ScalarBits)));
        if (track.Translation is { } translation)
            element.Add(WriteScalarChannel("translation", translation));
        if (track.Rotation is { } rotation)
        {
            var rotationElement = new XElement(Namespace + "rotation");
            WriteKnotVector(rotationElement, rotation.KnotVector);
            int stride = SplineTransformCodec.GetRotationCodeSize(encoding.RotationQuantization,
                $"Block {blockIndex}, track {trackIndex}, rotation");
            var tokens = new string[rotation.Codes.Length / stride];
            for (int control = 0; control < tokens.Length; control++)
                tokens[control] = Convert.ToHexString(rotation.Codes.AsSpan(control * stride, stride));
            rotationElement.Add(new XElement(Namespace + "codes", string.Join(" ", tokens)));
            element.Add(rotationElement);
        }
        if (track.Scale is { } scale)
            element.Add(WriteScalarChannel("scale", scale));
        return element;
    }

    private static XElement WriteScalarChannel(string name, SplineScalarChannelRecord channel)
    {
        var element = new XElement(Namespace + name);
        WriteKnotVector(element, channel.KnotVector);
        WriteAxis("x", channel.X);
        WriteAxis("y", channel.Y);
        WriteAxis("z", channel.Z);
        return element;

        void WriteAxis(string axis, SplineScalarAxisRecord? record)
        {
            if (record is SplineConstantAxis constant)
                element.Add(new XElement(Namespace + "axis", new XAttribute("name", axis),
                    new XAttribute("value", FormatFloatBits(constant.ValueBits))));
            else if (record is SplineQuantizedAxis quantized)
                element.Add(new XElement(Namespace + "axis", new XAttribute("name", axis),
                    new XAttribute("min", FormatFloatBits(quantized.MinBits)),
                    new XAttribute("max", FormatFloatBits(quantized.MaxBits)),
                    new XElement(Namespace + "codes", FormatNumbers(quantized.Codes))));
        }
    }

    private static void WriteKnotVector(XElement element, SplineKnotVector? knotVector)
    {
        if (knotVector is null)
            return;
        element.Add(new XAttribute("degree", knotVector.Degree),
            new XAttribute("knotVector", FormatNumbers(knotVector.Knots)));
    }

    private static string FormatSelector<T>(T selector) where T : struct, Enum =>
        Enum.GetName(selector) ?? FormatBits(Convert.ToByte(selector, CultureInfo.InvariantCulture), SelectorBits);

    private static string FormatBits(byte value, string[] names) =>
        value == 0 ? "NONE" : string.Join(" | ", names.Where((_, bit) => (value & (1 << bit)) != 0));

    private static string FormatBytes(ImmutableArray<byte> bytes) =>
        string.Join(" ", bytes.Select(value => value.ToString("X2", CultureInfo.InvariantCulture)));

    private static string FormatNumbers<T>(ImmutableArray<T> values) where T : IBinaryInteger<T> =>
        string.Join(" ", values.Select(value => value.ToString(null, CultureInfo.InvariantCulture)));

    private static string FormatFloatBits(uint bits) =>
        XMLSerializer.FormatFloat(BitConverter.UInt32BitsToSingle(bits));

    internal static SplineRecordSet Read(XElement parameter, SplineRecordLayout layout)
    {
        RequireShape(parameter, ["name"], ["splineBlocks"]);
        var root = UniqueChild(parameter, "splineBlocks") ??
            throw Error(parameter, "Expected a single splineBlocks element.");
        RequireShape(root, ["version", "byteCount"], ["block"]);
        if (Attribute(root, "version") != "1")
            throw Error(root, "Unsupported spline XML version.");

        int byteCount = ReadNumber<int>(root, Attribute(root, "byteCount"));
        var blocks = ImmutableArray.CreateBuilder<SplineBlockRecord>();
        foreach (var element in root.Elements())
        {
            RequireIndex(element, blocks.Count);
            blocks.Add(ReadBlock(element));
        }
        return new SplineRecordSet(layout with { ByteCount = byteCount }, blocks.ToImmutable());
    }

    private static SplineBlockRecord ReadBlock(XElement element)
    {
        RequireShape(element, ["index"], ["transformTrack", "floatMasks", "padding", "floatTail"]);
        var tracks = ImmutableArray.CreateBuilder<SplineTransformTrackRecord>();
        foreach (var track in element.Elements(Namespace + "transformTrack"))
        {
            RequireIndex(track, tracks.Count);
            tracks.Add(ReadTrack(track));
        }

        var masks = UniqueChild(element, "floatMasks");
        var padding = ImmutableArray.CreateBuilder<SplinePadding>();
        foreach (var entry in element.Elements(Namespace + "padding"))
        {
            RequireShape(entry, ["offset"], [], allowText: true);
            int offset = ReadNumber<int>(entry, Attribute(entry, "offset"));
            var bytes = ReadBytes(entry, 1);
            if (bytes.IsEmpty)
                throw Error(entry, "A padding record must contain bytes.");
            padding.Add(new SplinePadding(offset, bytes));
        }
        var tail = UniqueChild(element, "floatTail");

        return new SplineBlockRecord(tracks.ToImmutable(),
            masks is null ? [] : ReadByteElement(masks), padding.OrderBy(entry => entry.Offset).ToImmutableArray(),
            tail is null ? null : ReadByteElement(tail));
    }

    private static SplineTransformTrackRecord ReadTrack(XElement element)
    {
        RequireShape(element,
            ["index", "translationQuantization", "rotationQuantization", "scaleQuantization", "translationFlags", "rotationFlags", "scaleFlags"],
            ["translation", "rotation", "scale"]);
        var encoding = new SplineTrackEncoding(
            ReadSelector<ScalarQuantization>(element, "translationQuantization", 2),
            ReadSelector<RotationQuantization>(element, "rotationQuantization", 4),
            ReadSelector<ScalarQuantization>(element, "scaleQuantization", 2),
            (SplineScalarFlags)ReadFlags(element, "translationFlags", ScalarBits),
            (SplineRotationFlags)ReadFlags(element, "rotationFlags", RotationBits),
            (SplineScalarFlags)ReadFlags(element, "scaleFlags", ScalarBits));
        var translation = UniqueChild(element, "translation");
        var rotation = UniqueChild(element, "rotation");
        var scale = UniqueChild(element, "scale");
        return new SplineTransformTrackRecord(encoding,
            translation is null ? null : ReadScalarChannel(translation),
            rotation is null ? null : ReadRotation(rotation, encoding),
            scale is null ? null : ReadScalarChannel(scale));
    }

    private static SplineScalarChannelRecord ReadScalarChannel(XElement element)
    {
        RequireShape(element, ["degree", "knotVector"], ["axis"]);
        var axes = new SplineScalarAxisRecord?[3];
        int previousAxis = -1;
        foreach (var axis in element.Elements())
        {
            int index = Attribute(axis, "name") switch
            {
                "x" => 0,
                "y" => 1,
                "z" => 2,
                _ => throw Error(axis, "Expected an axis named x, y, or z.")
            };
            if (index <= previousAxis)
                throw Error(axis, "Expected distinct axes in XYZ order.");
            previousAxis = index;
            if (axis.Attribute("value") is { } value)
            {
                RequireShape(axis, ["name", "value"], []);
                axes[index] = new SplineConstantAxis(ReadFloatBits(axis, value.Value));
            }
            else
            {
                RequireShape(axis, ["name", "min", "max"], ["codes"]);
                var codes = RequiredCodes(axis);
                axes[index] = new SplineQuantizedAxis(ReadFloatBits(axis, Attribute(axis, "min")),
                    ReadFloatBits(axis, Attribute(axis, "max")), ReadNumbers<ushort>(codes, codes.Value));
            }
        }
        return new SplineScalarChannelRecord(axes[0], axes[1], axes[2], ReadKnotVector(element));
    }

    private static SplineRotationRecord ReadRotation(XElement element, SplineTrackEncoding encoding)
    {
        RequireShape(element, ["degree", "knotVector"], ["codes"]);
        if (encoding.RotationFlags == SplineRotationFlags.NONE)
            throw Error(element, "Rotation codes require active rotation flags.");
        int stride = SplineTransformCodec.GetRotationCodeSize(encoding.RotationQuantization, Context(element));
        return new SplineRotationRecord(ReadKnotVector(element), ReadBytes(RequiredCodes(element), stride));
    }

    private static SplineKnotVector? ReadKnotVector(XElement element)
    {
        if (element.Attribute("degree") is null && element.Attribute("knotVector") is null)
            return null;
        return new SplineKnotVector(ReadNumber<byte>(element, Attribute(element, "degree")),
            ReadNumbers<byte>(element, Attribute(element, "knotVector")));
    }

    private static T ReadSelector<T>(XElement element, string attribute, int width) where T : struct, Enum
    {
        string text = Attribute(element, attribute);
        if (Enum.TryParse<T>(text, out var named) && Enum.GetName(named) == text)
            return named;
        byte bits = ReadBits(element, attribute, text, SelectorBits.AsSpan(0, width));
        var selector = (T)Enum.ToObject(typeof(T), bits);
        if (Enum.IsDefined(selector))
            throw Error(element, $"Use the named value for the '{attribute}' selector.");
        return selector;
    }

    private static byte ReadFlags(XElement element, string attribute, string[] names)
    {
        string text = Attribute(element, attribute);
        return text == "NONE" ? (byte)0 : ReadBits(element, attribute, text, names);
    }

    private static byte ReadBits(XElement element, string attribute, string text, ReadOnlySpan<string> names)
    {
        byte value = 0;
        foreach (string token in text.Split('|', StringSplitOptions.TrimEntries))
        {
            int bit = names.IndexOf(token);
            if (bit < 0 || (value & (1 << bit)) != 0)
                throw Error(element, $"Invalid or duplicate '{attribute}' token '{token}'.");
            value |= (byte)(1 << bit);
        }
        return value;
    }

    private static XElement RequiredCodes(XElement element)
    {
        var codes = UniqueChild(element, "codes") ?? throw Error(element, "Missing codes element.");
        RequireShape(codes, [], [], allowText: true);
        return codes;
    }

    private static ImmutableArray<byte> ReadByteElement(XElement element)
    {
        RequireShape(element, [], [], allowText: true);
        return ReadBytes(element, 1);
    }

    private static ImmutableArray<byte> ReadBytes(XElement element, int stride)
    {
        var bytes = ImmutableArray.CreateBuilder<byte>();
        foreach (string token in Tokens(element.Value))
        {
            if (token.Length != stride * 2)
                throw Error(element, $"Expected a {stride}-byte hexadecimal token, found '{token}'.");
            for (int offset = 0; offset < token.Length; offset += 2)
            {
                if (!byte.TryParse(token.AsSpan(offset, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture,
                    out byte value))
                    throw Error(element, $"Invalid hexadecimal token '{token}'.");
                bytes.Add(value);
            }
        }
        return bytes.ToImmutable();
    }

    private static ImmutableArray<T> ReadNumbers<T>(XElement element, string value) where T : IBinaryInteger<T> =>
        Tokens(value).Select(token => ReadNumber<T>(element, token)).ToImmutableArray();

    private static T ReadNumber<T>(XElement element, string value) where T : IBinaryInteger<T> =>
        T.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : throw Error(element, $"Invalid unsigned decimal value '{value}'.");

    private static string[] Tokens(string value) => value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private static uint ReadFloatBits(XElement element, string value)
    {
        var token = value.AsSpan().Trim();
        float parsed;
        try
        {
            parsed = XMLDeserializer.ParseSingle(token);
        }
        catch (FormatException error)
        {
            throw Error(element, $"Invalid binary32 value '{value}'.", error);
        }
        if ((float.IsNaN(parsed) && !token.StartsWith("NaN:", StringComparison.Ordinal)) ||
            (float.IsPositiveInfinity(parsed) && !token.SequenceEqual("Infinity")) ||
            (float.IsNegativeInfinity(parsed) && !token.SequenceEqual("-Infinity")))
            throw Error(element, $"Invalid binary32 value '{value}'.");
        return BitConverter.SingleToUInt32Bits(parsed);
    }

    private static void RequireIndex(XElement element, int index)
    {
        if (ReadNumber<int>(element, Attribute(element, "index")) != index)
            throw Error(element, $"Expected index {index}.");
    }

    private static string Attribute(XElement element, string name) =>
        (string?)element.Attribute(name) ?? throw Error(element, $"Missing required '{name}' attribute.");

    private static XElement? UniqueChild(XElement element, string name)
    {
        var matches = element.Elements(Namespace + name);
        using var entries = matches.GetEnumerator();
        if (!entries.MoveNext())
            return null;
        var child = entries.Current;
        if (entries.MoveNext())
            throw Error(element, $"Found more than one {name} element.");
        return child;
    }

    private static void RequireShape(XElement element, string[] attributes, string[] children, bool allowText = false)
    {
        foreach (var attribute in element.Attributes())
            if (!attribute.IsNamespaceDeclaration &&
                (attribute.Name.Namespace != XNamespace.None || !attributes.Contains(attribute.Name.LocalName)))
                throw Error(element, $"Unexpected attribute '{attribute.Name}'.");

        foreach (var node in element.Nodes())
        {
            if (node is XElement child && child.Name.Namespace == Namespace && children.Contains(child.Name.LocalName))
                continue;
            if (node is XComment || node is XText text && (allowText || string.IsNullOrWhiteSpace(text.Value)))
                continue;
            throw Error(element, "Unexpected element content.");
        }
    }

    private static string Context(XElement element)
    {
        string? block = (string?)element.AncestorsAndSelf(Namespace + "block").FirstOrDefault()?.Attribute("index");
        string? track = (string?)element.AncestorsAndSelf(Namespace + "transformTrack").FirstOrDefault()?.Attribute("index");
        var channel = element.Ancestors().FirstOrDefault(ancestor => ancestor.Name.Namespace == Namespace &&
            ancestor.Name.LocalName is "translation" or "rotation" or "scale");
        return (block is null ? "" : $"Block {block}, ") + (track is null ? "" : $"track {track}, ") +
            (channel is null ? "" : $"{channel.Name.LocalName} ") +
            element.Name.LocalName;
    }

    private static FormatException Error(XElement element, string detail, Exception? inner = null)
    {
        var lineInfo = (IXmlLineInfo)element;
        string location = lineInfo.HasLineInfo() ? $" at line {lineInfo.LineNumber}" : "";
        return new FormatException($"{Context(element)}{location}. {detail}", inner);
    }
}
