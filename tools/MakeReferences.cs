// Makes small copies of the libraries that the mod is compiled against, so that it can be built without the game and without
// Unity, for example on GitHub. They only have the names and signatures of what the mod uses. All code is left out.
//
//   MakeReferences.exe <compiled mod> <folder with its source> <output folder> <folder with libraries>...
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class MakeReferences
{
    // What the compiler needs without anybody writing it: for "foreach", "await", "+" on strings, and so on.
    private const string SilentMembers = "Item GetEnumerator Current MoveNext Dispose GetAwaiter GetResult IsCompleted OnCompleted Add Invoke Concat Format "
        + "ToString Equals GetHashCode Length Count Delay value__ SetStateMachine Create Start SetResult SetException Task AwaitOnCompleted "
        + "AwaitUnsafeOnCompleted WrapNonExceptionThrows InitializeArray SustainedLowLatency DebuggingModes";
    private const string SilentTypes = "Object ValueType Enum Attribute Delegate MulticastDelegate Void String Array Exception IntPtr UIntPtr Nullable`1 "
        + "Boolean Byte SByte Char Int16 UInt16 Int32 UInt32 Int64 UInt64 Single Double Decimal Type IDisposable IAsyncResult AsyncCallback "
        + "RuntimeTypeHandle RuntimeFieldHandle RuntimeMethodHandle NotSupportedException ObsoleteAttribute Runtime.GCLatencyMode "
        + "Diagnostics.DebuggableAttribute Diagnostics.DebuggerHiddenAttribute Runtime.CompilerServices.RuntimeCompatibilityAttribute "
        + "Runtime.CompilerServices.CompilationRelaxationsAttribute Runtime.CompilerServices.CompilerGeneratedAttribute "
        + "Runtime.CompilerServices.AsyncStateMachineAttribute Runtime.CompilerServices.IteratorStateMachineAttribute "
        + "Runtime.CompilerServices.IAsyncStateMachine Runtime.CompilerServices.AsyncVoidMethodBuilder Runtime.CompilerServices.AsyncTaskMethodBuilder "
        + "Runtime.CompilerServices.AsyncTaskMethodBuilder`1 Runtime.CompilerServices.RuntimeHelpers Runtime.CompilerServices.TupleElementNamesAttribute";
    // The only attributes that stay, because the compiler acts on them.
    private const string Attributes = "ParamArrayAttribute AttributeUsageAttribute Reflection.DefaultMemberAttribute Runtime.CompilerServices.ExtensionAttribute "
        + "Runtime.CompilerServices.IsReadOnlyAttribute Runtime.CompilerServices.IsByRefLikeAttribute Runtime.CompilerServices.AsyncMethodBuilderAttribute";

    private static readonly HashSet<string> KeptAttributes = new HashSet<string>(Attributes.Split(' ').Select(name => "System." + name));
    private static readonly HashSet<string> Words = new HashSet<string>(SilentMembers.Split(' ')); // everything that has a name in the source
    private static readonly HashSet<IMemberDefinition> Used = new HashSet<IMemberDefinition>();     // what the compiled mod refers to
    private static readonly HashSet<TypeDefinition> Types = new HashSet<TypeDefinition>();
    private static readonly Queue<TypeDefinition> NewTypes = new Queue<TypeDefinition>();
    private static readonly HashSet<MethodDefinition> Methods = new HashSet<MethodDefinition>();
    private static readonly HashSet<FieldDefinition> Fields = new HashSet<FieldDefinition>();

    private sealed class Libraries : BaseAssemblyResolver
    {
        public readonly Dictionary<string, AssemblyDefinition> Loaded = new Dictionary<string, AssemblyDefinition>();
        private readonly string[] _folders; // the first one that has a library wins
        public Libraries(string[] folders) { _folders = folders; }

        public override AssemblyDefinition Resolve(AssemblyNameReference name, ReaderParameters parameters)
        {
            AssemblyDefinition library;
            if (Loaded.TryGetValue(name.Name, out library)) return library;
            string file = _folders.Select(folder => Path.Combine(folder, name.Name + ".dll")).FirstOrDefault(File.Exists);
            if (file == null) throw new AssemblyResolutionException(name);
            return Loaded[name.Name] = AssemblyDefinition.ReadAssembly(file, new ReaderParameters { AssemblyResolver = this, InMemory = true, ReadingMode = ReadingMode.Immediate });
        }
    }

    private static void Main(string[] args)
    {
        var libraries = new Libraries(args.Skip(3).ToArray());
        ModuleDefinition mod = ModuleDefinition.ReadModule(args[0], new ReaderParameters { AssemblyResolver = libraries });
        foreach (string file in Directory.GetFiles(args[1], "*.cs"))
            foreach (Match word in Regex.Matches(File.ReadAllText(file), @"[A-Za-z_]\w*")) Words.Add(word.Value);

        FindWhatIsUsed(mod, libraries);
        while (NewTypes.Count > 0) ChooseMembers(NewTypes.Dequeue());

        // An attribute can only be recognised while all types are still there.
        foreach (AssemblyDefinition library in libraries.Loaded.Values) RemoveAttributes(library);
        Directory.CreateDirectory(args[2]);
        foreach (AssemblyDefinition library in libraries.Loaded.Values.Where(library => library.MainModule.GetTypes().Any(Types.Contains) || library.MainModule.HasExportedTypes).ToList())
        {
            Strip(library);
            library.Write(Path.Combine(args[2], library.Name.Name + ".dll"));
        }
        Console.WriteLine("Wrote references with " + Types.Count + " types, " + Methods.Count + " methods and " + Fields.Count + " fields");
    }

    // ---- What to keep ----

    private static void FindWhatIsUsed(ModuleDefinition mod, Libraries libraries)
    {
        foreach (AssemblyNameReference name in mod.AssemblyReferences) libraries.Resolve(name, null);
        foreach (TypeReference type in mod.GetTypeReferences()) Keep(type);
        foreach (MemberReference member in mod.GetMemberReferences())
        {
            Keep(member.DeclaringType);
            var method = member as MethodReference;
            IMemberDefinition found = method != null ? (IMemberDefinition)method.Resolve() : ((FieldReference)member).Resolve();
            if (found != null) Used.Add(found);
        }

        // Some things only have a name in the source and leave nothing in the compiled mod: nameof, typeof, constants.
        foreach (AssemblyNameReference name in mod.AssemblyReferences)
            foreach (TypeDefinition type in libraries.Resolve(name, null).MainModule.GetTypes().Where(type => type.IsPublic).ToList())
            {
                string word = SimpleName(type);
                if (Words.Contains(word) || word.EndsWith("Attribute") && Words.Contains(word.Substring(0, word.Length - 9))) Keep(type);
            }

        libraries.Resolve(new AssemblyNameReference("UnityEngine", null), null); // only says in which library a type is
        foreach (string name in SilentTypes.Split(' ').Select(name => "System." + name).Concat(KeptAttributes))
            foreach (AssemblyDefinition library in libraries.Loaded.Values.ToList())
            {
                TypeDefinition type = library.MainModule.GetType(name);
                if (type == null) continue;
                Keep(type);
                if (name.EndsWith("Attribute")) foreach (MethodDefinition method in type.Methods.Where(method => method.IsConstructor && !method.IsStatic)) Used.Add(method);
            }
    }

    private static string SimpleName(TypeDefinition type) { return type.Name.Split('`')[0]; }

    private static void Keep(TypeReference type)
    {
        if (type == null || type is GenericParameter) return;
        var generic = type as GenericInstanceType;
        if (generic != null) foreach (TypeReference argument in generic.GenericArguments) Keep(argument);
        var modified = type as IModifierType;
        if (modified != null) Keep(modified.ModifierType);
        var special = type as TypeSpecification; // such as an array
        if (special != null) { Keep(special.ElementType); return; }

        TypeDefinition definition;
        try { definition = type.Resolve(); } catch (AssemblyResolutionException) { return; }
        for (; definition != null; definition = definition.DeclaringType)
            if (Types.Add(definition)) NewTypes.Enqueue(definition);
    }

    private static void KeepLimits(IGenericParameterProvider generic)
    {
        foreach (GenericParameter parameter in generic.GenericParameters)
            foreach (TypeReference limit in parameter.Constraints) Keep(limit);
    }

    private static void ChooseMembers(TypeDefinition type)
    {
        Keep(type.BaseType);
        KeepLimits(type);
        foreach (InterfaceImplementation implementation in type.Interfaces) Keep(implementation.InterfaceType);

        foreach (MethodDefinition method in type.Methods)
        {
            if (!IsWanted(method, Words.Contains(SimpleName(type)))) continue;
            Methods.Add(method);
            Keep(method.ReturnType);
            foreach (ParameterDefinition parameter in method.Parameters) Keep(parameter.ParameterType);
            KeepLimits(method);
        }
        foreach (FieldDefinition field in type.Fields)
        {
            bool shapesStruct = type.IsValueType && !field.IsStatic; // the compiler checks whether all of them have a value
            if (!Used.Contains(field) && type.Name != "DebuggingModes" && !shapesStruct && !Words.Contains(field.Name)) continue;
            Fields.Add(field);
            Keep(field.FieldType);
        }
    }

    private static bool IsWanted(MethodDefinition method, bool typeIsNamed)
    {
        string name = method.Name;
        if (name == ".cctor" || method.HasOverrides && method.IsPrivate) return false;
        if (Used.Contains(method)) return true;
        if (method.IsPrivate) return Words.Contains(name);
        if (name == ".ctor") return typeIsNamed || method.IsPublic;
        string word = Regex.Replace(name, "^(get|set|add|remove)_", "");
        return Words.Contains(word) || name.StartsWith("op_");
    }

    // ---- Leaving out the rest ----

    private static void RemoveAttributes(AssemblyDefinition library)
    {
        Clean(library);
        Clean(library.MainModule);
        foreach (TypeDefinition type in library.MainModule.GetTypes())
        {
            Clean(type);
            foreach (GenericParameter parameter in type.GenericParameters) Clean(parameter);
            foreach (InterfaceImplementation implementation in type.Interfaces) Clean(implementation);
            foreach (PropertyDefinition property in type.Properties) Clean(property);
            foreach (EventDefinition happening in type.Events) Clean(happening);
            foreach (FieldDefinition field in type.Fields) Clean(field);
            foreach (MethodDefinition method in type.Methods)
            {
                Clean(method);
                Clean(method.MethodReturnType);
                foreach (ParameterDefinition parameter in method.Parameters) Clean(parameter);
                foreach (GenericParameter parameter in method.GenericParameters) Clean(parameter);
            }
        }
    }

    private static void Clean(ICustomAttributeProvider thing)
    {
        foreach (CustomAttribute attribute in thing.CustomAttributes.Where(attribute => !KeptAttributes.Contains(attribute.AttributeType.FullName)).ToList())
            thing.CustomAttributes.Remove(attribute);
    }

    private static void Strip(AssemblyDefinition library)
    {
        ModuleDefinition module = library.MainModule;
        module.Resources.Clear();
        module.EntryPoint = null;
        module.Attributes &= ~ModuleAttributes.StrongNameSigned;
        library.SecurityDeclarations.Clear();
        foreach (ExportedType elsewhere in module.ExportedTypes.ToList())
        {
            TypeDefinition type = null;
            try { type = elsewhere.Resolve(); } catch (AssemblyResolutionException) { }
            if (type == null || !Types.Contains(type)) module.ExportedTypes.Remove(elsewhere);
        }
        foreach (TypeDefinition type in module.GetTypes().ToList())
        {
            if (Types.Contains(type)) StripType(type);
            else if (type.Name == "<Module>") { type.Methods.Clear(); type.Fields.Clear(); }
            else if (type.DeclaringType != null) type.DeclaringType.NestedTypes.Remove(type);
            else module.Types.Remove(type);
        }
    }

    private static void StripType(TypeDefinition type)
    {
        type.SecurityDeclarations.Clear();
        foreach (PropertyDefinition property in type.Properties.ToList())
        {
            if (property.GetMethod != null && !Methods.Contains(property.GetMethod)) property.GetMethod = null;
            if (property.SetMethod != null && !Methods.Contains(property.SetMethod)) property.SetMethod = null;
            property.OtherMethods.Clear();
            if (property.GetMethod == null && property.SetMethod == null) type.Properties.Remove(property);
        }
        foreach (EventDefinition happening in type.Events.ToList())
            if (!Methods.Contains(happening.AddMethod) || !Methods.Contains(happening.RemoveMethod)) type.Events.Remove(happening);

        foreach (MethodDefinition method in type.Methods.ToList())
        {
            if (!Methods.Contains(method)) { type.Methods.Remove(method); continue; }
            method.MethodReturnType.MarshalInfo = null;
            foreach (ParameterDefinition parameter in method.Parameters) parameter.MarshalInfo = null;
            method.SecurityDeclarations.Clear();
            method.Overrides.Clear();
            if (method.IsAbstract || method.IsRuntime) continue;
            if (method.HasPInvokeInfo) method.PInvokeInfo = null;
            method.IsPInvokeImpl = false;
            method.ImplAttributes = 0;
            method.Body = new MethodBody(method);
            method.Body.GetILProcessor().Emit(OpCodes.Ldnull);
            method.Body.GetILProcessor().Emit(OpCodes.Throw);
        }
        foreach (FieldDefinition field in type.Fields.ToList())
        {
            if (!Fields.Contains(field)) { type.Fields.Remove(field); continue; }
            field.MarshalInfo = null;
            field.InitialValue = new byte[0];
        }
    }
}
