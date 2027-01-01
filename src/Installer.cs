using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace ScrapMoreSetup {
    internal static class Installer {
        internal const string Plugin = @"BepInEx\plugins\ScrapMore\ScrapMore.dll";
        internal const string Config = @"BepInEx\config\scrapscrap.moreplayers.cfg";
        internal const string PluginHash = "ba6330acd7187c8dc7eb9d0dbaba307d259bf83c06de0528b11d06c91ca748eb";
        const string EarlierPluginHash = "24d9810b482406e2ff98fb908c11465ab5c96233a797b8d8b1369253f903b773";
        const string LoaderHash = "5b63d7d0e92a2448ccd13b738ff95ff1cc1026c6d718555d4df8e6c824953ac4";
        const string Core = @"BepInEx\core\BepInEx.Core.dll";
        internal static byte[] ReadConfig(string root) {
            string file = Files.PathFor(root, Config);
            if (!File.Exists(file)) return null;
            Files.Require(new FileInfo(file).Length < 1048576, "The ScrapMore config is unexpectedly large.");
            return File.ReadAllBytes(file);
        }
        internal static bool Ready(string root) {
            var f = new FileInfo(Files.PathFor(root, @"BepInEx\interop\Assembly-CSharp.dll"));
            return f.Exists && f.Length > 0;
        }
        internal static bool KnownPlugin(string hash) {
            return hash == PluginHash || hash == EarlierPluginHash;
        }
        static Stream Resource(string name) {
            var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            Files.Require(s != null, "The installer is incomplete. Download a fresh copy.");
            return s;
        }
        static byte[] ReadBytes(Stream s) {
            using (s) using (var output = new MemoryStream()) { s.CopyTo(output); return output.ToArray(); }
        }
        static ZipArchive Archive(string name, string hash) {
            var stream = Resource(name);
            try {
                Files.Require(Files.Hash(stream) == hash, "The built-in package failed its integrity check.");
                stream.Position = 0;
                return new ZipArchive(stream, ZipArchiveMode.Read);
            } catch { stream.Dispose(); throw; }
        }
        static bool IsX64(string path) {
            using (var r = new BinaryReader(File.OpenRead(path))) {
                if (r.BaseStream.Length < 64 || r.ReadUInt16() != 0x5a4d) return false;
                r.BaseStream.Position = 60;
                int offset = r.ReadInt32();
                if (offset < 64 || offset > r.BaseStream.Length - 6) return false;
                r.BaseStream.Position = offset;
                return r.ReadUInt32() == 0x4550 && r.ReadUInt16() == 0x8664;
            }
        }
        internal static bool HasLoader(string root) {
            string core = Files.PathFor(root, Core);
            if (!File.Exists(core)) return false;
            foreach (string name in new[] {"BepInEx.Core", "BepInEx.Unity.IL2CPP", "0Harmony"}) {
                string path = Files.PathFor(root, @"BepInEx\core\" + name + ".dll");
                string repair = "Repair the existing BepInEx installation. Its required assembly is missing or invalid.\n" + path;
                Files.Require(File.Exists(path), repair);
                try { Files.Require(AssemblyName.GetAssemblyName(path).Name == name, repair); }
                catch (BadImageFormatException error) { throw new InvalidDataException(repair, error); }
            }
            string version = FileVersionInfo.GetVersionInfo(core).ProductVersion ?? "";
            var m = Regex.Match(version, @"^6\.\d+\.\d+-be\.(\d+)(?:\+|$)");
            int build;
            Files.Require(m.Success && Int32.TryParse(m.Groups[1].Value, out build) && build >= 793 &&
                new[] {"winhttp.dll", "doorstop_config.ini", @"dotnet\coreclr.dll"}.All(x => File.Exists(Files.PathFor(root, x))),
                "The existing loader could not be verified as BepInEx 6 IL2CPP x64 build 793 or newer. Check your mod manager or repair it before continuing.");
            Files.Require(IsX64(Files.PathFor(root, "winhttp.dll")) && IsX64(Files.PathFor(root, @"dotnet\coreclr.dll")),
                "The installed loader does not match the required 64-bit Windows architecture.");
            string doorstop = File.ReadAllText(Files.PathFor(root, "doorstop_config.ini"));
            var section = Regex.Match(doorstop, @"(?ims)^[ \t]*\[General\][ \t]*\r?$.*?(?=^[ \t]*\[|\z)").Value;
            Files.Require(Regex.IsMatch(section, @"(?im)^[ \t]*enabled[ \t]*=[ \t]*true[ \t]*\r?$") &&
                Regex.IsMatch(section, @"(?im)^[ \t]*target_assembly[ \t]*=[ \t]*(?:\.[\\/])?BepInEx[\\/]core[\\/]BepInEx\.Unity\.IL2CPP\.dll[ \t]*\r?$"),
                "Check doorstop_config.ini. The Unity IL2CPP loader must be enabled to run ScrapMore.");
            return true;
        }
        internal static void InstallLoader(string root) {
            Game.Validate(root);
            if (HasLoader(root)) return;
            foreach (string marker in new[] {"winhttp.dll", "doorstop_config.ini", @"BepInEx\core", "version.dll", "dinput8.dll"}) {
                string path = Files.PathFor(root, marker);
                Files.Require(!File.Exists(path) && !Directory.Exists(path), "An existing loader or partial installation needs attention. Check this path before continuing.\n" + path);
            }
            var batch = new Batch(root);
            using (var zip = Archive("Loader.zip", LoaderHash)) {
                foreach (var e in zip.Entries.Where(e => e.Name.Length != 0).OrderBy(e => e.FullName == "winhttp.dll" ? 1 : 0)) {
                    string path = Files.PathFor(root, e.FullName);
                    var data = ReadBytes(e.Open());
                    if (File.Exists(path)) {
                        Files.Require(Files.FileHash(path) == Files.Hash(data), "An existing file differs from the bundled loader. Setup stopped before changing files.\n" + path);
                    } else batch.Set(e.FullName, null, data);
                }
            }
            const string notice = @"BepInEx\licenses\BepInEx-LICENSE.txt";
            if (!File.Exists(Files.PathFor(root, notice))) batch.Set(notice, null, ReadBytes(Resource("LoaderLicense.txt")));
            batch.Commit();
            Files.Require(HasLoader(root), "The installed loader could not be verified.");
        }
        static void CheckOtherPlugins(string root) {
            string plugins = Files.PathFor(root, @"BepInEx\plugins");
            if (!Directory.Exists(plugins)) return;
            var dirs = new Stack<string>();
            dirs.Push(plugins);
            string expected = Files.PathFor(root, Plugin);
            while (dirs.Count > 0) {
                string dir = dirs.Pop();
                foreach (string path in Directory.GetFiles(dir, "*.dll")) {
                    string name = Path.GetFileName(path);
                    if (name.Equals("MorePlayers.dll", StringComparison.OrdinalIgnoreCase) ||
                        (name.Equals("ScrapMore.dll", StringComparison.OrdinalIgnoreCase) && !path.Equals(expected, StringComparison.OrdinalIgnoreCase)) ||
                        path.StartsWith(Path.Combine(plugins, "MorePlayers") + "\\", StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Move the older player-limit plugin outside BepInEx/plugins, then retry.\n" + path);
                }
                foreach (string sub in Directory.GetDirectories(dir))
                    if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) == 0) dirs.Push(sub);
            }
        }
        static string CheckPlugins(string root) {
            CheckOtherPlugins(root);
            string existing = Files.FileHash(Files.PathFor(root, Plugin));
            Files.Require(existing == null || KnownPlugin(existing), "A different ScrapMore.dll is installed. Back it up outside the plugins folder before continuing.");
            return existing;
        }
        static Batch ConfigureCount(string root, int count) {
            byte[] config = ReadConfig(root);
            var batch = new Batch(root);
            batch.Set(Config, config, new Settings(config).Set(count));
            return batch;
        }
        internal static void SaveFirstLaunchCount(string root, int count) {
            CheckPlugins(root);
            ConfigureCount(root, count).Commit();
        }
        internal static void Apply(string root, int count) {
            Game.Validate(root);
            Files.Require(HasLoader(root) && Ready(root), "Start SCRAPSCRAP in Steam, wait for the title screen, then close the game to finish setup.");
            string existing = CheckPlugins(root);
            string file = Files.PathFor(root, Plugin);
            var batch = ConfigureCount(root, count);
            if (existing != PluginHash) {
                byte[] previous = existing == null ? null : File.ReadAllBytes(file);
                Files.Require(previous == null || Files.Hash(previous) == EarlierPluginHash, "ScrapMore changed during setup. Retry.");
                byte[] plugin = ReadBytes(Resource("ScrapMore.dll"));
                Files.Require(Files.Hash(plugin) == PluginHash, "ScrapMore.dll failed its integrity check.");
                batch.Set(Plugin, previous, plugin);
            }
            batch.Commit();
            Files.Require(Files.FileHash(file) == PluginHash && new Settings(ReadConfig(root)).Count == count, "Could not verify the installed plugin and config.");
        }
        internal static void Remove(string root) {
            Game.Validate(root);
            string path = Files.PathFor(root, Plugin);
            byte[] installed = File.ReadAllBytes(path);
            Files.Require(KnownPlugin(Files.Hash(installed)), "The installed plugin differs from this release. Check it before removing it.");
            var batch = new Batch(root);
            batch.Set(Plugin, installed, null);
            batch.Commit();
        }
    }
}
