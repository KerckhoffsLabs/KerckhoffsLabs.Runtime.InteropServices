using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;

// Loads KerckhoffsLabs.Runtime.InteropServices.dll from the path given, into an AssemblyLoadContext with no
// dependency resolver, as PowerShell's Import-Module and plugin hosts do. Such a host never consults the
// package's RID graph or a .deps.json, so up to 1.6.0 it got the lib/net10.0 (nuint) build on 64-bit
// Windows, 8 bytes wide where C's unsigned long is 4. Asserts that the type loaded this way is the width
// of C's unsigned long (4 bytes on Windows, pointer width on Unix) and round-trips values at that width.
// Exit code is the verdict.

if (args.Length != 1)
{
    Console.Error.WriteLine("usage: LoadContext <path to KerckhoffsLabs.Runtime.InteropServices.dll>");
    return 2;
}

string path = Path.GetFullPath(args[0]);
bool win = OperatingSystem.IsWindows();
int expected = win ? 4 : IntPtr.Size;

AssemblyLoadContext context = new("no-resolver");
Assembly assembly = context.LoadFromAssemblyPath(path);
Type type = assembly.GetType("KerckhoffsLabs.Runtime.InteropServices.NativeCULong", throwOnError: true)!;

int unsafeSize = (int)typeof(Unsafe).GetMethod(nameof(Unsafe.SizeOf))!.MakeGenericMethod(type).Invoke(null, null)!;
int marshalSize = Marshal.SizeOf(type);

PropertyInfo value = type.GetProperty("Value")!;
nuint fromUInt = (nuint)value.GetValue(Activator.CreateInstance(type, uint.MaxValue))!;

MethodInfo fromULong = type.GetMethods(BindingFlags.Public | BindingFlags.Static)
    .Single(m => m.Name == "op_Explicit" && m.ReturnType == type && m.GetParameters()[0].ParameterType == typeof(ulong));
ulong twoToThe32Plus7 = 0x1_0000_0007UL;
ulong wrapped = (nuint)value.GetValue(fromULong.Invoke(null, [twoToThe32Plus7]))!;
ulong expectedWrapped = expected == 4 ? 7UL : twoToThe32Plus7;

Console.WriteLine($"OS={(win ? "windows" : "unix")} RID={RuntimeInformation.RuntimeIdentifier} Arch={RuntimeInformation.ProcessArchitecture}");
Console.WriteLine($"Loaded {assembly.FullName} from {path} into '{AssemblyLoadContext.GetLoadContext(assembly)?.Name}'");
Console.WriteLine($"NativeCULong: Unsafe={unsafeSize} Marshal={marshalSize} (expected {expected})");
Console.WriteLine($"new(uint.MaxValue).Value = {fromUInt} (expected {uint.MaxValue})");
Console.WriteLine($"((NativeCULong)0x1_0000_0007UL).Value = 0x{wrapped:X} (expected 0x{expectedWrapped:X})");

bool ok = unsafeSize == expected && marshalSize == expected
       && fromUInt == uint.MaxValue
       && wrapped == expectedWrapped;
Console.WriteLine(ok ? "PASS" : "FAIL");
return ok ? 0 : 1;
