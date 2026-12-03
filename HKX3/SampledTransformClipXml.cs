using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Xml;
using System.Xml.Linq;

namespace HKX3;

/// \brief Reads and writes the standalone, versioned XML representation of sparse transform samples.
public static class SampledTransformClipXml
{
    private static readonly XNamespace s_namespace = "urn:hkx3:spline";

    /// \brief Writes exact sample values and source timing and grid metadata in canonical index order.
    /// \param clip Clip to write.
    /// \param stream Output stream, which remains open.
    public static void Write(SampledTransformClip clip, Stream stream)
    {
        ArgumentNullException.ThrowIfNull(clip);
        var root = new XElement(s_namespace + "sampledTransformClip",
            new XAttribute("version", "1"),
            new XAttribute("trackCount", clip.TrackCount),
            new XAttribute("frameCount", clip.FrameCount),
            new XAttribute("blockCount", clip.BlockCount),
            new XAttribute("maxFramesPerBlock", clip.MaxFramesPerBlock),
            new XAttribute("frameDuration", XMLSerializer.FormatFloat(clip.FrameDuration)),
            new XAttribute("duration", XMLSerializer.FormatFloat(clip.Duration)));
        foreach (var block in clip.Entries.GroupBy(entry => entry.Key.BlockIndex).OrderBy(group => group.Key))
        {
            var blockElement = new XElement(s_namespace + "block", new XAttribute("index", block.Key));
            foreach (var track in block.GroupBy(entry => entry.Key.TrackIndex).OrderBy(group => group.Key))
            {
                var trackElement = new XElement(s_namespace + "track", new XAttribute("index", track.Key));
                foreach (var entry in track.OrderBy(entry => entry.Key.LocalFrameIndex))
                    trackElement.Add(WriteSample(entry.Key.LocalFrameIndex, entry.Value));
                blockElement.Add(trackElement);
            }
            root.Add(blockElement);
        }

        new XDocument(root).Save(stream);
    }

    /// \brief Reads explicit samples and metadata without evaluating or normalizing any channels.
    /// \param stream Input stream, which remains open.
    /// \throws XmlException If the XML document is malformed.
    /// \throws FormatException If the document violates the sampled transform clip format.
    public static SampledTransformClip Read(Stream stream)
    {
        using var reader = XmlReader.Create(stream);
        var root = XDocument.Load(reader).Root ?? throw new FormatException("Missing sampled transform clip root.");
        ValidateElement(root, "sampledTransformClip", "version", "trackCount", "frameCount", "blockCount",
            "maxFramesPerBlock", "frameDuration", "duration");
        string version = RequireAttribute(root, "version");
        if (version != "1")
            throw new FormatException($"Unsupported sampled transform clip XML version '{version}'.");

        SampledTransformClip clip;
        try
        {
            clip = new SampledTransformClip(ReadIndex(root, "trackCount"), ReadIndex(root, "frameCount"),
                ReadIndex(root, "blockCount"), ReadIndex(root, "maxFramesPerBlock"),
                ParseFloat(RequireAttribute(root, "frameDuration")), ParseFloat(RequireAttribute(root, "duration")));
        }
        catch (ArgumentOutOfRangeException ex)
        {
            throw new FormatException("Invalid sampled transform clip grid or timing metadata.", ex);
        }

        var blockIndices = new HashSet<int>();
        foreach (var block in root.Elements())
        {
            ValidateElement(block, "block", "index");
            int blockIndex = ReadIndex(block, "index", clip.BlockCount, blockIndices);
            int frameCount = clip.GetBlockFrameCount(blockIndex);
            var trackIndices = new HashSet<int>();
            foreach (var track in block.Elements())
            {
                ValidateElement(track, "track", "index");
                int trackIndex = ReadIndex(track, "index", clip.TrackCount, trackIndices);
                var frameIndices = new HashSet<int>();
                foreach (var sample in track.Elements())
                {
                    ValidateElement(sample, "sample", "frame", "translation", "rotation", "scale");
                    int frameIndex = ReadIndex(sample, "frame", frameCount, frameIndices);
                    clip[blockIndex, trackIndex, frameIndex] = ReadSample(sample);
                }
            }
        }
        return clip;
    }

