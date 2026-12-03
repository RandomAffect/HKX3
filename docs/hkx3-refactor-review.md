# HKX3 refactor review

Reviewed the HKX models in `HKX3/HKX`, the library in `HKX3`, and its utilities in `HKX3/Utils`, relative to the HKX3 repository root. The history review covered 32 commits after `ba05b741bb3aa0d93c86a5e9a2e586bcce8bca1f` through `378c5e7`, plus the spline work in the working tree. The spline work was subsequently committed as `67bda8c`, and the source references were checked against that commit when saving the report. The external Havok model fields are mandated. All proposed model edits preserve their declarations.

**Priority.** Address the sidecar alias check in item 6 first because the earlier review documented source-file loss. Start the behavior-preserving cleanup with the 12 opaque-byte calls in item 1. They can use the existing overload with call-site edits alone.

## 1. Derive fixed-array XML lengths from storage

The model writers below pass both `.Storage` and a `fixedLength` the model already guarantees. A reader must reconcile two declarations of the same slot count. `2914e4d` established fixed slots and length-specific XML markers. `f6e09dc` removed the duplication for integer writers. The same 24 calls remain at `378c5e7` and in the reviewed working tree. Use the existing three-argument `WriteHexBytes` for the 12 opaque-byte calls and follow the `FixedArray<T>` integer overload for the other 12. [Hex overload](../HKX3/XMLSerializer.cs#L480) · [Integer overload](../HKX3/XMLSerializer.cs#L246)

| Writer | Call sites and slot counts |
|---|---|
| Vector | [hkpDashpotAction](../HKX3/HKX/hkpDashpotAction.cs#L59) (2), [hkpGroupFilter](../HKX3/HKX/hkpGroupFilter.cs#L55) (4), [hkpMotion](../HKX3/HKX/hkpMotion.cs#L118) (2), [hkpMultiSphereShape](../HKX3/HKX/hkpMultiSphereShape.cs#L48) (8), [hkpWorld](../HKX3/HKX/hkpWorld.cs#L577) (2) |
| Boolean | [hkbModifier](../HKX3/HKX/hkbModifier.cs#L46) (3), [hkbNode](../HKX3/HKX/hkbNode.cs#L67) (1) |
| Half | [hkHalf8](../HKX3/HKX/hkHalf8.cs#L40) (8) |
| Inline object | [hkbGeneratorSyncInfo](../HKX3/HKX/hkbGeneratorSyncInfo.cs#L87) (8) |
| Transform | [hkpPointToPathConstraintData](../HKX3/HKX/hkpPointToPathConstraintData.cs#L71) (2) |
| Object pointer | [hkpPoweredChainDataConstraintInfo](../HKX3/HKX/hkpPoweredChainDataConstraintInfo.cs#L78) (3), [hkpRagdollMotorConstraintAtom](../HKX3/HKX/hkpRagdollMotorConstraintAtom.cs#L74) (3) |
| One opaque byte | [hkColor](../HKX3/HKX/hkColor.cs#L39), [hkMemoryTrackerAttribute](../HKX3/HKX/hkMemoryTrackerAttribute.cs#L39), [hkaKeyFrameHierarchyUtility](../HKX3/HKX/hkaKeyFrameHierarchyUtility.cs#L39), [hkbBlendCurveUtils](../HKX3/HKX/hkbBlendCurveUtils.cs#L39), [hkbDefaultMessageLog](../HKX3/HKX/hkbDefaultMessageLog.cs#L39), [hkbWorldEnums](../HKX3/HKX/hkbWorldEnums.cs#L39), [hkpWeldingUtility](../HKX3/HKX/hkpWeldingUtility.cs#L39) |
| Eight opaque bytes | [hkpCollidableCollidableFilter](../HKX3/HKX/hkpCollidableCollidableFilter.cs#L39), [hkpRayCollidableFilter](../HKX3/HKX/hkpRayCollidableFilter.cs#L39), [hkpRayShapeCollectionFilter](../HKX3/HKX/hkpRayShapeCollectionFilter.cs#L39), [hkpShapeCollectionFilter](../HKX3/HKX/hkpShapeCollectionFilter.cs#L39), [hkpShapeContainer](../HKX3/HKX/hkpShapeContainer.cs#L39) |

The related `hkpConstraintInstance.m_entities` call uses a readonly raw array. Its allocation and XML writer already derive their length from the same `EntityCount` constant. [Constraint writer](../HKX3/HKX/hkpConstraintInstance.cs#L124)

Verify exact `hkFixedArrayN` markers and payload text, including slot order, default and null slots, and transform component bits. Compare HKX round trips byte for byte. [Opaque buffer tests](../HKX3Tests/OpaqueBufferRoundTripTests.cs) · [Fixed array tests](../HKX3Tests/FixedArrayTests.cs)

## 2. Make the XML root reader return just the root

`IndexDefinitions` can return a null section, which each caller forwards to `DeserializeObjects`. That helper rejects null, resolves the root, and returns the same section it received. Report the missing section during indexing and have `ReadRootDefinition` return the root. Keep the UUID prevalidation introduced in `8005a82` ahead of reference resolution. [Root reader](../HKX3/XMLDeserializer.cs#L200) · [Definition indexing](../HKX3/XMLDeserializer.cs#L215)

Verify the missing-section diagnostic, the `hkRootLevelContainer` fallback, duplicate UUID reporting, legacy ID normalization, and retention of disconnected definitions. [XML metadata tests](../HKX3Tests/XMLMetadataTests.cs) · [Stream tests](../HKX3Tests/PackFileStreamTests.cs) · [Graph lifetime tests](../HKX3Tests/GraphLifetimeTests.cs)

## 3. Share the binary pointer-slot write

The ignored-pointer, array, class-pointer, and string-pointer writers repeat the alignment and zero-word write. The fixup-producing paths also capture the aligned source offset. Share the slot write in one private helper and keep each caller's fixup rules local. The repetition predates the baseline. `025a2c6` added preservation of modeled empty-array fixups. [Pointer and array writers](../HKX3/PackFileSerializer.cs#L331) · [Class pointer](../HKX3/PackFileSerializer.cs#L404) · [String pointer](../HKX3/PackFileSerializer.cs#L436)

Verify exact bytes and fixup offsets with padding enabled and disabled, including ignored slots, null and empty strings, and a preserved empty-array fixup. [Pointer tests](../HKX3Tests/PackFilePointerTests.cs) · [Empty-array fixup fixture](../HKX3Tests/PackFileFixupFidelityTests.cs#L41)

## 4. Share the ordered lists of ignored Havok slots

`c8d41fd`, `c6cb51d`, and `378c5e7` gave selected `hkpWorld` and `hkbBehaviorGraph` runs one ordered list shared by the binary and XML readers and writers. In the remaining 28 same-kind runs across 21 types, four methods independently encode the same order. The links mark the start of each run in `WriteXML`.

| Area | Remaining runs |
|---|---|
| Bethesda generators | [BSOffsetAnimationGenerator:111](../HKX3/HKX/BSOffsetAnimationGenerator.cs#L111), [BSSynchronizedClipGenerator:169](../HKX3/HKX/BSSynchronizedClipGenerator.cs#L169) |
| Behavior graphs and transitions | [hkbBehaviorGraph:191](../HKX3/HKX/hkbBehaviorGraph.cs#L191), [hkbBlenderGenerator:140](../HKX3/HKX/hkbBlenderGenerator.cs#L140), [hkbBlendingTransitionEffect:110](../HKX3/HKX/hkbBlendingTransitionEffect.cs#L110), [hkbClipGenerator:205](../HKX3/HKX/hkbClipGenerator.cs#L205), [hkbGeneratorTransitionEffect:134](../HKX3/HKX/hkbGeneratorTransitionEffect.cs#L134) |
| Characters and modifiers | [hkbCharacter:143](../HKX3/HKX/hkbCharacter.cs#L143) and [150](../HKX3/HKX/hkbCharacter.cs#L150), [hkbCharacterSetup:89](../HKX3/HKX/hkbCharacterSetup.cs#L89), [hkbContext:88](../HKX3/HKX/hkbContext.cs#L88) and [95](../HKX3/HKX/hkbContext.cs#L95), [hkbProxyModifier:228](../HKX3/HKX/hkbProxyModifier.cs#L228), [hkbTwistModifier:94](../HKX3/HKX/hkbTwistModifier.cs#L94) |
| Sequences and state machines | [hkbSequence:131](../HKX3/HKX/hkbSequence.cs#L131) and [133](../HKX3/HKX/hkbSequence.cs#L133), [hkbStateMachine:221](../HKX3/HKX/hkbStateMachine.cs#L221), [hkbStateMachineNestedStateMachineData:43](../HKX3/HKX/hkbStateMachineNestedStateMachineData.cs#L43) |
| Physics | [hkpAction:53](../HKX3/HKX/hkpAction.cs#L53), [hkpCollidableBoundingVolumeData:102](../HKX3/HKX/hkpCollidableBoundingVolumeData.cs#L102), [hkpConvexVerticesShape:90](../HKX3/HKX/hkpConvexVerticesShape.cs#L90), [hkpPhantom:42](../HKX3/HKX/hkpPhantom.cs#L42), [hkpProjectileGun:71](../HKX3/HKX/hkpProjectileGun.cs#L71), [hkpWorld:520](../HKX3/HKX/hkpWorld.cs#L520), [523](../HKX3/HKX/hkpWorld.cs#L523), [526](../HKX3/HKX/hkpWorld.cs#L526), [545](../HKX3/HKX/hkpWorld.cs#L545), and [573](../HKX3/HKX/hkpWorld.cs#L573) |

Eight contiguous mixed pointer and array sequences also match across all four methods. Six overlap the same-kind runs. The two standalone mixed sequences are `hkbBehaviorGraph` and `hkbEvaluateExpressionModifier`. Use the existing name-only pattern for the same-kind runs. [Blending transition](../HKX3/HKX/hkbBlendingTransitionEffect.cs#L110) · [Clip generator](../HKX3/HKX/hkbClipGenerator.cs#L204) · [Sequence](../HKX3/HKX/hkbSequence.cs#L131) · [State machine](../HKX3/HKX/hkbStateMachine.cs#L220) · [Projectile gun](../HKX3/HKX/hkpProjectileGun.cs#L70) · [World](../HKX3/HKX/hkpWorld.cs#L520) · [Behavior graph](../HKX3/HKX/hkbBehaviorGraph.cs#L182) · [Expression modifier](../HKX3/HKX/hkbEvaluateExpressionModifier.cs#L50)

Verify exact binary slot offsets, XML marker order, and rejection of malformed ignored slots. Preserve the binary gap in `BSCyclicBlendTransitionGenerator` and the unsupported simple-array error in `hkbCharacter`. [Pointer tests](../HKX3Tests/PackFilePointerTests.cs#L212) · [World tests](../HKX3Tests/WorldIgnoredArrayTests.cs) · [Binary gap](../HKX3/HKX/BSCyclicBlendTransitionGenerator.cs#L53) · [Unsupported field](../HKX3/HKX/hkbCharacter.cs#L86)

## 5. Inherit the remaining redundant equality overrides

`dde6bb6` removed identical `Equals(object?)` and `GetHashCode()` forwarding overrides from 377 `hkBaseObject` descendants. The same wrappers remain on 40 descendants in seven other hierarchies. Their base implementations already use `HavokValueEquality` to compare runtime types and derived members. Inherit the object-level implementations and keep the typed `IEquatable<T>` overloads.

| Existing base | Descendants with redundant overrides |
|---|---|
| [hkbEventBase](../HKX3/HKX/hkbEventBase.cs) | [hkbEvent](../HKX3/HKX/hkbEvent.cs#L39), [hkbEventProperty](../HKX3/HKX/hkbEventProperty.cs#L35) |
| [hkpBroadPhaseHandle](../HKX3/HKX/hkpBroadPhaseHandle.cs) | [hkpTypedBroadPhaseHandle](../HKX3/HKX/hkpTypedBroadPhaseHandle.cs#L63) |
| [hkpCdBody](../HKX3/HKX/hkpCdBody.cs) | [hkpCollidable](../HKX3/HKX/hkpCollidable.cs#L79), [hkpLinkedCollidable](../HKX3/HKX/hkpLinkedCollidable.cs#L40) |
| [hkpMeshMaterial](../HKX3/HKX/hkpMeshMaterial.cs) | [hkpNamedMeshMaterial](../HKX3/HKX/hkpNamedMeshMaterial.cs#L42) |
| [hkpSerializedTrack1nInfo](../HKX3/HKX/hkpSerializedTrack1nInfo.cs) | [hkpSerializedSubTrack1nInfo](../HKX3/HKX/hkpSerializedSubTrack1nInfo.cs#L47) |
| [hkpShapeContainer](../HKX3/HKX/hkpShapeContainer.cs) | [hkpSingleShapeContainer](../HKX3/HKX/hkpSingleShapeContainer.cs#L41) |
| [hkpConstraintAtom](../HKX3/HKX/hkpConstraintAtom.cs) | [hkp2dAngConstraintAtom](../HKX3/HKX/hkp2dAngConstraintAtom.cs#L42), [hkpAngConstraintAtom](../HKX3/HKX/hkpAngConstraintAtom.cs#L47), [hkpAngFrictionConstraintAtom](../HKX3/HKX/hkpAngFrictionConstraintAtom.cs#L63), [hkpAngLimitConstraintAtom](../HKX3/HKX/hkpAngLimitConstraintAtom.cs#L68), [hkpAngMotorConstraintAtom](../HKX3/HKX/hkpAngMotorConstraintAtom.cs#L85), [hkpBallSocketConstraintAtom](../HKX3/HKX/hkpBallSocketConstraintAtom.cs#L70), [hkpBridgeConstraintAtom](../HKX3/HKX/hkpBridgeConstraintAtom.cs#L49), [hkpCenterOfMassChangerModifierConstraintAtom](../HKX3/HKX/hkpCenterOfMassChangerModifierConstraintAtom.cs#L48), [hkpCogWheelConstraintAtom](../HKX3/HKX/hkpCogWheelConstraintAtom.cs#L77), [hkpConeLimitConstraintAtom](../HKX3/HKX/hkpConeLimitConstraintAtom.cs#L91), [hkpIgnoreModifierConstraintAtom](../HKX3/HKX/hkpIgnoreModifierConstraintAtom.cs#L35), [hkpLinConstraintAtom](../HKX3/HKX/hkpLinConstraintAtom.cs#L42), [hkpLinFrictionConstraintAtom](../HKX3/HKX/hkpLinFrictionConstraintAtom.cs#L54), [hkpLinLimitConstraintAtom](../HKX3/HKX/hkpLinLimitConstraintAtom.cs#L56), [hkpLinMotorConstraintAtom](../HKX3/HKX/hkpLinMotorConstraintAtom.cs#L78), [hkpLinSoftConstraintAtom](../HKX3/HKX/hkpLinSoftConstraintAtom.cs#L56), [hkpMassChangerModifierConstraintAtom](../HKX3/HKX/hkpMassChangerModifierConstraintAtom.cs#L48), [hkpModifierConstraintAtom](../HKX3/HKX/hkpModifierConstraintAtom.cs#L69), [hkpMovingSurfaceModifierConstraintAtom](../HKX3/HKX/hkpMovingSurfaceModifierConstraintAtom.cs#L41), [hkpOverwritePivotConstraintAtom](../HKX3/HKX/hkpOverwritePivotConstraintAtom.cs#L42), [hkpPulleyConstraintAtom](../HKX3/HKX/hkpPulleyConstraintAtom.cs#L66), [hkpRackAndPinionConstraintAtom](../HKX3/HKX/hkpRackAndPinionConstraintAtom.cs#L70), [hkpRagdollMotorConstraintAtom](../HKX3/HKX/hkpRagdollMotorConstraintAtom.cs#L77), [hkpSetLocalRotationsConstraintAtom](../HKX3/HKX/hkpSetLocalRotationsConstraintAtom.cs#L50), [hkpSetLocalTransformsConstraintAtom](../HKX3/HKX/hkpSetLocalTransformsConstraintAtom.cs#L50), [hkpSetLocalTranslationsConstraintAtom](../HKX3/HKX/hkpSetLocalTranslationsConstraintAtom.cs#L50), [hkpSetupStabilizationAtom](../HKX3/HKX/hkpSetupStabilizationAtom.cs#L57), [hkpSimpleContactConstraintAtom](../HKX3/HKX/hkpSimpleContactConstraintAtom.cs#L94), [hkpSoftContactModifierConstraintAtom](../HKX3/HKX/hkpSoftContactModifierConstraintAtom.cs#L49), [hkpStiffSpringConstraintAtom](../HKX3/HKX/hkpStiffSpringConstraintAtom.cs#L42), [hkpTwistLimitConstraintAtom](../HKX3/HKX/hkpTwistLimitConstraintAtom.cs#L77), [hkpViscousSurfaceModifierConstraintAtom](../HKX3/HKX/hkpViscousSurfaceModifierConstraintAtom.cs#L35) |

Verify object, base-type, and typed-interface dispatch, sibling inequality, derived-field changes, and hash agreement. As with `dde6bb6`, reflection using `DeclaredOnly` would see fewer overrides. [Equality tests](../HKX3Tests/HavokValueEqualityTests.cs#L61)

## 6. Apply the CLI's file-identity check at the library boundary

`af05db4` taught the CLI to reject aliases by native file identity. Both `WriteHKXIdSidecar` and `UpdateHKXIdSidecar` still reach a shared path-string comparison. The earlier repository review reproduced an overwrite through the fresh-write API using a symlinked parent directory. `WriteHKX(pack, stream, sidecar)`, `WriteStagedHKX`, and `NormalizeXMLObjectIds` compare stream object identity and have the analogous gap when two distinct file streams refer to the same file. Share the identity check where the underlying file is available and retain support for non-file streams. [CLI check](../CommandLine/ConversionCommand.cs#L296) · [Path APIs](../HKX3/Utils/Util.cs#L87) · [Binary stream APIs](../HKX3/Utils/Util.cs#L149) · [XML stream API](../HKX3/Utils/Util.cs#L193) · [Documented overwrite](hkx3-code-quality-review.md#remaining-findings)

Verify both path APIs and all three stream APIs with disposable fixtures. Cover direct aliases, symlinks, hard links, and native case behavior. Check that rejected calls preserve the original bytes. [CLI path handling tests](../HKX3Tests/ConversionCommandTests.cs#L284) · [Sidecar tests](../HKX3Tests/HKXIdSidecarTests.cs)

## 7. Finish reusing the XML array scanners

`378c5e7` shared span-based counting and decoding. Fixed hex arrays still split independently for decoding, and variable pointer and scalar arrays still materialize `string[]` tokens. `e59e1ea` removed the intermediate `XElement[]` for fixed inline arrays, while variable inline-object and string arrays still materialize it. Reuse the existing scanners and validated enumeration. [Hex](../HKX3/XMLDeserializer.cs#L541) · [Variable pointers](../HKX3/XMLDeserializer.cs#L477) · [Variable scalars](../HKX3/XMLDeserializer.cs#L862) · [Inline objects](../HKX3/XMLDeserializer.cs#L419) · [Strings](../HKX3/XMLDeserializer.cs#L873)

Verify the distinct whitespace rules, omitted versus present-empty fields, count-before-write validation, and null string and pointer slots. [Variable array tests](../HKX3Tests/XMLVariableArrayTests.cs) · [Fixed array tests](../HKX3Tests/FixedArrayTests.cs) · [Opaque buffer tests](../HKX3Tests/OpaqueBufferRoundTripTests.cs)

## 8. Reuse the scalar tuple parser and constructors

`fac6f04` shared matrix constructors across scalar and array readers, and `c6cb51d` shared the legacy scalar matrix parser. Scalar `ReadVector4` and `ReadQuaternion` still repeat token parsing and constructors already used by their array counterparts. The related width-validation gap affects vectors, quaternions, Matrix3 and its Rotation alias, Matrix4, Transform, and QSTransform. Rejecting short or overlong input would change malformed-input behavior. [Vector](../HKX3/XMLDeserializer.cs#L667) · [Matrices and transforms](../HKX3/XMLDeserializer.cs#L677) · [Quaternion](../HKX3/XMLDeserializer.cs#L775) · [Shared constructors](../HKX3/XMLDeserializer.cs#L1101)

Verify omitted defaults, legacy separators and grouping, and exact floating-point bits. If adding width checks, exercise one missing and one extra component in every shape, including matrix input with valid irregular grouping. [Legacy grouping regression](../HKX3Tests/FixedArrayTests.cs#L344)

## 9. Share lookup and defaulting for optional XML scalars

`7fcac3e` gave all eight integer readers one lookup, omitted-default, and parse path. `ReadBoolean`, `ReadHalf`, `ReadSingle`, `ReadFlag`, and `ReadEnum` still repeat that control flow. Share the lookup while retaining each parser and typed default. [Boolean, Half, and Single](../HKX3/XMLDeserializer.cs#L565) · [Flags and enums](../HKX3/XMLDeserializer.cs#L1107)

Verify omitted and present-empty values, tagged NaNs, numeric enum aliases, and mixed flag tokens. [Scalar and float tests](../HKX3Tests/PackFileStreamTests.cs) · [Flag tests](../HKX3Tests/Utils/FlagUtilsTests.cs)

## 10. Give canonical hkTransform W values one source

`c2eeaf6` shared `[+0, +0, +0, 1]` between binary checking and repair. `efcfeed` shared the same rule within XML reading and writing. The binary and XML definitions still duplicate each other. Share the defaults while retaining XML-specific row subsets and binary repair offsets. [Binary defaults](../HKX3/PackFileDeserializer.cs#L605) · [XML defaults](../HKX3/XMLMatrixWLayout.cs#L7)

Verify signed zero and NaN bits in XML, plus exact repair bytes and diagnostic offsets in binary. [W component and repair tests](../HKX3Tests/PackFileStreamTests.cs#L924)

## 11. Read the binary header prefix once

`f6e09dc` stopped reading and rewinding class-name and fixup prefixes before decoding them again. The packfile signature probe still rewinds before the header constructor rereads the magic words, and the endian probe reads a byte the constructor reads again. Keep one prefix read and preserve format-specific rejection, truncation precedence, and cursor behavior. [Probes](../HKX3/PackFileDeserializer.cs#L270) · [Header constructor](../HKX3/PackFileCommon.cs#L100)

Verify both TAG0 forms, legacy signatures, malformed and truncated input, header extensions, and byte-identical supported round trips. [Header tests](../HKX3Tests/PackFileHeaderTests.cs) · [Envelope tests](../HKX3Tests/PackFileEnvelopeTests.cs)

## 12. Route equivalent binary matrix and array methods through one codec

`e59e1ea` made the fixed Rotation reader reuse the Matrix3 reader. The variable and fixed QSTransform readers still build equivalent array decoders. On the write side, fixed Rotation and QSTransform can use fixed Matrix3, variable and fixed Transform can use the corresponding Matrix4 writers, and `WriteMatrix4` repeats the first three rows of `WriteMatrix3`. [Variable QSTransform reader](../HKX3/PackFileDeserializer.cs#L1075) · [Fixed QSTransform reader](../HKX3/PackFileDeserializer.cs#L1177) · [Scalar and variable writers](../HKX3/PackFileSerializer.cs#L590) · [Fixed writers](../HKX3/PackFileSerializer.cs#L741)

Verify exact bytes and cursor advancement for scalars and both array forms. Preserve the Transform reader's validation and repair behavior. [Binary value tests](../HKX3Tests/BinaryValueRoundTripTests.cs) · [Transform normalization test](../HKX3Tests/PackFileStreamTests.cs#L1018)

## 13. Share fixup-table emission

`fac6f04` consolidated the three fixup-table readers. The local, global, and virtual writers still each fill an offset, emit records, and apply padding. A shared write routine can leave the three record layouts explicit. [Three write loops](../HKX3/PackFileCommon.cs#L731)

Verify header offsets, imported order, regenerated destinations, and canonical and noncanonical padding. [Fixup order tests](../HKX3Tests/PackFileFixupOrderTests.cs) · [Fixup fidelity tests](../HKX3Tests/PackFileFixupFidelityTests.cs)

## 14. Share the replacement bytes used by repair and restoration

`fac6f04` shared preserved-byte classification, and `ee82ae4` shared ASCII substitution across readers. The ASCII replacement byte `?` and the canonical true byte `1` are still specified independently by the reader and by layout restoration. Share each value so repair and restoration agree on the encoded byte. [Boolean repair](../HKX3/BinaryReaderEx.cs#L182) · [ASCII replacement](../HKX3/BinaryReaderEx.cs#L400) · [Restoration values](../HKX3/PackFileLayout.cs#L22)

Verify diagnostics, sanitized bytes, and untouched round trips with noncanonical string and boolean bytes. [Conversion tests](../HKX3Tests/ConversionCommandTests.cs) · [Binary value tests](../HKX3Tests/BinaryValueRoundTripTests.cs)

## 15. Remove intermediate buffers where ownership permits

`d2db8da` removed temporary byte allocations and section copies, and `e59e1ea` decoded fixed arrays directly into their destination. The big-endian `ReadUInt16`, `ReadUInt32`, and `ReadUInt64` still allocate a temporary buffer per read. `ReadASCII()` copies its byte list immediately before decoding. Spline import builds mutable lists and then copies the four offset arrays and payload into immutable storage on both binary and packed XML paths. Measure allocations before changing these paths. [Primitive readers](../HKX3/BinaryReaderEx.cs#L253) · [ASCII copy](../HKX3/BinaryReaderEx.cs#L445) · [Spline binary import](../HKX3/HKX/hkaSplineCompressedAnimation.cs#L136) · [Spline XML offsets](../HKX3/HKX/hkaSplineCompressedAnimation.cs#L176) · [Spline XML payload](../HKX3/XMLDeserializer.cs#L895)

Verify consuming short reads, exact byte order, string diagnostics, spline byte fidelity, and immutable ownership. [Primitive short-read tests](../HKX3Tests/PackFileStreamTests.cs#L302) · [Spline storage tests](../HKX3Tests/SplineAnimationStorageTests.cs)

## 16. Share Havok half-value interpretation

`c8d41fd` consolidated raw `Half` I/O through the unsigned 16-bit codecs. Binary validation and value equality still each implement Havok's numerical rule by shifting the stored bits into the high half of a binary32. Give that interpretation one named implementation while preserving the raw storage bits. [Binary validation](../HKX3/BinaryReaderEx.cs#L320) · [Value equality](../HKX3/HavokValueEquality.cs#L116)

Verify finite-value classification, equality and hashing, and bit-exact XML round trips. [Half checker test](../HKX3Tests/ConversionCommandTests.cs#L461) · [Half equality test](../HKX3Tests/HavokValueEqualityTests.cs#L95) · [Half XML round trips](../HKX3Tests/PackFileStreamTests.cs#L343)

## 17. Scope the new spline XML mode to one write

`6d425c2` scoped XML object IDs to one serialization and cleared them after success or failure. `67bda8c` adds `_splineFormat` as a separate field that retains the last mode. Put the mode alongside the IDs in the active write state. [Mode and write state](../HKX3/XMLSerializer.cs#L18) · [Spline writer](../HKX3/XMLSerializer.cs#L209)

Verify reuse after successful and failed structured writes, packed output on the next call, and the existing reentrancy rejection.

## 18. Share strict binary32 validation in the new spline XML readers

`e59e1ea` made the XML float parsing logic reusable across scalar and array reads. Two spline readers from `67bda8c` call that parser and independently enforce the same strict NaN and infinity spellings. Share the strict policy while retaining the callers' diagnostics and the ordinary packfile reader's legacy syntax. [Sampled clip reader](../HKX3/SampledTransformClipXml.cs#L145) · [Spline record reader](../HKX3/SplineRecordXml.cs#L309)

Verify signed zero, tagged NaN payload bits, exact infinity spellings, and rejection of overflow-to-infinity and malformed tokens. [Sampled clip XML tests](../HKX3Tests/SampledTransformClipXmlTests.cs) · [Structured spline XML tests](../HKX3Tests/SplineStructuredXmlTests.cs)

## Review verification

The findings come from source and Git history inspection. `git diff --check` passed. The behavior checks above are proposed. No runtime tests or destructive reproductions were run for this review.
