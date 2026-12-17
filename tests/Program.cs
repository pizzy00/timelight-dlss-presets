// SPDX-License-Identifier: GPL-3.0-or-later
// Load the packaged mod and managed API only. Never start the game or enter GPU code.
using System.Reflection;
using System.Runtime.Loader;
using System.Runtime.CompilerServices;

try
{
    if (args.Length < 2) throw new ArgumentException("Checks <game directory> <mod folder> [client DLL]");
    var dir = Path.GetFullPath(args[0]);
    var folder = Path.GetFullPath(args[1]);
    var load = AssemblyLoadContext.Default;
    load.Resolving += (ctx, name) =>
    {
        var path = Path.Combine(dir, name.Name + ".dll");
        return File.Exists(path) ? ctx.LoadFromAssemblyPath(path) : null;
    };
    Assembly Client(string name) => load.LoadFromAssemblyPath(Path.Combine(dir, name + ".dll"));
    var client = args.Length > 2 ? load.LoadFromAssemblyPath(Path.GetFullPath(args[2])) : Client("MeitouClient");
    var core = Client("Meitou.Core");
    var harmony = Client("0Harmony");
    const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    void Check(bool ok, string why) { if (!ok) throw new Exception(why); }
    object New(Type t, params object[] values) => Activator.CreateInstance(t, flags & ~BindingFlags.Static, null, values, null);
    object Get(object obj, string key) => obj.GetType().GetProperty(key, flags)?.GetValue(obj) ?? obj.GetType().GetField(key, flags)?.GetValue(obj);
    Type ModType(string name) => client.GetType("Meitou.Modding." + name, true);
    Check(client.GetName().Version >= new Version(0, 29, 0, 0), "Expected >= 0.29.0");
    string file = Path.Combine(folder, "meitou.json");
    var manifest = core.GetType("Meitou.Content.CodeModManifest", true).GetMethod("Read").Invoke(null, [file]);
    string id = (string)Get(manifest, "Id");
    var assembly = load.LoadFromAssemblyPath(Path.Combine(folder, ((IReadOnlyList<string>)Get(manifest, "Assemblies")).Single()));
    var entry = assembly.GetType((string)Get(manifest, "Entry"), true);
    var instance = New(entry);
    var infoType = core.GetType("Meitou.Content.ModInfo", true);
    var info = New(infoType, "TimeLightDlssPresets", Path.Combine(folder, "TimeLightDlssPresets.mod"), Activator.CreateInstance(infoType.GetConstructors().Single().GetParameters()[2].ParameterType));
    var mod = New(ModType("LoadedMod"), info, manifest);
    var ctx = New(ModType("ModContext"), mod, New(ModType("ModRegistry")), null, null, null, new Dictionary<string, string> { { "Preset", "F" } }, null);
    entry.GetMethod("Initialize").Invoke(instance, [ctx]);
    var pending = Get(ctx, "Pending");
    var settings = Get(pending, "Settings");
    Check(settings != null, "settings missing");
    var option = ((System.Collections.IEnumerable)Get(settings, "Settings")).Cast<object>().Single();
    string Cmd(params string[] a) => (string)entry.GetMethod("Command", flags).Invoke(instance, [a]);
    Check(((IEnumerable<string>)Get(option, "Options")).SequenceEqual(new[] { "Game", "E", "F" }), "menu options");
    var command = ((System.Collections.IEnumerable)Get(pending, "ConsoleCommands")).Cast<object>().Single();
    Check((string)Get(command, "Name") == "tldlss", "console registration");
    Check(((System.Collections.IEnumerable)Get(manifest, "Incompatible")).Cast<object>().Any(x => (string)Get(x, "Id") == "timelight-vr-perf"), "VR-Perf conflict");
    Check(Cmd().Contains("selected=F saved=F"), "saved setting");
    var inputType = client.GetType("Meitou.Game.Rendering.Post.UpscaleInputs", true);
    var adjust = entry.GetMethod("AdjustInputs", flags);
    var post = client.GetType("Meitou.Game.Rendering.Post.PostProcess", true);
    var target = post.GetMethod("UpscaleInputsFor", flags);
    var patches = harmony.GetType("HarmonyLib.Harmony").GetMethod("GetPatchInfo").Invoke(null, [target]);
    Check(((IEnumerable<string>)Get(patches, "Owners")).Contains(id), "missing patch");
    object host = RuntimeHelpers.GetUninitializedObject(post);
    GC.SuppressFinalize(host);
    var external = post.GetProperty("External");
    bool pinned = uint.TryParse(Environment.GetEnvironmentVariable("MEITOU_DLSS_PRESET"), out _);
    foreach (string backend in new[] { "NgxDlssUpscaler", "DlssUpscaler" })
    {
        var t = client.GetType("Meitou.Game.Rendering.Upscalers." + backend, true);
        object stub = RuntimeHelpers.GetUninitializedObject(t);
        GC.SuppressFinalize(stub);
        external.SetValue(host, stub);
        object input = New(inputType);
        void Put(string key, object value) => inputType.GetField(key).SetValue(input, value);
        Put("Preset", 11u); Put("Sharpness", 0.35f); Put("Reset", true);
        Put("RenderWidth", 1280); Put("RenderHeight", 720); Put("DisplayWidth", 1920); Put("DisplayHeight", 1080);
        foreach (var (word, code) in new[] { ("game", 11u), ("e", 5u), ("E", 5u), ("f", 6u), ("oops", 6u), ("game", 11u), ("saved", 6u) })
        {
            string output = Cmd(word);
            Check(word != "oops" || output.StartsWith("tldlss ["), "invalid command");
            object[] parameters = [host, input];
            adjust.Invoke(null, parameters);
            var actual = parameters[1];
            Check((uint)Get(input, "Preset") == 11u, "original changed");
            Check((uint)Get(actual, "Preset") == (pinned ? 11u : code), "preset " + word);
            Check(ReferenceEquals(actual, input) == (pinned || code == 11), "pass through");
            foreach (var f in inputType.GetFields()) if (f.Name != "Preset") Check(Equals(f.GetValue(input), f.GetValue(actual)), f.Name);
        }
        Check(Cmd().Contains("1280x720 to 1920x1080"), "size report");
        Put("RenderWidth", 1440); Put("RenderHeight", 810);
        adjust.Invoke(null, [host, input]);
        Check(Cmd().Contains("1440x810"), "resize");
        adjust.Invoke(null, [host, null]);
        external.SetValue(host, null);
        object[] bypass = [host, input];
        adjust.Invoke(null, bypass);
        Check(ReferenceEquals(bypass[1], input), "no external upscaler");
        var fsr = RuntimeHelpers.GetUninitializedObject(client.GetType("Meitou.Game.Rendering.Upscalers.FsrUpscaler", true));
        GC.SuppressFinalize(fsr);
        external.SetValue(host, fsr);
        adjust.Invoke(null, bypass);
        Check(ReferenceEquals(bypass[1], input), "FSR changed");
        Console.WriteLine(backend + " PASS " + Cmd());
    }
    option.GetType().GetMethod("Set").Invoke(option, ["E"]);
    Check(Cmd().Contains("selected=E saved=E"), "menu change");
    Cmd("f");
    Check(Cmd().Contains("selected=F saved=E"), "temporary override");
    Check(Cmd("saved").Contains("selected=E saved=E"), "restore saved");
    option.GetType().GetMethod("Reset").Invoke(option, null);
    Check(Cmd().Contains("selected=Game saved=Game"), "reset to game");
    Check(Cmd().Contains("takes priority") == pinned, "environment precedence");
    Console.WriteLine("PASS " + client.Location);

}
catch (Exception ex) { Console.Error.WriteLine(ex); Environment.ExitCode = 1; }
