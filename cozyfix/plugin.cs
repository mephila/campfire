using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using AsmResolver.DotNet;
using AsmResolver.DotNet.Serialized;
using AsmResolver.DotNet.Signatures;
using HarmonyLib;
using MelonLoader;
using MelonLoader.Utils;

[assembly: MelonInfo(typeof(CozyFix.Plugin), "cozyfix", "1.0.0", "mephila")]
[assembly: MelonGame("Kitbash Games", "Cozy Campfire Club")]

namespace CozyFix
{
    public class Plugin : MelonPlugin
    {
        const string Generator = "Il2CppAssemblyGenerator";
        static MelonLogger.Instance _log;
        static HarmonyLib.Harmony _harmony;
        static bool _patched;

        static readonly HashSet<string> InputSkip = new HashSet<string> { "HLG.Runtime", "Unity.VisualEffectGraph.Runtime" };
        readonly HashSet<string> _removed = new HashSet<string>();
        readonly HashSet<AssemblyDefinition> _changed = new HashSet<AssemblyDefinition>();

        static Plugin _self;

        public override void OnPreInitialization()
        {
            _self = this;
            _log = LoggerInstance;
            _harmony = HarmonyInstance;
            AppDomain.CurrentDomain.AssemblyLoad += (s, e) => Hook(e.LoadedAssembly);
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) Hook(a);
        }

        static void Hook(Assembly a)
        {
            if (_patched || a == null || a.GetName().Name != Generator) return;
            _patched = true;
            try
            {
                var interop = a.GetType("MelonLoader.Il2CppAssemblyGenerator.Packages.Il2CppInterop");
                var execute = interop == null ? null : AccessTools.Method(interop, "Execute");
                if (execute == null) { _log.Warning("no Il2CppInterop.Execute in " + Generator); return; }
                _harmony.Patch(execute, prefix: new HarmonyMethod(typeof(Plugin), nameof(BeforeInterop)));
            }
            catch (Exception e) { _log.Error(e); }
        }

        static void BeforeInterop()
        {
            try
            {
                string dir = Path.Combine(MelonEnvironment.Il2CppAssemblyGeneratorDirectory, "Cpp2IL", "cpp2il_out");
                if (!Directory.Exists(dir)) { _log.Warning("no " + dir); return; }
                _self.Clean(dir);
            }
            catch (Exception e) { _log.Error(e); }
        }

        void Clean(string dir)
        {
            _removed.Clear();
            _changed.Clear();
            var files = new Dictionary<AssemblyDefinition, string>();
            var source = new List<AssemblyDefinition>();
            foreach (var f in Directory.GetFiles(dir, "*.dll"))
            {
                var m = ModuleDefinition.FromBytes(File.ReadAllBytes(f), new ModuleReaderParameters(dir));
                if (m.Assembly == null) continue;
                source.Add(m.Assembly);
                files[m.Assembly] = f;
            }

            DropTypes(source);
            var names = Names(source);
            foreach (var a in source)
                if (InputSkip.Contains(a.Name.ToString())) DropInput(a);
            foreach (var a in source) DropMembers(a, names);

            foreach (var a in _changed)
                a.ManifestModule.Write(files[a]);
            _log.Msg("cleaned " + _changed.Count + " of " + source.Count + " assemblies for interop generation");
        }

        void DropTypes(List<AssemblyDefinition> source)
        {
            bool again = true;
            while (again)
            {
                again = false;
                var names = Names(source);
                foreach (var a in source)
                    foreach (var t in a.ManifestModule.GetAllTypes().ToList())
                    {
                        bool bad = t.BaseType != null && !Ok(t.BaseType.ToTypeSignature(), names);
                        foreach (var i in t.Interfaces) if (i.Interface != null && !Ok(i.Interface.ToTypeSignature(), names)) bad = true;
                        if (!bad) continue;
                        _removed.Add(t.FullName);
                        if (t.DeclaringType != null) t.DeclaringType.NestedTypes.Remove(t); else a.ManifestModule.TopLevelTypes.Remove(t);
                        _changed.Add(a);
                        _log.Msg("dropped type " + t.FullName);
                        again = true;
                    }
            }
        }