    private static XElement WriteSample(int frame, TransformSample sample)
    {
        var element = new XElement(s_namespace + "sample", new XAttribute("frame", frame));
        if (sample.Translation is Vector3 translation)
            element.Add(new XAttribute("translation", XMLSerializer.FormatTuple(translation.X, translation.Y, translation.Z)));
        if (sample.Rotation is Quaternion rotation)
            element.Add(new XAttribute("rotation", XMLSerializer.FormatTuple(rotation.X, rotation.Y, rotation.Z, rotation.W)));
        if (sample.Scale is Vector3 scale)
            element.Add(new XAttribute("scale", XMLSerializer.FormatTuple(scale.X, scale.Y, scale.Z)));
        return element;
    }

    private static TransformSample ReadSample(XElement element)
    {
        if (element.HasElements)
            throw new FormatException("A sampled transform sample cannot have child elements.");

        Vector3? translation = ReadVector(element.Attribute("translation"));
        Vector3? scale = ReadVector(element.Attribute("scale"));
        Quaternion? rotation = null;
        if (element.Attribute("rotation") is XAttribute rotationAttribute)
        {
            var components = ReadTuple(rotationAttribute, 4);
            rotation = new Quaternion(components[0], components[1], components[2], components[3]);
        }
        if (translation is null && rotation is null && scale is null)
            throw new FormatException("A sampled transform sample must have at least one explicit channel.");
        return new TransformSample(translation, rotation, scale);
    }

    private static Vector3? ReadVector(XAttribute? attribute)
    {
        if (attribute is null)
            return null;
        var components = ReadTuple(attribute, 3);
        return new Vector3(components[0], components[1], components[2]);
    }

    private static float[] ReadTuple(XAttribute attribute, int width)
    {
        string tuple = attribute.Value.Trim();
        if (tuple.Length < 2 || tuple[0] != '(' || tuple[^1] != ')')
            throw new FormatException($"Sample '{attribute.Name}' must be a parenthesized tuple.");
        string[] tokens = tuple[1..^1].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length != width)
            throw new FormatException($"Sample '{attribute.Name}' requires {width} components.");
        return Array.ConvertAll(tokens, ParseFloat);
    }

    private static float ParseFloat(string value)
    {
        var token = value.AsSpan().Trim();
        float parsed = XMLDeserializer.ParseSingle(token);
        if (float.IsFinite(parsed) ||
            token.StartsWith("NaN:", StringComparison.Ordinal) ||
            token.SequenceEqual("Infinity") || token.SequenceEqual("-Infinity"))
            return parsed;
        throw new FormatException($"Invalid sampled transform binary32 token '{value}'.");
    }

    private static int ReadIndex(XElement element, string name)
    {
        if (!int.TryParse(RequireAttribute(element, name), NumberStyles.None, CultureInfo.InvariantCulture, out int index))
            throw new FormatException($"'{element.Name.LocalName}' requires a nonnegative integer '{name}'.");
        return index;
    }

    private static int ReadIndex(XElement element, string name, int limit, HashSet<int> indices)
    {
        int index = ReadIndex(element, name);
        if (index >= limit || !indices.Add(index))
            throw new FormatException($"Duplicate or out-of-range '{element.Name.LocalName}' {name} {index}.");
        return index;
    }

    private static string RequireAttribute(XElement element, string name) => element.Attribute(name)?.Value
        ?? throw new FormatException($"'{element.Name.LocalName}' is missing required attribute '{name}'.");

    private static void ValidateElement(XElement element, string name, params string[] attributes)
    {
        if (element.Name != s_namespace + name)
            throw new FormatException($"Expected sampled transform element '{name}', found '{element.Name}'.");
        foreach (var attribute in element.Attributes())
        {
            if (!attribute.IsNamespaceDeclaration &&
                (attribute.Name.Namespace != XNamespace.None || !attributes.Contains(attribute.Name.LocalName)))
                throw new FormatException($"Unknown attribute '{attribute.Name}' on '{name}'.");
        }
        if (element.Nodes().OfType<XText>().Any(text => !string.IsNullOrWhiteSpace(text.Value)))
            throw new FormatException($"Unexpected text inside '{name}'.");
    }
}
