# HKX3 refactor review

The December 2, 2026 review, first recorded in `32a6650`, examined the HKX models, library, and utilities, then located under `HKX3/HKX`, `HKX3`, and `HKX3/Utils`. It covered 32 commits after `ba05b741bb3aa0d93c86a5e9a2e586bcce8bca1f` through `378c5e7`, plus the spline work subsequently committed as `67bda8c`. The original source references were checked at that spline commit. The delivered changes preserve required Havok field declarations.

Items 1–18 were completed on December 2, 2026. The sections record the original observations and the corresponding fixes. For remaining behavior and compatibility work, see the [code quality review dispositions](hkx3-code-quality-review.md#finding-dispositions). For current working guidance, see the [HKX3 development guidelines](hkx3-development-guidelines.md).

## 1. Derive fixed-array XML lengths from storage

At `378c5e7` and in the reviewed working tree, the 24 model writers below passed both `.Storage` and a `fixedLength` guaranteed by the model. `2914e4d` established fixed slots and length-specific XML markers, and `f6e09dc` removed the duplicate length from integer call sites. `32a6650` moved the 12 opaque-byte calls to the length-deriving `WriteHexBytes` overload and the other 12 to overloads that derive the marker from `FixedArray<T>`. [Hex overload](../HKX3/HKX/Internal/XMLSerializer.cs#L551) · [Fixed vector overload](../HKX3/HKX/Internal/XMLSerializer.cs#L399)

| Writer | Call sites and slot counts |
|---|---|
| Vector | [hkpDashpotAction](../HKX3/HKX/Internal/Models/hkpDashpotAction.cs#L59) (2), [hkpGroupFilter](../HKX3/HKX/Internal/Models/hkpGroupFilter.cs#L55) (4), [hkpMotion](../HKX3/HKX/Internal/Models/hkpMotion.cs#L118) (2), [hkpMultiSphereShape](../HKX3/HKX/Internal/Models/hkpMultiSphereShape.cs#L48) (8), [hkpWorld](../HKX3/HKX/Internal/Models/hkpWorld.cs#L577) (2) |
| Boolean | [hkbModifier](../HKX3/HKX/Internal/Models/hkbModifier.cs#L46) (3), [hkbNode](../HKX3/HKX/Internal/Models/hkbNode.cs#L67) (1) |
| Half | [hkHalf8](../HKX3/HKX/Internal/Models/hkHalf8.cs#L40) (8) |
| Inline object | [hkbGeneratorSyncInfo](../HKX3/HKX/Internal/Models/hkbGeneratorSyncInfo.cs#L87) (8) |
| Transform | [hkpPointToPathConstraintData](../HKX3/HKX/Internal/Models/hkpPointToPathConstraintData.cs#L71) (2) |
| Object pointer | [hkpPoweredChainDataConstraintInfo](../HKX3/HKX/Internal/Models/hkpPoweredChainDataConstraintInfo.cs#L78) (3), [hkpRagdollMotorConstraintAtom](../HKX3/HKX/Internal/Models/hkpRagdollMotorConstraintAtom.cs#L74) (3) |
| One opaque byte | [hkColor](../HKX3/HKX/Internal/Models/hkColor.cs#L39), [hkMemoryTrackerAttribute](../HKX3/HKX/Internal/Models/hkMemoryTrackerAttribute.cs#L39), [hkaKeyFrameHierarchyUtility](../HKX3/HKX/Internal/Models/hkaKeyFrameHierarchyUtility.cs#L39), [hkbBlendCurveUtils](../HKX3/HKX/Internal/Models/hkbBlendCurveUtils.cs#L39), [hkbDefaultMessageLog](../HKX3/HKX/Internal/Models/hkbDefaultMessageLog.cs#L39), [hkbWorldEnums](../HKX3/HKX/Internal/Models/hkbWorldEnums.cs#L39), [hkpWeldingUtility](../HKX3/HKX/Internal/Models/hkpWeldingUtility.cs#L39) |
| Eight opaque bytes | [hkpCollidableCollidableFilter](../HKX3/HKX/Internal/Models/hkpCollidableCollidableFilter.cs#L39), [hkpRayCollidableFilter](../HKX3/HKX/Internal/Models/hkpRayCollidableFilter.cs#L39), [hkpRayShapeCollectionFilter](../HKX3/HKX/Internal/Models/hkpRayShapeCollectionFilter.cs#L39), [hkpShapeCollectionFilter](../HKX3/HKX/Internal/Models/hkpShapeCollectionFilter.cs#L39), [hkpShapeContainer](../HKX3/HKX/Internal/Models/hkpShapeContainer.cs#L39) |

The related `hkpConstraintInstance.m_entities` call uses a readonly raw array. Its allocation and XML writer already derive their length from the same `EntityCount` constant. [Constraint writer](../HKX3/HKX/Internal/Models/hkpConstraintInstance.cs#L124)

Regression coverage checks exact `hkFixedArrayN` markers and payload text, including slot order, default and null slots, and transform component bits, plus byte-for-byte HKX round trips. [Opaque buffer tests](../HKX3.Tests/OpaqueBufferRoundTripTests.cs) · [Fixed array tests](../HKX3.Tests/FixedArrayTests.cs)

## 2. Make the XML root reader return just the root

In the reviewed version, `IndexDefinitions` could return a null section and `DeserializeObjects` repeated the null check before resolving the root and returning its input section. `67ea3eb` moved the missing-section diagnostic into indexing and made `ReadRootDefinition` return the root object. UUID prevalidation introduced in `8005a82` still precedes reference resolution. [Root reader](../HKX3/HKX/Internal/XMLDeserializer.cs#L212) · [Definition indexing](../HKX3/HKX/Internal/XMLDeserializer.cs#L224)

Regression coverage checks the missing-section diagnostic, the `hkRootLevelContainer` fallback, duplicate UUID reporting, legacy ID normalization, and retention of disconnected definitions. [XML metadata tests](../HKX3.Tests/XMLMetadataTests.cs) · [Stream tests](../HKX3.Tests/PackFileStreamTests.cs) · [Graph lifetime tests](../HKX3.Tests/GraphLifetimeTests.cs)

## 3. Share the binary pointer-slot write

The ignored-pointer, array, class-pointer, and string-pointer writers repeated alignment and the zero-word write before the review baseline. `c367204` gave them a shared `WritePointerSlot` helper that captures the aligned source offset when needed. Fixup decisions remain with each caller, including the modeled empty-array fixups preserved since `025a2c6`. [Pointer slot](../HKX3/HKX/Internal/PackFileSerializer.cs#L346) · [Class pointer](../HKX3/HKX/Internal/PackFileSerializer.cs#L459) · [String pointer](../HKX3/HKX/Internal/PackFileSerializer.cs#L488)

Regression coverage checks exact bytes and fixup offsets with padding enabled and disabled, including ignored slots, null and empty strings, and a preserved empty-array fixup. [Pointer tests](../HKX3.Tests/PackFilePointerTests.cs) · [Empty-array fixup fixture](../HKX3.Tests/PackFileFixupFidelityTests.cs#L41)

## 4. Share the ordered lists of ignored Havok slots

`c8d41fd`, `c6cb51d`, and `378c5e7` gave selected `hkpWorld` and `hkbBehaviorGraph` runs one ordered list shared by the binary and XML readers and writers. The 28 same-kind runs below across 21 types now also share their slot order. Each link marks the first slot of its run in a shared list.

| Area | Shared runs |
|---|---|
| Bethesda generators | [BSOffsetAnimationGenerator:48](../HKX3/HKX/Internal/Models/BSOffsetAnimationGenerator.cs#L48), [BSSynchronizedClipGenerator:70](../HKX3/HKX/Internal/Models/BSSynchronizedClipGenerator.cs#L70) |
| Behavior graphs and transitions | [hkbBehaviorGraph:115](../HKX3/HKX/Internal/Models/hkbBehaviorGraph.cs#L115), [hkbBlenderGenerator:63](../HKX3/HKX/Internal/Models/hkbBlenderGenerator.cs#L63), [hkbBlendingTransitionEffect:48](../HKX3/HKX/Internal/Models/hkbBlendingTransitionEffect.cs#L48), [hkbClipGenerator:92](../HKX3/HKX/Internal/Models/hkbClipGenerator.cs#L92), [hkbGeneratorTransitionEffect:61](../HKX3/HKX/Internal/Models/hkbGeneratorTransitionEffect.cs#L61) |
| Characters and modifiers | [hkbCharacter:67](../HKX3/HKX/Internal/Models/hkbCharacter.cs#L67) and [76](../HKX3/HKX/Internal/Models/hkbCharacter.cs#L76), [hkbCharacterSetup:42](../HKX3/HKX/Internal/Models/hkbCharacterSetup.cs#L42), [hkbContext:37](../HKX3/HKX/Internal/Models/hkbContext.cs#L37) and [47](../HKX3/HKX/Internal/Models/hkbContext.cs#L47), [hkbProxyModifier:100](../HKX3/HKX/Internal/Models/hkbProxyModifier.cs#L100), [hkbTwistModifier:41](../HKX3/HKX/Internal/Models/hkbTwistModifier.cs#L41) |
| Sequences and state machines | [hkbSequence:60](../HKX3/HKX/Internal/Models/hkbSequence.cs#L60) and [62](../HKX3/HKX/Internal/Models/hkbSequence.cs#L62), [hkbStateMachine:100](../HKX3/HKX/Internal/Models/hkbStateMachine.cs#L100), [hkbStateMachineNestedStateMachineData:18](../HKX3/HKX/Internal/Models/hkbStateMachineNestedStateMachineData.cs#L18) |
| Physics | [hkpAction:24](../HKX3/HKX/Internal/Models/hkpAction.cs#L24), [hkpCollidableBoundingVolumeData:43](../HKX3/HKX/Internal/Models/hkpCollidableBoundingVolumeData.cs#L43), [hkpConvexVerticesShape:41](../HKX3/HKX/Internal/Models/hkpConvexVerticesShape.cs#L41), [hkpPhantom:19](../HKX3/HKX/Internal/Models/hkpPhantom.cs#L19), [hkpProjectileGun:31](../HKX3/HKX/Internal/Models/hkpProjectileGun.cs#L31), [hkpWorld:276](../HKX3/HKX/Internal/Models/hkpWorld.cs#L276), [279](../HKX3/HKX/Internal/Models/hkpWorld.cs#L279), [286](../HKX3/HKX/Internal/Models/hkpWorld.cs#L286), [293](../HKX3/HKX/Internal/Models/hkpWorld.cs#L293), and [300](../HKX3/HKX/Internal/Models/hkpWorld.cs#L300) |

Eight contiguous mixed pointer and array sequences share lists with both slot names and binary slot kinds. Six overlap the runs in the table. The two standalone mixed sequences are `hkbBehaviorGraph` and `hkbEvaluateExpressionModifier`. Runs containing a single slot kind use the existing name-only pattern. [Blending transition](../HKX3/HKX/Internal/Models/hkbBlendingTransitionEffect.cs#L112) · [Clip generator](../HKX3/HKX/Internal/Models/hkbClipGenerator.cs#L200) · [Sequence](../HKX3/HKX/Internal/Models/hkbSequence.cs#L127) · [State machine](../HKX3/HKX/Internal/Models/hkbStateMachine.cs#L218) · [Projectile gun](../HKX3/HKX/Internal/Models/hkpProjectileGun.cs#L72) · [World](../HKX3/HKX/Internal/Models/hkpWorld.cs#L535) · [Behavior graph](../HKX3/HKX/Internal/Models/hkbBehaviorGraph.cs#L189) · [Expression modifier](../HKX3/HKX/Internal/Models/hkbEvaluateExpressionModifier.cs#L54)

Verify exact binary slot offsets, XML marker order, and rejection of malformed ignored slots. Preserve the binary gap in `BSCyclicBlendTransitionGenerator` and the unsupported simple-array error in `hkbCharacter`. [Pointer tests](../HKX3.Tests/PackFilePointerTests.cs#L247) · [World tests](../HKX3.Tests/WorldIgnoredArrayTests.cs) · [Binary gap](../HKX3/HKX/Internal/Models/BSCyclicBlendTransitionGenerator.cs#L53) · [Unsupported field](../HKX3/HKX/Internal/Models/hkbCharacter.cs#L100)

## 5. Inherit the remaining redundant equality overrides

`dde6bb6` removed identical `Equals(object?)` and `GetHashCode()` forwarding overrides from 377 `hkBaseObject` descendants. The 40 descendants below now inherit those methods from seven other bases that use `HavokValueEquality` to compare runtime types and derived members. Each descendant link points to the retained typed `IEquatable<T>` overload.

| Existing base | Descendants inheriting the overrides |
|---|---|
| [hkbEventBase](../HKX3/HKX/Internal/Models/hkbEventBase.cs) | [hkbEvent](../HKX3/HKX/Internal/Models/hkbEvent.cs#L39), [hkbEventProperty](../HKX3/HKX/Internal/Models/hkbEventProperty.cs#L35) |
| [hkpBroadPhaseHandle](../HKX3/HKX/Internal/Models/hkpBroadPhaseHandle.cs) | [hkpTypedBroadPhaseHandle](../HKX3/HKX/Internal/Models/hkpTypedBroadPhaseHandle.cs#L63) |
| [hkpCdBody](../HKX3/HKX/Internal/Models/hkpCdBody.cs) | [hkpCollidable](../HKX3/HKX/Internal/Models/hkpCollidable.cs#L79), [hkpLinkedCollidable](../HKX3/HKX/Internal/Models/hkpLinkedCollidable.cs#L40) |
| [hkpMeshMaterial](../HKX3/HKX/Internal/Models/hkpMeshMaterial.cs) | [hkpNamedMeshMaterial](../HKX3/HKX/Internal/Models/hkpNamedMeshMaterial.cs#L42) |
| [hkpSerializedTrack1nInfo](../HKX3/HKX/Internal/Models/hkpSerializedTrack1nInfo.cs) | [hkpSerializedSubTrack1nInfo](../HKX3/HKX/Internal/Models/hkpSerializedSubTrack1nInfo.cs#L47) |
| [hkpShapeContainer](../HKX3/HKX/Internal/Models/hkpShapeContainer.cs) | [hkpSingleShapeContainer](../HKX3/HKX/Internal/Models/hkpSingleShapeContainer.cs#L41) |
| [hkpConstraintAtom](../HKX3/HKX/Internal/Models/hkpConstraintAtom.cs) | [hkp2dAngConstraintAtom](../HKX3/HKX/Internal/Models/hkp2dAngConstraintAtom.cs#L42), [hkpAngConstraintAtom](../HKX3/HKX/Internal/Models/hkpAngConstraintAtom.cs#L47), [hkpAngFrictionConstraintAtom](../HKX3/HKX/Internal/Models/hkpAngFrictionConstraintAtom.cs#L63), [hkpAngLimitConstraintAtom](../HKX3/HKX/Internal/Models/hkpAngLimitConstraintAtom.cs#L68), [hkpAngMotorConstraintAtom](../HKX3/HKX/Internal/Models/hkpAngMotorConstraintAtom.cs#L85), [hkpBallSocketConstraintAtom](../HKX3/HKX/Internal/Models/hkpBallSocketConstraintAtom.cs#L70), [hkpBridgeConstraintAtom](../HKX3/HKX/Internal/Models/hkpBridgeConstraintAtom.cs#L49), [hkpCenterOfMassChangerModifierConstraintAtom](../HKX3/HKX/Internal/Models/hkpCenterOfMassChangerModifierConstraintAtom.cs#L48), [hkpCogWheelConstraintAtom](../HKX3/HKX/Internal/Models/hkpCogWheelConstraintAtom.cs#L77), [hkpConeLimitConstraintAtom](../HKX3/HKX/Internal/Models/hkpConeLimitConstraintAtom.cs#L91), [hkpIgnoreModifierConstraintAtom](../HKX3/HKX/Internal/Models/hkpIgnoreModifierConstraintAtom.cs#L35), [hkpLinConstraintAtom](../HKX3/HKX/Internal/Models/hkpLinConstraintAtom.cs#L42), [hkpLinFrictionConstraintAtom](../HKX3/HKX/Internal/Models/hkpLinFrictionConstraintAtom.cs#L54), [hkpLinLimitConstraintAtom](../HKX3/HKX/Internal/Models/hkpLinLimitConstraintAtom.cs#L56), [hkpLinMotorConstraintAtom](../HKX3/HKX/Internal/Models/hkpLinMotorConstraintAtom.cs#L78), [hkpLinSoftConstraintAtom](../HKX3/HKX/Internal/Models/hkpLinSoftConstraintAtom.cs#L56), [hkpMassChangerModifierConstraintAtom](../HKX3/HKX/Internal/Models/hkpMassChangerModifierConstraintAtom.cs#L48), [hkpModifierConstraintAtom](../HKX3/HKX/Internal/Models/hkpModifierConstraintAtom.cs#L69), [hkpMovingSurfaceModifierConstraintAtom](../HKX3/HKX/Internal/Models/hkpMovingSurfaceModifierConstraintAtom.cs#L41), [hkpOverwritePivotConstraintAtom](../HKX3/HKX/Internal/Models/hkpOverwritePivotConstraintAtom.cs#L42), [hkpPulleyConstraintAtom](../HKX3/HKX/Internal/Models/hkpPulleyConstraintAtom.cs#L66), [hkpRackAndPinionConstraintAtom](../HKX3/HKX/Internal/Models/hkpRackAndPinionConstraintAtom.cs#L70), [hkpRagdollMotorConstraintAtom](../HKX3/HKX/Internal/Models/hkpRagdollMotorConstraintAtom.cs#L77), [hkpSetLocalRotationsConstraintAtom](../HKX3/HKX/Internal/Models/hkpSetLocalRotationsConstraintAtom.cs#L50), [hkpSetLocalTransformsConstraintAtom](../HKX3/HKX/Internal/Models/hkpSetLocalTransformsConstraintAtom.cs#L50), [hkpSetLocalTranslationsConstraintAtom](../HKX3/HKX/Internal/Models/hkpSetLocalTranslationsConstraintAtom.cs#L50), [hkpSetupStabilizationAtom](../HKX3/HKX/Internal/Models/hkpSetupStabilizationAtom.cs#L57), [hkpSimpleContactConstraintAtom](../HKX3/HKX/Internal/Models/hkpSimpleContactConstraintAtom.cs#L94), [hkpSoftContactModifierConstraintAtom](../HKX3/HKX/Internal/Models/hkpSoftContactModifierConstraintAtom.cs#L49), [hkpStiffSpringConstraintAtom](../HKX3/HKX/Internal/Models/hkpStiffSpringConstraintAtom.cs#L42), [hkpTwistLimitConstraintAtom](../HKX3/HKX/Internal/Models/hkpTwistLimitConstraintAtom.cs#L77), [hkpViscousSurfaceModifierConstraintAtom](../HKX3/HKX/Internal/Models/hkpViscousSurfaceModifierConstraintAtom.cs#L35) |

The regression test covers object, base-type, and typed-interface dispatch, sibling inequality, derived-field changes, and hash agreement. Reflection with `DeclaredOnly` finds the object-level overrides on the declaring base classes. [Equality regression](../HKX3.Tests/HavokValueEqualityTests.cs#L81)

## 6. Apply the CLI's file-identity check at the library boundary

`af05db4` taught the CLI to reject aliases by native file identity. The earlier review reproduced a source overwrite through `WriteHKXIdSidecar` using a symlinked parent directory. Both sidecar path APIs now share the CLI's native check before reading or publishing the sidecar. The paired HKX writers and XML normalization also reject distinct file streams whose open handles refer to the same file. They continue to support distinct non-file streams. [Shared identity check](../HKX3/HKX/Internal/NativeFileIdentity.cs#L15) · [CLI check](../HKX3.Tools/CommandLine/ConversionCommand.cs#L60) · [Sidecar update](../HKX3/HKX/Util.cs#L88) · [Sidecar write](../HKX3/HKX/Util.cs#L93) · [Paired HKX write](../HKX3/HKX/Util.cs#L152) · [Staged HKX write](../HKX3/HKX/Util.cs#L171) · [XML normalization](../HKX3/HKX/Util.cs#L198) · [Documented overwrite](hkx3-code-quality-review.md#remaining-findings)

The regression tests cover direct aliases, symlinks, hard links, distinct handles, native case behavior, and preservation of the fixture bytes on rejection. [CLI path handling](../HKX3.Tests/ConversionCommandTests.cs#L284) · [Path API aliases](../HKX3.Tests/HKXIdSidecarTests.cs#L22) · [Case behavior](../HKX3.Tests/HKXIdSidecarTests.cs#L35) · [Stream API aliases](../HKX3.Tests/HKXIdSidecarTests.cs#L63)

## 7. Finish reusing the XML array scanners

`378c5e7` shared span-based counting and decoding, and `e59e1ea` removed the intermediate `XElement[]` for fixed inline arrays. Fixed hex and variable pointer and scalar arrays now use the same span scanner. Variable inline-object and string arrays enumerate validated children directly. [Hex](../HKX3/HKX/Internal/XMLDeserializer.cs#L545) · [Variable pointers](../HKX3/HKX/Internal/XMLDeserializer.cs#L480) · [Variable scalars](../HKX3/HKX/Internal/XMLDeserializer.cs#L854) · [Inline objects](../HKX3/HKX/Internal/XMLDeserializer.cs#L422) · [Strings](../HKX3/HKX/Internal/XMLDeserializer.cs#L889)

The regression tests cover the distinct whitespace rules, omitted and present-empty fields, count validation before fixed-buffer writes, and null string and pointer slots. [Variable array tests](../HKX3.Tests/XMLVariableArrayTests.cs) · [Fixed array tests](../HKX3.Tests/FixedArrayTests.cs) · [Opaque buffer tests](../HKX3.Tests/OpaqueBufferRoundTripTests.cs)

## 8. Reuse the scalar tuple parser and constructors

`fac6f04` shared matrix constructors across scalar and array readers, and `c6cb51d` shared the legacy scalar matrix parser. Scalar vectors, quaternions, matrices, and transforms now share a tuple parser and use the same constructors as their array counterparts. The scalar parser preserves legacy separators, grouping, and component-count behavior. [Scalar tuple parser](../HKX3/HKX/Internal/XMLDeserializer.cs#L669) · [Vector](../HKX3/HKX/Internal/XMLDeserializer.cs#L678) · [Matrices and transforms](../HKX3/HKX/Internal/XMLDeserializer.cs#L681) · [Quaternion](../HKX3/HKX/Internal/XMLDeserializer.cs#L778) · [Shared constructors](../HKX3/HKX/Internal/XMLDeserializer.cs#L1120)

Regression tests cover omitted defaults, legacy separators and grouping, exact floating-point bits, and the existing handling of short tuples and trailing components. [Matrix legacy grouping](../HKX3.Tests/FixedArrayTests.cs#L429) · [Vector and quaternion legacy tuples](../HKX3.Tests/FixedArrayTests.cs#L454) · [Vector and quaternion malformed input](../HKX3.Tests/FixedArrayTests.cs#L472)

## 9. Share lookup and defaulting for optional XML scalars

`7fcac3e` gave all eight integer readers one lookup, omitted-default, and parse path. The integer, Boolean, Half, Single, flag, and enum readers now share the optional scalar lookup. Each reader supplies its existing parser and typed default, and every present field reaches its parser. [Optional scalar lookup](../HKX3/HKX/Internal/XMLDeserializer.cs#L568) · [Boolean, Half, and Single](../HKX3/HKX/Internal/XMLDeserializer.cs#L575) · [Flags and enums](../HKX3/HKX/Internal/XMLDeserializer.cs#L1126)

The regression tests cover omitted and present-empty values, a legacy numeric enum alias, tagged NaN bits, and mixed flag tokens. [Optional scalar tests](../HKX3.Tests/PackFileStreamTests.cs#L416) · [Single NaN bits](../HKX3.Tests/PackFileStreamTests.cs#L197) · [Half NaN bits](../HKX3.Tests/PackFileStreamTests.cs#L343) · [Mixed flags](../HKX3.Tests/Utils/FlagUtilsTests.cs#L174)

## 10. Give canonical hkTransform W values one source

`c2eeaf6` shared `[+0, +0, +0, 1]` between binary checking and repair. `efcfeed` shared the same rule within XML reading and writing. Both formats now use the same defaults, with XML-specific row subsets and binary repair offsets. [Shared defaults](../HKX3/HKX/Internal/HavokTransformW.cs#L8) · [Binary repair](../HKX3/HKX/Internal/PackFileDeserializer.cs#L612) · [XML row subsets](../HKX3/HKX/Internal/XMLMatrixWLayout.cs#L12)

Existing tests cover signed zero and NaN bits in XML, plus exact repair bytes and diagnostic offsets in binary. [XML W component test](../HKX3.Tests/PackFileStreamTests.cs#L952) · [Binary repair test](../HKX3.Tests/PackFileStreamTests.cs#L1046)

## 11. Read the binary header prefix once

`f6e09dc` stopped reading and rewinding class-name and fixup prefixes before decoding them again. The header reader now buffers the signature and layout prefix once and decodes the magic words and endian marker from those bytes. Signature classification still precedes the base-header length check, and either rejection restores the starting cursor. [Header reader](../HKX3/HKX/Internal/PackFileCommon.cs#L104) · [Prefix validation](../HKX3/HKX/Internal/PackFileCommon.cs#L155)

The regression tests cover both TAG0 forms, legacy and unknown signatures, truncated base headers, big-endian layout diagnostics, and a partial read that crosses the prefix without rewinding. The envelope tests cover truncated extensions and byte-identical supported round trips. [Signature tests](../HKX3.Tests/PackFileHeaderTests.cs#L33) · [Truncation and cursor tests](../HKX3.Tests/PackFileHeaderTests.cs#L82) · [Extension tests](../HKX3.Tests/PackFileEnvelopeTests.cs#L74)

## 12. Route equivalent binary matrix and array methods through one codec

`e59e1ea` made the fixed Rotation reader reuse the Matrix3 reader. The variable and fixed QSTransform readers now also use their Matrix3 counterparts. The fixed Rotation and QSTransform writers use the fixed Matrix3 writer, both Transform array writers use their Matrix4 counterparts, and `WriteMatrix4` uses `WriteMatrix3` for the first three rows. Transform reads retain their validation and repair behavior. [Variable QSTransform reader](../HKX3/HKX/Internal/PackFileDeserializer.cs#L1059) · [Fixed QSTransform reader](../HKX3/HKX/Internal/PackFileDeserializer.cs#L1161) · [Matrix4 writer](../HKX3/HKX/Internal/PackFileSerializer.cs#L619) · [Variable Transform writer](../HKX3/HKX/Internal/PackFileSerializer.cs#L635) · [Fixed writers](../HKX3/HKX/Internal/PackFileSerializer.cs#L743)

Regression tests cover exact scalar and fixed-array bytes, signed zero, and cursor advancement. The variable QSTransform test checks the payload bytes and the following field. The Transform normalization test checks scalar and variable-array repair bytes and diagnostic offsets. [Scalar and fixed-array test](../HKX3.Tests/BinaryValueRoundTripTests.cs#L425) · [Variable QSTransform test](../HKX3.Tests/BinaryValueRoundTripTests.cs#L396) · [Transform normalization test](../HKX3.Tests/PackFileStreamTests.cs#L1046)

## 13. Share fixup-table emission

`fac6f04` consolidated the three fixup-table readers. The local, global, and virtual tables now share a writer that fills the section-relative header offset, emits records in list order, and writes trailing padding. Each fixup type still defines its record layout. [Table calls](../HKX3/HKX/Internal/PackFileCommon.cs#L782) · [Shared writer](../HKX3/HKX/Internal/PackFileCommon.cs#L799)

Existing tests verify exact offsets and canonical padding, preserved table order, regenerated destinations after edits, and byte-identical round trips with noncanonical padding in each table. [Header offsets](../HKX3.Tests/PackFilePointerTests.cs#L24) · [Fixup order](../HKX3.Tests/PackFileFixupOrderTests.cs#L11) · [Regenerated destinations](../HKX3.Tests/PackFileFixupOrderTests.cs#L27) · [Empty-array fixup](../HKX3.Tests/PackFileFixupFidelityTests.cs#L41) · [Noncanonical padding](../HKX3.Tests/PackFileEnvelopeTests.cs#L219)

## 14. Share the replacement bytes used by repair and restoration

`fac6f04` shared preserved-byte classification, and `ee82ae4` shared ASCII substitution across readers. Boolean repair, ASCII repair and substitution, and layout restoration now use the same definitions for the canonical true byte `1` and the ASCII replacement byte `?`. [Shared byte values](../HKX3/HKX/Internal/PackFileLayout.cs#L13) · [Boolean repair](../HKX3/HKX/Internal/BinaryReaderEx.cs#L195) · [ASCII repair and substitution](../HKX3/HKX/Internal/BinaryReaderEx.cs#L399) · [Restoration values](../HKX3/HKX/Internal/PackFileLayout.cs#L28)

The regression tests cover diagnostics and exact sanitized bytes, plus byte-identical binary and XML round trips for untouched noncanonical Boolean and string bytes. [ASCII repairs](../HKX3.Tests/ConversionCommandTests.cs#L404) · [Boolean repair](../HKX3.Tests/ConversionCommandTests.cs#L525) · [Terminated strings](../HKX3.Tests/BinaryValueRoundTripTests.cs#L83) · [Fixed-width strings](../HKX3.Tests/BinaryValueRoundTripTests.cs#L99) · [Boolean round trips](../HKX3.Tests/BinaryValueRoundTripTests.cs#L178)

## 15. Remove intermediate buffers where ownership permits

`d2db8da` removed temporary byte allocations and section copies, and `e59e1ea` decoded fixed arrays directly into their destination. The big-endian unsigned integer readers now decode from stack buffers. The terminated ASCII reader decodes a span over its collected bytes. Binary spline reads fill private, exact-length arrays for the four offset tables and payload, then transfer ownership to immutable storage. XML spline reads retain the same optimization for offset tables and reconstruct the payload from structured records. [UInt16 reader](../HKX3/HKX/Internal/BinaryReaderEx.cs#L260) · [UInt32 reader](../HKX3/HKX/Internal/BinaryReaderEx.cs#L290) · [UInt64 reader](../HKX3/HKX/Internal/BinaryReaderEx.cs#L320) · [ASCII decoding](../HKX3/HKX/Internal/BinaryReaderEx.cs#L469) · [Spline binary import](../HKX3/HKX/Internal/Models/hkaSplineCompressedAnimation.cs#L136) · [Spline XML offsets](../HKX3/HKX/Internal/Models/hkaSplineCompressedAnimation.cs#L176) · [Structured spline XML](Feature%20-%20Skyrim%20SE%20Spline%20Transform%20Codec.md#structured-spline-xml)

Regression tests cover exact primitive byte order, consuming short reads, terminated ASCII diagnostics, byte-identical spline round trips, immutable storage, and XML offset token handling. [Primitive byte order](../HKX3.Tests/PackFileStreamTests.cs#L266) · [Primitive short reads](../HKX3.Tests/PackFileStreamTests.cs#L303) · [Terminated ASCII](../HKX3.Tests/BinaryValueRoundTripTests.cs#L129) · [Spline storage and XML offset diagnostics](../HKX3.Tests/SplineAnimationStorageTests.cs)

## 16. Share Havok half-value interpretation

`c8d41fd` consolidated raw `Half` I/O through the unsigned 16-bit codecs. Binary validation and value equality now share `HavokHalf.ToSingle`, which interprets the stored bits as the high 16 bits of an IEEE binary32. Binary and XML codecs still preserve the raw `Half` bits. [Shared interpretation](../HKX3/HKX/Internal/HavokHalf.cs#L8) · [Binary validation](../HKX3/HKX/Internal/BinaryReaderEx.cs#L345) · [Value equality](../HKX3/HKX/Internal/HavokValueEquality.cs#L117)

Existing tests cover finite-value classification and exact repair bits, equality and hashing across Havok NaN payloads, and bit-exact scalar and array XML round trips. [Half checker test](../HKX3.Tests/ConversionCommandTests.cs#L463) · [Half equality test](../HKX3.Tests/HavokValueEqualityTests.cs#L119) · [Half XML round trips](../HKX3.Tests/PackFileStreamTests.cs#L354)

## 17. Scope spline XML write state to one serialization

`6d425c2` scoped XML object IDs to one serialization. `67bda8c` added a separate field that retained the last spline mode, and `e16a6e4` scoped the mode to the active write. With structured spline XML as the sole format, the writer clears its active object IDs when serialization ends and emits structured records for inline spline writes. [XML writer](../HKX3/HKX/Internal/XMLSerializer.cs) · [Structured spline XML](Feature%20-%20Skyrim%20SE%20Spline%20Transform%20Codec.md#structured-spline-xml)

The regression tests exercise serializer reuse after successful and failed writes and check reentrancy rejection during a structured write. [Serializer reuse and reentrancy](../HKX3.Tests/SplineStructuredXmlTests.cs)

## 18. Share strict binary32 validation in the new spline XML readers

`e59e1ea` made the XML float parsing logic reusable across scalar and array reads. The sampled clip and structured spline readers from `67bda8c` now share the binary32 parser that requires tagged NaNs and the exact spellings `Infinity` and `-Infinity` for nonfinite values. Each reader retains its diagnostics, and ordinary packfile XML still accepts its legacy syntax. [Strict parser](../HKX3/HKX/Internal/XMLDeserializer.cs#L638) · [Sampled clip reader](../HKX3/HKX/SparseTransformClipXml.cs#L145) · [Spline record reader](../HKX3/HKX/Internal/SplineRecordXml.cs#L309)

The tests cover exact signed zero, tagged NaN payloads and both infinity bit patterns, along with diagnostics for overflow, noncanonical nonfinite spellings and malformed tokens. The ordinary XML regression verifies legacy NaN parsing. [Sampled clip round trip](../HKX3.Tests/SparseTransformClipXmlTests.cs#L18) · [Sampled clip diagnostics](../HKX3.Tests/SparseTransformClipXmlTests.cs#L133) · [Structured spline round trip](../HKX3.Tests/SplineStructuredXmlTests.cs#L46) · [Structured spline infinity bytes](../HKX3.Tests/SplineStructuredXmlTests.cs#L189) · [Structured spline diagnostics](../HKX3.Tests/SplineStructuredXmlTests.cs#L211) · [Legacy NaNs](../HKX3.Tests/PackFileStreamTests.cs#L398)

## Review verification

The original review inspected source and Git history and verified `git diff --check`. It proposed behavior checks for each item. The completed items record their regression coverage.
