using System;
using System.IO;
using System.Xml;

namespace HKX3;

/// \brief Owns an open Skyrim SE skeleton and its private in-memory HKX checkpoint.
public sealed class SkeletonModel
{
    private readonly object _gate = new();
    private PackFile _working;
    private PackFile _checkpoint;

    private SkeletonModel(PackFile source)
    {
        _working = source;
        _checkpoint = source;
    }

    /// \brief Opens a Skyrim SE skeleton from HKX binary or HKX XML, detected by content.
    /// \details A binary source may have a matching adjacent .ids.json file. The source files stay unchanged.
    /// \throws InvalidDataException If the decoded asset violates the skeleton profile or the sidecar is stale.
    /// \throws HKXUnsupportedFormatException If the input uses an unsupported HKX format or layout.
    public static SkeletonModel ReadSkeleton(string pathname)
    {
        using var input = File.OpenRead(pathname);
        PackFile pack;
        if (HKXHeader.HasHavokBinarySignature(input))
        {
            using var sidecar = Util.OpenOptionalSidecar(input.Name + ".ids.json");
            pack = Util.ReadHKX(input, sidecar);
        }
        else
        {
            try
            {
                pack = Util.ReadXML(input);
            }
            catch (XmlException ex)
            {
                throw new InvalidDataException($"'{pathname}' is not readable HKX XML.", ex);
            }
        }

        // Initialize XML IDs before accepting the checkpoint so an attempted write cannot change it.
        foreach (var definition in SkeletonAssetProfile.Validate(pack))
            pack.GetObjectId(definition);

        return new SkeletonModel(pack);
    }

    /// \brief Saves a validated snapshot and advances the reset point after atomic publication.
    /// \param pathname Destination with a case-insensitive .hkx or .xml extension.
    /// \param model The open skeleton to save.
    /// \throws ArgumentException If the destination extension is unsupported.
    /// \throws InvalidDataException If the snapshot fails validation or would invalidate an existing binary ID sidecar.
    public static void WriteSkeleton(string pathname, SkeletonModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        string destination = Path.GetFullPath(pathname);
        string extension = Path.GetExtension(destination);
        bool binary = extension.Equals(".hkx", StringComparison.OrdinalIgnoreCase);
        if (!binary && !extension.Equals(".xml", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The skeleton destination must have a .hkx or .xml extension.", nameof(pathname));

        lock (model._gate)
        {
            var candidate = model.PrepareCandidate();
            Util.WriteFileAtomically(destination, output =>
            {
                if (!binary)
                {
                    Util.WriteXML(candidate, output);
                    return;
                }

                Util.WriteHKX(candidate, output);
                string sidecarPath = destination + ".ids.json";
                using var sidecar = Util.OpenOptionalSidecar(sidecarPath);
                if (sidecar is not null)
                {
                    output.Position = 0;
                    HKXIdSidecar.ReadSnapshot(output, sidecar, destination, sidecarPath);
                }
            });
            model._checkpoint = candidate;
        }
    }

    /// \brief Validates the working snapshot and makes it the in-memory reset point.
    public void Commit()
    {
        lock (_gate)
            _checkpoint = PrepareCandidate();
    }

    /// \brief Restores the last accepted checkpoint in memory.
    public void Reset()
    {
        lock (_gate)
            _working = _checkpoint;
    }

    private PackFile PrepareCandidate()
    {
        // With no editable armature, the working snapshot can share the unmodified file graph.
        SkeletonAssetProfile.Validate(_working);
        return _working;
    }
}
