# How the per-platform storage is delivered

`NativeCULong` mirrors the platform contract of C's `unsigned long`, which is **not** the same width
everywhere:

| Platform                     | C `unsigned long` | `NativeCULong` storage |
|------------------------------|-------------------|------------------------|
| Windows (32-bit and 64-bit)  | 32-bit            | 32-bit                 |
| Unix 32-bit (ILP32)          | 32-bit            | 32-bit                 |
| Unix 64-bit (LP64)           | 64-bit            | 64-bit                 |

64-bit Windows is the awkward case: it is LLP64, so a pointer is 8 bytes but `long` is only 4. Every
other supported target has `unsigned long` equal to pointer width.

## One assembly, with the width from the runtime

`NativeCULong`'s only field is the BCL's
[`CULong`](https://learn.microsoft.com/dotnet/api/system.runtime.interopservices.culong). The runtime
compiles `CULong` into its CoreLib separately for each OS: as a `uint` on Windows and as an `nuint`
elsewhere. A struct whose only field is a `CULong` has `CULong`'s size, alignment and layout, so
`NativeCULong` takes its width from the CoreLib of the process that loads it, and the package needs
only one build, in `lib/net10.0`.

Inside the type, each member whose result depends on the width checks
`Unsafe.SizeOf<CULong>() == 4` and works on a `uint` or an `nuint` accordingly. The JIT and ILC treat
that size as a constant, so only one side of each check is compiled into the generated code.

That holds for every way an assembly gets loaded: from an application's `.deps.json`, from a
self-contained or NativeAOT publish, and from a host that loads the DLL by path into an
`AssemblyLoadContext` with no dependency resolver, as PowerShell's `Import-Module` and plugin hosts do.

## Up to 1.6.0: two builds of one assembly

Up to version 1.6.0 the storage was a `uint` or an `nuint` chosen at compile time, so the package
shipped two builds of the same assembly: the `nuint` build in `lib/net10.0`, and a `uint` build in
`runtimes/win-x64/lib/net10.0` and `runtimes/win-arm64/lib/net10.0`, which the RID graph selected on
64-bit Windows. A host that does not resolve RID-specific assets loaded the `lib/net10.0` build there,
and so an 8-byte `NativeCULong` where C's `unsigned long` is 4 bytes. Basing the storage on `CULong`
removed both the second build and that failure.

If you publish ReadyToRun images of code that embeds `NativeCULong`, rebuild them against the new
version, as for any upgrade of a dependency whose types your precompiled code lays out.

## Compile time and run time

The width of `NativeCULong` is never known when a consumer compiles: it is resolved by the runtime
when the type is loaded, and by ILC at a NativeAOT publish, which is RID-specific. So `sizeof`,
`Marshal.SizeOf`, `Unsafe.SizeOf`, and any struct embedding `NativeCULong` all reflect the platform
the code runs on.

The one thing this cannot support is a compile-time constant whose value depends on the storage
width, because a `const` is inlined into the consumer when it compiles, on whatever OS it is built on.
Accordingly, `NativeCULong` exposes none.
