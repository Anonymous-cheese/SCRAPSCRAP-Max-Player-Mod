using System;
using System.IO;
using System.Linq;
using System.Text;

namespace ScrapMoreSetup {
    internal static class Checks {
        static int passed;
        static void Check(bool ok, string name) {
            if (!ok) throw new Exception(name);
            Console.WriteLine("PASS " + name); passed++;
        }
        static void Refuses(Action fn, string name) {
            try { fn(); } catch (InvalidDataException) { Check(true,name); return; }
            catch (IOException) { Check(true,name); return; }
            throw new Exception("Unexpected success: " + name);
        }
        static void Put(string root, string relative, string value) {
            string file = Files.PathFor(root,relative);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file,value,new UTF8Encoding(false));
        }
        static string Stub(string steam) {
            string root = Path.Combine(steam, @"steamapps\common\SCRAPSCRAP");
            foreach (string marker in new[] {Game.Exe,"GameAssembly.dll","UnityPlayer.dll",@"scrapscrap_Data\il2cpp_data\Metadata\global-metadata.dat"})
                Put(root,marker,"fixture");
            return root;
        }
        public static int Main() {
            try {
                string area = Path.GetFullPath(Path.Combine("bin","checks-" + Guid.NewGuid().ToString("N")));
                string lib = Path.Combine(area,"Steam & friends"); string root = Stub(lib);
                string steam = Path.Combine(area,"Steam");
                Put(steam,@"steamapps\libraryfolders.vdf","\"path\" \"" + lib.Replace(@"\", @"\\") + "\"");
                Check(Game.Find(new[]{steam}) == root,"custom Steam library detection");
                Refuses(() => Game.Validate(area),"reject unrelated folder");
                Refuses(() => Files.PathFor(root,@"..\outside"),"reject a path outside game folder");
                Installer.InstallLoader(root);
                Check(Installer.HasLoader(root) && File.Exists(Files.PathFor(root,@"BepInEx\licenses\BepInEx-LICENSE.txt")),"install and verify x64 IL2CPP loader with license");
                Check(!Installer.Ready(root) && !File.Exists(Files.PathFor(root,Installer.Plugin)),"fresh game waits for BepInEx first launch");
                Refuses(() => Installer.Apply(root,8),"refuse plugin install before first launch");
                Installer.SaveFirstLaunchCount(root,17);
                Check(new Settings(Installer.ReadConfig(root)).Count == 17 && !File.Exists(Files.PathFor(root,Installer.Plugin)),
                    "remember custom count before first launch without installing the plugin early");
                string ini = Files.PathFor(root,"doorstop_config.ini");
                string settings = File.ReadAllText(ini);
                File.WriteAllText(ini,settings.Replace("enabled = true","enabled = false"));
                Refuses(() => Installer.InstallLoader(root),"preserve disabled loader configuration");
                File.WriteAllText(ini,settings);
                Put(root,@"BepInEx\interop\Assembly-CSharp.dll","first-launch fixture");
                Put(root,@"BepInEx\plugins\Another\Other.dll","another plugin");
                Installer.Apply(root,8);
                Check(Files.FileHash(Files.PathFor(root,Installer.Plugin)) == Installer.PluginHash && new Settings(Installer.ReadConfig(root)).Count == 8,
                    "verified bundled mod and default eight slots");
                byte[] before = Installer.ReadConfig(root);
                string harmony = Files.PathFor(root,@"BepInEx\core\0Harmony.dll");
                File.Move(harmony,harmony + ".held");
                Refuses(() => Installer.Apply(root,17),"refuse verification with missing Harmony");
                File.WriteAllText(harmony,"corrupt");
                Refuses(() => Installer.Apply(root,17),"refuse verification with invalid Harmony");
                File.Copy(Files.PathFor(root,@"BepInEx\core\BepInEx.Core.dll"),harmony,true);
                Refuses(() => Installer.Apply(root,17),"refuse a different assembly renamed to Harmony");
                Check(before.SequenceEqual(Installer.ReadConfig(root)),"incomplete loader leaves the player count intact");
                File.Delete(harmony); File.Move(harmony + ".held",harmony);
                Installer.Apply(root,8);
                Check(before.SequenceEqual(Installer.ReadConfig(root)),"repeat install preserves identical config");
                foreach (int value in new[] {2,12,127}) {
                    Installer.Apply(root,value); Check(new Settings(Installer.ReadConfig(root)).Count == value,"set " + value + " slots");
                }
                Refuses(() => Installer.Apply(root,128),"reject above maximum");
                Refuses(() => Installer.Apply(root,1),"reject below minimum");
                const string custom = "[Other]\nMaxPlayers = 4\n[General]\n# keep this\nMaxPlayers = 12\nUnrelated = yes\n";
                var withBom = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(custom)).ToArray();
                File.WriteAllBytes(Files.PathFor(root, Installer.Config),withBom);
                Installer.Apply(root,20);
                var expected = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(custom.Replace("= 12","= 20"))).ToArray();
                Check(Installer.ReadConfig(root).SequenceEqual(expected),"edit only General/MaxPlayers, keeping BOM, comments and other settings");
                Put(root,@"BepInEx\plugins\MorePlayers\Old.dll","old plugin");
                Refuses(() => Installer.Apply(root,8),"detect older MorePlayers plugin");
                Check(Installer.ReadConfig(root).SequenceEqual(expected),"conflict leaves user config intact");
                Installer.Remove(root);
                Check(!File.Exists(Files.PathFor(root,Installer.Plugin)) && Installer.HasLoader(root) && Installer.ReadConfig(root).SequenceEqual(expected)
                    && File.Exists(Files.PathFor(root,@"BepInEx\plugins\Another\Other.dll")),"remove only ScrapMore and retain shared loader, settings and other plugins");
                Put(root,Installer.Plugin,"different edition");
                Refuses(() => Installer.Remove(root),"keep a modified plugin");
                string other = Stub(Path.Combine(area,"Other"));
                Put(other,"winhttp.dll","other loader");
                Refuses(() => Installer.InstallLoader(other),"preserve an existing unrecognized loader");
                Check(File.ReadAllText(Files.PathFor(other,"winhttp.dll")) == "other loader" && !Directory.Exists(Path.Combine(other,"BepInEx")),"loader conflict makes no changes");
                var batch = new Batch(other);
                batch.Set("first.txt",null,new byte[]{1}); batch.Set("occupied.txt",null,new byte[]{2});
                Put(other,"occupied.txt","external change");
                Refuses(() => batch.Commit(),"detect a concurrent file change");
                Check(!File.Exists(Path.Combine(other,"first.txt")) && File.ReadAllText(Path.Combine(other,"occupied.txt"))=="external change","roll back while preserving the concurrent change");
                Console.WriteLine("PASS TOTAL " + passed);
                return 0;
            } catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        }
    }
}
