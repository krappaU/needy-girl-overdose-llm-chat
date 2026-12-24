// Makes the .NET libraries that BepInEx and the mod need to run in NEEDY GIRL OVERDOSE.
//
//   MakeLibraries.exe <library folder of a Unity editor> <the game's Managed folder> <output folder>
//
// The game (Unity 2022.3, Mono) ships copies of mscorlib, System and System.Core from which Unity removed everything
// the game itself doesn't use, and BepInEx needs some of it. Mono.Security belongs to System, which can't open a secure
// connection (https) with the game's copy of it. A Unity editor has complete copies, but they have to fit the game.
// This tool checks that before it writes anything:
//   * mscorlib carries the same version string, which is the Mono runtime's own compatibility stamp;
//   * every type the game's copies still have exists in the complete ones, with the same instance fields in the same
//     order in mscorlib (the runtime reads those objects directly);
//   * every method the game or the runtime could call exists, in mscorlib also with the same kind of implementation.
// Two known differences are repaired:
//   * Unity 6 editors read GC handles by dereferencing them, which older runtimes don't support.
//     GCHandle.CanDereferenceHandle now returns false, and the library uses the older way that it still contains.
//   * Unity also removed methods from interfaces, together with their implementations in the game's own classes.
//     With the complete interface those classes would no longer load. Such methods get a default implementation
//     that throws NotSupportedException.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class MakeLibraries
{
    static readonly string[] Names = { "mscorlib", "System", "System.Core", "Mono.Security" };
    static readonly List<string> Problems = new List<string>();

    static int Main(string[] args)
    {
        if (args.Length != 3)
        {
            Console.Error.WriteLine("usage: MakeLibraries <library folder of a Unity editor> <the game's Managed folder> <output folder>");
            return 2;
        }
        string editor = args[0], managed = args[1], output = args[2];

        // Everything is looked up the way the game will find it later: the complete libraries first, then the game's own.
        var resolver = new Resolver(editor, managed);
        Dictionary<string, ModuleDefinition> full = Names.ToDictionary(n => n, n => resolver.Load(Path.Combine(editor, n + ".dll")));
        foreach (string name in Names)
            Compare(name, full[name], ModuleDefinition.ReadModule(Path.Combine(managed, name + ".dll")));
        if (Problems.Count > 0)
        {
            Console.Error.WriteLine("These libraries don't fit the game:");
            foreach (string problem in Problems.Take(20)) Console.Error.WriteLine("  " + problem);
            if (Problems.Count > 20) Console.Error.WriteLine("  ... and " + (Problems.Count - 20) + " more");
            return 1;
        }

        RepairHandles(full["mscorlib"]);
        int repaired = FillGaps(resolver, managed, true);
        int left = FillGaps(resolver, managed, false);
        Console.WriteLine("Interface methods with a new default implementation: " + repaired + ", still missing: " + left);
        if (left > 0) return 1;

        Directory.CreateDirectory(output);
        foreach (string name in Names) full[name].Write(Path.Combine(output, name + ".dll"));
        Console.WriteLine("Wrote " + string.Join(", ", Names) + " to " + output);
        return 0;
    }

    // ---- Do they fit? ----

    static void Compare(string name, ModuleDefinition full, ModuleDefinition game)
    {
        bool core = name == "mscorlib"; // the only one with members that the runtime itself depends on
        if (core && (Version(game) == null || Version(game) != Version(full)))
            Problems.Add("mscorlib version differs: game " + Version(game) + ", editor " + Version(full));

        var fullTypes = full.GetTypes().GroupBy(t => t.FullName).ToDictionary(g => g.Key, g => g.First());
        int types = 0, methods = 0;
        foreach (TypeDefinition type in game.GetTypes())
        {
            // Compiler-generated helpers may be named differently in another build, and nothing outside the library uses them.
            if (type.FullName.Contains("<") || !core && !IsVisible(type)) continue;
            types++;
            TypeDefinition other;
            if (!fullTypes.TryGetValue(type.FullName, out other)) { Problems.Add(name + ": no type " + type.FullName); continue; }

            // Unused fields can be missing from the game's copy, so compare what is left, in order.
            List<string> fields = Fields(type);
            if (core && !fields.SequenceEqual(Fields(other).Where(fields.Contains))) Problems.Add(name + ": different fields in " + type.FullName);

            var twins = other.Methods.GroupBy(m => m.FullName).ToDictionary(g => g.Key, g => g.First());
            foreach (MethodDefinition method in type.Methods)
            {
                // "$__StrippedN_" are placeholders that Unity leaves behind in COM interfaces.
                if (method.Name.StartsWith("$__Stripped") || !core && !(method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly)) continue;
                methods++;
                MethodDefinition twin;
                if (!twins.TryGetValue(method.FullName, out twin)) Problems.Add(name + ": no method " + method.FullName);
                else if (core && Kind(method) != Kind(twin)) Problems.Add(name + ": different kind of method " + method.FullName);
            }
        }
        Console.WriteLine(name + ": compared " + types + " types and " + methods + " methods");
    }

    static bool IsVisible(TypeDefinition type)
    {
        return type.IsNested ? (type.IsNestedPublic || type.IsNestedFamily || type.IsNestedFamilyOrAssembly) && IsVisible(type.DeclaringType) : type.IsPublic;
    }

    static string Version(ModuleDefinition module)
    {
        TypeDefinition environment = module.GetType("System.Environment");
        FieldDefinition field = environment == null ? null : environment.Fields.FirstOrDefault(f => f.Name == "mono_corlib_version");
        return field == null ? null : field.Constant as string;
    }

    static List<string> Fields(TypeDefinition type)
    {
        return type.Fields.Where(f => !f.IsStatic).Select(f => f.FieldType.FullName + " " + f.Name).ToList();
    }

    static string Kind(MethodDefinition m)
    {
        return m.IsInternalCall ? "internal call" : m.IsPInvokeImpl ? "native" : m.IsRuntime ? "runtime" : m.HasBody ? "managed" : "abstract";
    }

    // ---- Repairs ----

    static void RepairHandles(ModuleDefinition mscorlib)
    {
        MethodDefinition method = mscorlib.GetType("System.Runtime.InteropServices.GCHandle").Methods.FirstOrDefault(m => m.Name == "CanDereferenceHandle");
        if (method == null) return; // older editors don't have it
        method.Body = new MethodBody(method);
        ILProcessor il = method.Body.GetILProcessor();
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Ret);
        Console.WriteLine("Changed GCHandle.CanDereferenceHandle to return false");
    }

    /// <summary>Finds the interface methods that a class of the game doesn't implement. Returns how many there are.</summary>
    static int FillGaps(Resolver resolver, string managed, bool repair)
    {
        var missing = new HashSet<MethodDefinition>();
        foreach (string file in Directory.GetFiles(managed, "*.dll"))
        {
            if (Names.Contains(Path.GetFileNameWithoutExtension(file))) continue;
            foreach (TypeDefinition type in resolver.Load(file).GetTypes())
            {
                if (type.IsInterface || type.IsAbstract) continue;
                List<TypeDefinition> family = Family(type);
                var interfaces = new HashSet<TypeDefinition>();
                foreach (TypeDefinition member in family)
                    foreach (InterfaceImplementation i in member.Interfaces) AddInterfaces(i.InterfaceType, interfaces);

                List<MethodDefinition> methods = family.SelectMany(t => t.Methods).Where(m => !m.IsStatic).ToList();
                // Explicit implementations, including the default ones that another interface may provide
                List<MethodReference> overrides = family.Concat(interfaces).SelectMany(t => t.Methods).SelectMany(m => m.Overrides).ToList();
                foreach (TypeDefinition i in interfaces.Where(i => Names.Contains(i.Module.Assembly.Name.Name)))
                    foreach (MethodDefinition method in i.Methods.Where(m => m.IsAbstract && !m.IsStatic))
                        if (!methods.Any(m => Fits(m, method)) && !overrides.Any(o => Fits(o, method) && Find(o.DeclaringType) == i))
                            missing.Add(method);
            }
        }
        if (repair) foreach (MethodDefinition method in missing) ThrowNotSupported(method);
        return missing.Count;
    }

    static List<TypeDefinition> Family(TypeDefinition type)
    {
        var family = new List<TypeDefinition>();
        for (; type != null; type = type.BaseType == null ? null : Find(type.BaseType)) family.Add(type);
        return family;
    }

    static void AddInterfaces(TypeReference reference, HashSet<TypeDefinition> found)
    {
        TypeDefinition type = Find(reference);
        if (type == null || !found.Add(type)) return;
        foreach (InterfaceImplementation i in type.Interfaces) AddInterfaces(i.InterfaceType, found);
    }

    static TypeDefinition Find(TypeReference reference)
    {
        try { return reference.Resolve(); }
        catch (AssemblyResolutionException) { return null; }
    }

    /// <summary>Same name and parameters. Parameters that depend on a type argument, like the T of IList&lt;T&gt;, fit anything.</summary>
    static bool Fits(MethodReference method, MethodReference wanted)
    {
        if (method.Name != wanted.Name || method.Parameters.Count != wanted.Parameters.Count || method.GenericParameters.Count != wanted.GenericParameters.Count) return false;
        for (int i = 0; i < wanted.Parameters.Count; i++)
        {
            TypeReference type = wanted.Parameters[i].ParameterType;
            if (!type.ContainsGenericParameter && type.FullName != method.Parameters[i].ParameterType.FullName) return false;
        }
        return true;
    }

    static void ThrowNotSupported(MethodDefinition method)
    {
        ModuleDefinition module = method.Module;
        TypeReference exception = module.GetType("System.NotSupportedException")
            ?? new TypeReference("System", "NotSupportedException", module, module.AssemblyReferences.First(a => a.Name == "mscorlib"));
        method.IsAbstract = false;
        method.Body = new MethodBody(method);
        ILProcessor il = method.Body.GetILProcessor();
        il.Emit(OpCodes.Newobj, new MethodReference(".ctor", module.TypeSystem.Void, exception) { HasThis = true });
        il.Emit(OpCodes.Throw);
    }

    sealed class Resolver : BaseAssemblyResolver
    {
        readonly Dictionary<string, AssemblyDefinition> _loaded = new Dictionary<string, AssemblyDefinition>();
        readonly string _editor, _managed;

        public Resolver(string editor, string managed) { _editor = editor; _managed = managed; }

        public ModuleDefinition Load(string file)
        {
            string name = Path.GetFileNameWithoutExtension(file);
            AssemblyDefinition assembly;
            if (!_loaded.TryGetValue(name, out assembly))
                _loaded[name] = assembly = AssemblyDefinition.ReadAssembly(file, new ReaderParameters { AssemblyResolver = this, InMemory = true });
            return assembly.MainModule;
        }

        public override AssemblyDefinition Resolve(AssemblyNameReference reference, ReaderParameters parameters)
        {
            string file = Path.Combine(Names.Contains(reference.Name) ? _editor : _managed, reference.Name + ".dll");
            if (!File.Exists(file)) throw new AssemblyResolutionException(reference);
            return Load(file).Assembly;
        }
    }
}
