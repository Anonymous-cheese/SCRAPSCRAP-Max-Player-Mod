using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ScrapMoreSetup {
    internal static class Game {
        internal const string Exe = "scrapscrap.exe";
        static readonly string[] Markers = {Exe, "UnityPlayer.dll", "GameAssembly.dll",
            @"scrapscrap_Data\il2cpp_data\Metadata\global-metadata.dat"};
        internal static void Validate(string root) {
            Files.Require(!String.IsNullOrWhiteSpace(root) && Path.IsPathRooted(root) &&
                Directory.Exists(root) && !root.StartsWith(@"\\") &&
                (File.GetAttributes(root) & FileAttributes.ReparsePoint) == 0 &&
                Markers.All(name => File.Exists(Files.PathFor(root, name))),
                "Select scrapscrap.exe in the installed Steam game folder.");
        }
        internal static bool Running() {
            var games = Process.GetProcessesByName("scrapscrap");
            foreach (var game in games) game.Dispose();
            return games.Length > 0;
        }
        static string SmallText(string file) {
            try { if (File.Exists(file) && new FileInfo(file).Length < 4194304) return File.ReadAllText(file); }
            catch (IOException) {} catch (UnauthorizedAccessException) {}
            return "";
        }
        internal static string Find(IEnumerable<string> steamRoots) {
            var libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string steam in steamRoots.Where(s => !String.IsNullOrWhiteSpace(s))) {
                libraries.Add(steam);
                string vdf = SmallText(Path.Combine(steam, @"steamapps\libraryfolders.vdf"));
                foreach (Match m in Regex.Matches(vdf, "\"path\"\\s*\"([a-zA-Z]:[^\"\\r\\n]*)\""))
                    libraries.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
            }
            foreach (string lib in libraries) {
                string apps = Path.Combine(lib, "steamapps");
                string manifest = SmallText(Path.Combine(apps, "appmanifest_5279840.acf"));
                var name = Regex.Match(manifest, "\"installdir\"\\s*\"([^\"\\r\\n]+)\"");
                string dir = name.Success ? name.Groups[1].Value : "SCRAPSCRAP";
                if (dir == "." || dir == ".." || dir.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) continue;
                string path = Path.Combine(apps, "common", dir);
                try { Validate(path); return path; } catch (IOException) {} catch (UnauthorizedAccessException) {} catch (InvalidDataException) {}
            }
            return null;
        }
        internal static string Find() {
            var roots = new List<string> { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam") };
            foreach (string key in new[]{@"HKEY_CURRENT_USER\Software\Valve\Steam", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam"}) {
                try { roots.Add(Registry.GetValue(key, key.StartsWith("HKEY_CURRENT_USER") ? "SteamPath" : "InstallPath", null) as string); }
                catch (System.Security.SecurityException) {} catch (UnauthorizedAccessException) {}
            }
            foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed))
                roots.Add(Path.Combine(drive.Name, "SteamLibrary"));
            return Find(roots);
        }
    }
}
