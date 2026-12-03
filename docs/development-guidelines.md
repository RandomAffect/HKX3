# Development guidelines for avoiding rework

Before editing, trace a representative operation from its normal entry points to its result and side effects. Identify where its rules are defined, where its input is validated, and who owns its temporary state. Use the patterns below to decide what to simplify and which behavior to verify.

## One rule needs edits in several places

Give each rule an authoritative owner and derive dependent values from it. A collection that already defines its size can supply that size to its encoder. Readers and writers that must agree on field order can share an ordered definition. Look for other consumers of a changed rule, including validation, repair, and alternate entry points, before assuming the change is complete.

## Similar code has different reasons to change

Share the smallest operation whose callers must stay in sync. Two workflows may use the same encoding routine while choosing different defaults or reporting errors in different contexts. Keep those decisions with the callers. If a shared helper needs mode flags, type checks, or knowledge of which caller invoked it, check whether a smaller shared operation would make both paths easier to follow.

## Validation depends on which entry point was used

Enforce each invariant at the first boundary that has enough information to check it. If every caller depends on it, put the check in the API that owns the contract. Validate prerequisites before resolving references, modifying a destination, or publishing results. Return a validated result that callers can use directly. Repeat a check where a separate trust boundary or a resource that can change requires it.

## A common representation hides meaningful differences

Identify which distinctions callers or stored data depend on before consolidating parsing or conversion. Preserve the meaning of absent, empty, null, and invalid values where the contract distinguishes them. Keep compatibility and repair rules explicit. For example, an import may accept older syntax and preserve its original data, while a repair command deliberately rewrites it. Preserve exact bytes, ordering, or identity where consumers rely on them.

## Correctness depends on state left by an earlier call

Scope temporary options, buffers, and resources to the operation that owns them. If a reusable instance must hold active call state, release it on every exit and enforce the instance's concurrency or reentrancy contract. When an operation requires separate input and output resources, check their actual identity before making changes. Stage and validate changes before publishing where practical, and document which outputs can be partial on failure.

## The same data is read, parsed, or copied repeatedly

Reuse data already read or validated when its lifetime and meaning permit it. Measure the cost before optimizing a path. Keep additional passes that serve a clear purpose, such as validating a count before writing into fixed storage. Transfer a buffer without copying only when the producer can give up every writable reference and the receiver can uphold its ownership guarantees.

## Tests can pass while the contract changes

Test through the entry points callers use. When changing both a reader and a writer, use an existing fixture or independent expected output alongside the round trip. Two implementations can agree on the same error. Assert the observable behavior at risk, including exact output, diagnostics, ordering, and side effects. For reusable operations or writes, exercise the relevant failure and retry paths and verify what remains usable afterward.
