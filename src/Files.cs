using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace ScrapMoreSetup {
    internal static class Files {
        internal static void Require(bool ok, string message) {
            if (!ok) throw new InvalidDataException(message);
        }
        internal static string Hash(Stream stream) {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        internal static string Hash(byte[] bytes) {
            using (var stream = new MemoryStream(bytes)) return Hash(stream);
        }
        internal static string FileHash(string path) {
            if (!File.Exists(path)) return null;
            using (var stream = File.OpenRead(path)) return Hash(stream);
        }
        internal static string PathFor(string root, string name) {
            string path = Path.GetFullPath(root);
            foreach (string part in name.Replace('/', '\\').Split('\\')) {
                Require(part.Length > 0 && part != "." && part != ".." &&
                    part.IndexOfAny(Path.GetInvalidFileNameChars()) < 0, "Invalid package path.");
                path = Path.Combine(path, part);
                try {
                    Require((File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0,
                        "Setup found a linked file or folder. Check this path before continuing.\n" + path);
                } catch (FileNotFoundException) {} catch (DirectoryNotFoundException) {}
            }
            return path;
        }
    }

    // Each replacement is atomic. If a later step fails, restore only files that still match our writes.
    internal sealed class Batch {
        sealed class Change {
            public string Name;
            public byte[] Before, After;
        }
        readonly List<Change> steps = new List<Change>();
        readonly List<string> dirs = new List<string>();
        readonly string root;
        internal Batch(string root) { this.root = root; }
        internal void Set(string name, byte[] before, byte[] after) {
            if (before != null && after != null && before.SequenceEqual(after)) return;
            steps.Add(new Change { Name = name, Before = before, After = after });
        }
        void Parents(string path) {
            if (Directory.Exists(path)) return;
            Parents(Path.GetDirectoryName(path));
            Directory.CreateDirectory(path);
            dirs.Add(path);
        }
        void Write(string name, byte[] expected, byte[] data) {
            string path = Files.PathFor(root, name);
            Files.Require(!Directory.Exists(path) && Files.FileHash(path) == (expected == null ? null : Files.Hash(expected)),
                "A file changed during setup. Check it and try again.\n" + path);
            if (data == null) { File.Delete(path); return; }
            Parents(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                    file.Write(data, 0, data.Length); file.Flush(true);
                }
                if (expected == null) File.Move(temp, path); else File.Replace(temp, path, null);
            } finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        internal void Commit() {
            Game.Validate(root);
            Files.Require(!Game.Running(), "Close SCRAPSCRAP before changing its files.");
            var done = new List<Change>();
            try {
                foreach (var change in steps) {
                    Write(change.Name, change.Before, change.After);
                    done.Add(change);
                    Files.Require(Files.FileHash(Files.PathFor(root, change.Name)) ==
                        (change.After == null ? null : Files.Hash(change.After)), "Verification failed for " + change.Name);
                }
            } catch (Exception error) {
                var left = new List<string>();
                done.Reverse();
                foreach (var change in done) {
                    try { Write(change.Name, change.After, change.Before); }
                    catch (Exception) { left.Add(change.Name); }
                }
                dirs.Reverse();
                foreach (string dir in dirs) {
                    try { if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); }
                    catch (IOException) {} catch (UnauthorizedAccessException) {}
                }
                if (left.Count != 0) throw new IOException(error.Message + "\nCheck these files after the interrupted setup:\n" + String.Join("\n", left), error);
                throw;
            }
        }
    }
}