        void DropInput(AssemblyDefinition a)
        {
            foreach (var t in a.ManifestModule.GetAllTypes())
            {
                var gone = new HashSet<MethodDefinition>();
                foreach (var m in t.Methods.ToList())
                {
                    string sig = m.Signature == null ? "" : m.Signature.ReturnType?.FullName + "|" + string.Join("|", m.Signature.ParameterTypes.Select(p => p.FullName));
                    if (!sig.Contains("UnityEngine.InputSystem")) continue;
                    t.Methods.Remove(m);
                    gone.Add(m);
                }
                foreach (var f in t.Fields.ToList())
                    if ((f.Signature?.FieldType?.FullName ?? "").Contains("UnityEngine.InputSystem")) { t.Fields.Remove(f); _changed.Add(a); }
                foreach (var p in t.Properties.ToList())
                    if (p.Semantics.Any(x => gone.Contains(x.Method)) || (p.Signature?.ReturnType?.FullName ?? "").Contains("UnityEngine.InputSystem")) t.Properties.Remove(p);
                foreach (var e in t.Events.ToList())
                    if (e.Semantics.Any(x => gone.Contains(x.Method))) t.Events.Remove(e);
                if (gone.Count > 0)
                {
                    _changed.Add(a);
                    _log.Msg("dropped " + gone.Count + " input methods in " + t.FullName);
                }
            }
        }

        void DropMembers(AssemblyDefinition a, Dictionary<string, HashSet<string>> names)
        {
            foreach (var t in a.ManifestModule.GetAllTypes())
            {
                foreach (var f in t.Fields.ToList())
                    if (!Ok(f.Signature?.FieldType, names)) { t.Fields.Remove(f); _changed.Add(a); _log.Msg("dropped field " + t.FullName + "." + f.Name); }
                var gone = new HashSet<MethodDefinition>();
                foreach (var m in t.Methods.ToList())
                {
                    bool bad = m.Signature != null && (!Ok(m.Signature.ReturnType, names) || m.Signature.ParameterTypes.Any(p => !Ok(p, names)));
                    if (!bad) continue;
                    t.Methods.Remove(m);
                    gone.Add(m);
                    _changed.Add(a);
                    _log.Msg("dropped method " + t.FullName + "." + m.Name);
                }
                foreach (var p in t.Properties.ToList())
                    if (p.Semantics.Any(x => gone.Contains(x.Method)) || !Ok(p.Signature?.ReturnType, names)) { t.Properties.Remove(p); _changed.Add(a); }
                foreach (var e in t.Events.ToList())
                    if (e.Semantics.Any(x => gone.Contains(x.Method))) { t.Events.Remove(e); _changed.Add(a); }
            }
        }

        static Dictionary<string, HashSet<string>> Names(List<AssemblyDefinition> source)
        {
            var names = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in source)
            {
                var set = new HashSet<string>();
                foreach (var t in a.ManifestModule.GetAllTypes()) set.Add(t.FullName);
                names[a.Name.ToString()] = set;
            }
            return names;
        }

        bool Ok(TypeSignature sig, Dictionary<string, HashSet<string>> names)
        {
            if (sig == null) return true;
            foreach (var leaf in Leaves(sig))
            {
                if (leaf == null) return false;
                var top = leaf;
                while (top.DeclaringType != null) top = top.DeclaringType;
                if (_removed.Contains(leaf.FullName) || _removed.Contains(top.FullName)) return false;
                var scope = top.Scope;
                string asm = scope is AssemblyReference ar ? ar.Name.ToString() : scope is ModuleDefinition md ? md.Assembly?.Name.ToString() : null;
                if (asm == null) continue;
                HashSet<string> set;
                if (!names.TryGetValue(asm, out set) || !set.Contains(leaf.FullName)) return false;
                TypeDefinition res = null;
                try { res = leaf.Resolve(); } catch { }
                if (res == null) return false;
            }
            return true;
        }

        static IEnumerable<ITypeDefOrRef> Leaves(TypeSignature sig)
        {
            if (sig is GenericInstanceTypeSignature g)
            {
                yield return g.GenericType;
                foreach (var x in g.TypeArguments) foreach (var y in Leaves(x)) yield return y;
            }
            else if (sig is FunctionPointerTypeSignature || sig is CustomModifierTypeSignature || sig is SentinelTypeSignature) yield return null;
            else if (sig is TypeDefOrRefSignature d) yield return d.Type;
            else if (sig is TypeSpecificationSignature s) foreach (var y in Leaves(s.BaseType)) yield return y;
        }
    }
}
