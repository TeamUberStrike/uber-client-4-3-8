using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

if (args.Length != 3)
    throw new ArgumentException("Usage: PatchSdkEmptyResponse <original.dll> <patched.dll> <Unity editor data directory>");

const string OriginalHash = "4695700b2307a75074c205fb9e967ceff78f147697981d831eb234877675b9b4";
if (!string.Equals(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(args[0]))), OriginalHash, StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("Expected the unmodified SDK from main at 2f93e6f8. Refusing to patch a different binary.");

using var resolver = new DefaultAssemblyResolver();
resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(args[0])));
resolver.AddSearchDirectory(Path.Combine(args[2], "MonoBleedingEdge", "lib", "mono", "4.5"));
resolver.AddSearchDirectory(Path.Combine(args[2], "Managed", "UnityEngine"));
using var assembly = AssemblyDefinition.ReadAssembly(args[0], new ReaderParameters { AssemblyResolver = resolver });
if (assembly.Name.HasPublicKey)
    throw new InvalidOperationException("Signed SDKs must be rebuilt from source.");

var soap = assembly.MainModule.Types.Single(t => t.FullName == "UberStrike.WebService.Unity.SoapClient");
var state = soap.NestedTypes.Single(t => t.Name.StartsWith("<MakeRequest>"));
var method = state.Methods.Single(m => m.Name == "MoveNext");
var length = method.Body.Instructions.Single(i => i.Offset == 0x1e0 && i.OpCode == OpCodes.Ldlen);
if (length.Previous.Operand is not MethodReference getter || getter.Name != "get_bytes" || getter.DeclaringType.FullName != "UnityEngine.WWW" || length.Next.OpCode != OpCodes.Conv_I4)
    throw new InvalidOperationException("Unexpected MakeRequest body; no patch applied.");

// Equivalent to request.bytes?.Length ?? 0 in RecordWebServiceEnd.
// Keep the original array-length path for nonempty responses and supply zero for null.
method.Body.SimplifyMacros();
var afterLength = length.Next.Next;
var il = method.Body.GetILProcessor();
foreach (var instruction in new[] {
    il.Create(OpCodes.Dup),
    il.Create(OpCodes.Brtrue, length),
    il.Create(OpCodes.Pop),
    il.Create(OpCodes.Ldc_I4_0),
    il.Create(OpCodes.Br, afterLength)
})
    il.InsertBefore(length, instruction);
method.Body.OptimizeMacros();

assembly.Write(args[1], new WriterParameters { DeterministicMvid = true, Timestamp = 0 });
Console.WriteLine("Patched SoapClient response-byte statistics; assembly identity and statistics setting are unchanged.");
