// Licensed under the MIT License

namespace KerckhoffsLabs.Runtime.InteropServices.Tests;

/// <summary>
/// Storage-width predicates for <c>NativeCULong</c>. Centralized so that the
/// rule (32-bit on Windows or x86, 64-bit on Unix LP64) is expressed once
/// and any future refinement applies everywhere.
/// </summary>
internal static class PlatformLayout
{
    // NativeCULong's storage is the BCL's CULong, whose width CoreLib fixes per OS, so the width is
    // the host's: one build of the library and of these tests is 32-bit on Windows and 64-bit on
    // 64-bit Unix. The predicate states the C ABI rule directly (unsigned long is 32-bit on Windows,
    // LLP64, and on every 32-bit target, and pointer-width elsewhere) rather than asking CULong, so
    // that the tests do not take the width from the implementation under test.
    //
    // Public because xUnit's [Fact(SkipUnless = ..., SkipType = typeof(PlatformLayout))] only
    // resolves public static bool properties (xUnit1054).
    public static bool Has32BitStorage => OperatingSystem.IsWindows() || IntPtr.Size == 4;
    public static bool Has64BitStorage => !Has32BitStorage;

    public static bool NativeCULongConstructorCanOverflow => IntPtr.Size != 4 && Has32BitStorage;
    public static bool NativeCULongConstructorCannotOverflow => !NativeCULongConstructorCanOverflow;
}
