# Development guidelines

Start with the [README](README.md) or its [documentation index](README.md#project-documentation). Before editing or reviewing code, read the [general development guidelines](docs/development-guidelines.md), the [HKX3 development guidelines](docs/hkx3-development-guidelines.md), and any component guidelines that apply to the task.

If a guide is unlisted, check the repository root and its documentation directories for `development-guidelines.md` and `*-development-guidelines.md`. Keep discovery and resolved file targets within the repository. Use the general guidance as a baseline and apply more specific guidance within its scope. If no guide applies, proceed with the active instructions.

## Task references

| Task | Owning reference | Focused tests |
| --- | --- | --- |
| Binary layout and object graph | [Packfile model and binary fidelity](README.md#packfile-model-and-binary-fidelity) · [Packfile identity requirements](docs/hkx3-requirements.md#packfile-object-identity) | [Fixup fidelity](HKX3.Tests/PackFileFixupFidelityTests.cs) · [Pointer handling](HKX3.Tests/PackFilePointerTests.cs) |
| XML compatibility and validation | [XML encoding design](docs/hkx3-xml-encoding-design.md#xml-input-and-output) | [XML metadata](HKX3.Tests/XMLMetadataTests.cs) · [Array syntax](HKX3.Tests/XMLVariableArrayTests.cs) |
| Object UUIDs and sidecars | [Identity and sidecar requirements](docs/hkx3-requirements.md#xml-object-ids-and-sidecars) | [Inline objects](HKX3.Tests/InlineObjectSerializationTests.cs) · [Sidecars](HKX3.Tests/HKXIdSidecarTests.cs) |
| CLI conversion, repair, and publication | [File output requirements](docs/hkx3-requirements.md#file-output-and-publication) | [CLI tests](HKX3.Tests/ConversionCommandTests.cs) · [Packfile stream tests](HKX3.Tests/PackFileStreamTests.cs) |
| Skeleton editing and ragdoll physics | [Skeleton API and design](docs/hkx3-armature-ragdoll-design.md#current-skeletonmodel-api) · [Physics coverage](docs/hkx3-skeleton-model-coverage.md#implemented-public-coverage) | [Skeleton and physics regression coverage](docs/hkx3-armature-ragdoll-design.md#automated-coverage-for-the-current-api) |
| Spline replay, sample edits, and compression | [Spline workflows](docs/Feature%20-%20Skyrim%20SE%20Spline%20Transform%20Codec.md#scope) | [Structured XML](HKX3.Tests/SplineStructuredXmlTests.cs) · [Sample edits](HKX3.Tests/SplineTransformSamplingTests.cs) · [Compression](HKX3.Tests/SplineAdaptiveCompressionTests.cs) |

See the [test commands](README.md#run-the-tests) for self-contained tests and optional fixture configuration.
