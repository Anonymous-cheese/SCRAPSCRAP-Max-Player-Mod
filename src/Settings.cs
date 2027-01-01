using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ScrapMoreSetup {
    internal sealed class Settings {
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        readonly List<string> lines;
        readonly bool bom;
        readonly string newline;
        int general = -1, key = -1;
        static readonly Regex Value = new Regex(@"^(\s*MaxPlayers\s*=\s*)(\d+)([ \t]*(?:[#;].*)?)$", RegexOptions.IgnoreCase);
        internal int Count { get; private set; }
        internal Settings(byte[] bytes) {
            bytes = bytes ?? new byte[0];
            bom = bytes.Take(3).SequenceEqual(new byte[] {239,187,191});
            string text = Utf8.GetString(bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0));
            newline = text.Contains("\r\n") || !text.Contains("\n") ? "\r\n" : "\n";
            lines = Regex.Split(text, @"\r\n|\n").ToList();
            bool inSection = false;
            Count = 8;
            for (int i = 0; i < lines.Count; ++i) {
                string line = lines[i].Trim();
                if (line.StartsWith("[") && line.EndsWith("]")) {
                    inSection = line.Equals("[General]", StringComparison.OrdinalIgnoreCase);
                    if (inSection) {
                        Files.Require(general == -1, "The config contains two General sections. Resolve the duplicate before continuing.");
                        general = i;
                    }
                } else if (inSection && Regex.IsMatch(line, @"^MaxPlayers\s*=", RegexOptions.IgnoreCase)) {
                    var m = Value.Match(lines[i]);
                    int value = 0;
                    Files.Require(key == -1 && m.Success && Int32.TryParse(m.Groups[2].Value, out value) && value >= 2 && value <= 127,
                        "Check the MaxPlayers entry in BepInEx/config/scrapscrap.moreplayers.cfg. Use one value from 2 to 127.");
                    key = i; Count = value;
                }
            }
        }
        internal byte[] Set(int value) {
            Files.Require(value >= 2 && value <= 127, "Choose 2–127 total players.");
            string number = value.ToString(CultureInfo.InvariantCulture);
            if (key >= 0) lines[key] = Value.Replace(lines[key], m => m.Groups[1].Value + number + m.Groups[3].Value);
            else if (general >= 0) lines.Insert(general + 1, "MaxPlayers = " + number);
            else {
                if (lines.Count == 1 && lines[0] == "") lines.Clear();
                lines.Add("[General]"); lines.Add("MaxPlayers = " + number); lines.Add("");
            }
            var result = Utf8.GetBytes(String.Join(newline, lines));
            return bom ? new byte[] {239,187,191}.Concat(result).ToArray() : result;
        }
    }
}
