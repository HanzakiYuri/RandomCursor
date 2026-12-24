using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace RandomCursor
{
    internal class AppConfig
    {
        public bool AvoidRepeat = true;
        public bool SkipDefaultSchemes = true;
        public bool StartupPrompted = false;
        public string CursorFolder = "";
        public HashSet<string> IncludeSchemes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> ExcludeSchemes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    internal class SchemeEntry
    {
        public string Name;
        public string[] Paths;
        public bool IsCustomPack;
        public string PackDir;

        public override string ToString()
        {
            return IsCustomPack ? (Name + "  [Thư mục]") : Name;
        }
    }

    // Isolated so System.IO.Compression.dll is only loaded/JIT'd when importing a .zip file
    internal static class ZipImporter
    {
        public static string ImportZipToPacks(string zipPath, string packsDir)
        {
            string name = CursorService.SanitizeFolderName(Path.GetFileNameWithoutExtension(zipPath));
            if (string.IsNullOrEmpty(name)) name = "ZipPack_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");

            string destDir = Path.Combine(packsDir, name);
            if (Directory.Exists(destDir)) Directory.Delete(destDir, true);
            Directory.CreateDirectory(destDir);

            int extracted = 0;
            using (FileStream fs = File.OpenRead(zipPath))
            using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;
                    string ext = Path.GetExtension(entry.Name).ToLowerInvariant();
                    if (ext == ".ani" || ext == ".cur" || ext == ".inf" || ext == ".crs")
                    {
                        string outPath = Path.Combine(destDir, Path.GetFileName(entry.Name));
                        using (Stream es = entry.Open())
                        using (FileStream ofs = File.Create(outPath))
                        {
                            es.CopyTo(ofs);
                        }
                        extracted++;
                    }
                }
            }

            if (extracted == 0)
            {
                Directory.Delete(destDir, true);
                throw new InvalidOperationException("File .zip không chứa file .ani hoặc .cur nào.");
            }

            return name;
        }

        public static void ExportSchemeToZip(SchemeEntry scheme, string zipPath)
        {
            if (File.Exists(zipPath)) File.Delete(zipPath);

            var addedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var crs = new StringBuilder();

            using (FileStream fs = File.Create(zipPath))
            using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                for (int i = 0; i < CursorService.SchemeRoles.Length && i < scheme.Paths.Length; i++)
                {
                    string p = scheme.Paths[i];
                    if (string.IsNullOrEmpty(p) || !File.Exists(p)) continue;

                    string fileName = Path.GetFileName(p);
                    if (addedFiles.Add(fileName))
                    {
                        ZipArchiveEntry entry = zip.CreateEntry(fileName, CompressionLevel.Optimal);
                        using (Stream src = File.OpenRead(p))
                        using (Stream dst = entry.Open())
                        {
                            src.CopyTo(dst);
                        }
                    }

                    crs.AppendLine("[" + CursorService.SchemeRoles[i] + "]");
                    crs.AppendLine("Path=" + fileName);
                    crs.AppendLine();
                }

                string crsName = CursorService.SanitizeFolderName(scheme.Name);
                if (string.IsNullOrEmpty(crsName)) crsName = "cursors";
                ZipArchiveEntry crsEntry = zip.CreateEntry(crsName + ".crs", CompressionLevel.Optimal);
                byte[] crsBytes = Encoding.UTF8.GetBytes(crs.ToString());
                using (Stream dst = crsEntry.Open())
                {
                    dst.Write(crsBytes, 0, crsBytes.Length);
                }
            }
        }
    }

    internal static class CursorService
    {
        private const uint SPI_SETCURSORS = 0x0057;
        private const uint SPIF_SENDCHANGE = 0x02;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);

        public static readonly string[] SchemeRoles = new[]
        {
            "Arrow",
            "Help",
            "AppStarting",
            "Wait",
            "Crosshair",
            "IBeam",
            "NWPen",
            "No",
            "SizeNS",
            "SizeWE",
            "SizeNWSE",
            "SizeNESW",
            "SizeAll",
            "UpArrow",
            "Hand",
            "Pin",
            "Person"
        };

        private static readonly string[][] RoleFallbackNames = new[]
        {
            new[] { "Normal", "Pointer", "Arrow" },
            new[] { "Help" },
            new[] { "Working", "AppStarting" },
            new[] { "Busy", "Wait" },
            new[] { "Precision", "Crosshair", "Cross" },
            new[] { "Text", "IBeam", "Beam" },
            new[] { "Handwriting", "Pen", "NWPen" },
            new[] { "Unavailable", "No" },
            new[] { "Vertical", "SizeNS" },
            new[] { "Horizontal", "SizeWE" },
            new[] { "Diagonal1", "SizeNWSE" },
            new[] { "Diagonal2", "SizeNESW" },
            new[] { "Move", "SizeAll" },
            new[] { "Alternate", "UpArrow" },
            new[] { "Link", "Hand" },
            new[] { "Pin" },
            new[] { "Person" }
        };

        public static string BaseDir { get { return AppDomain.CurrentDomain.BaseDirectory; } }
        public static string ConfigPath { get { return Path.Combine(BaseDir, "config.ini"); } }
        public static string LogPath { get { return Path.Combine(BaseDir, "last_run.log"); } }
        public static string LastPackPath { get { return Path.Combine(BaseDir, "last_pack.txt"); } }

        public static string StartupShortcutPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                    "RandomCursor.lnk");
            }
        }

        public static string StartMenuShortcutPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    "RandomCursor.lnk");
            }
        }

        public static string DesktopShortcutPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    "RandomCursor.lnk");
            }
        }

        private const string UninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\RandomCursor";

        public static AppConfig LoadConfig()
        {
            var cfg = new AppConfig();
            if (!File.Exists(ConfigPath)) return cfg;

            foreach (string rawLine in File.ReadAllLines(ConfigPath, Encoding.UTF8))
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith("#") || line.StartsWith(";")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim();
                string val = line.Substring(eq + 1).Trim();

                if (key.Equals("AvoidRepeat", StringComparison.OrdinalIgnoreCase))
                {
                    bool.TryParse(val, out cfg.AvoidRepeat);
                }
                else if (key.Equals("SkipDefaultSchemes", StringComparison.OrdinalIgnoreCase))
                {
                    bool.TryParse(val, out cfg.SkipDefaultSchemes);
                }
                else if (key.Equals("StartupPrompted", StringComparison.OrdinalIgnoreCase))
                {
                    bool.TryParse(val, out cfg.StartupPrompted);
                }
                else if (key.Equals("CursorFolder", StringComparison.OrdinalIgnoreCase))
                {
                    cfg.CursorFolder = val;
                }
                else if (key.Equals("IncludeSchemes", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(val))
                {
                    foreach (string item in val.Split(','))
                    {
                        string t = item.Trim();
                        if (!string.IsNullOrEmpty(t)) cfg.IncludeSchemes.Add(t);
                    }
                }
                else if (key.Equals("ExcludeSchemes", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(val))
                {
                    foreach (string item in val.Split(','))
                    {
                        string t = item.Trim();
                        if (!string.IsNullOrEmpty(t)) cfg.ExcludeSchemes.Add(t);
                    }
                }
            }
            return cfg;
        }

        public static void SaveConfig(AppConfig cfg)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# User-chosen folder containing cursor subfolders (leave empty to use only Windows installed schemes)");
            sb.AppendLine("CursorFolder=" + (cfg.CursorFolder ?? ""));
            sb.AppendLine();
            sb.AppendLine("# Avoid picking the exact same cursor scheme twice in a row (true / false)");
            sb.AppendLine("AvoidRepeat=" + (cfg.AvoidRepeat ? "true" : "false"));
            sb.AppendLine();
            sb.AppendLine("# Automatically skip built-in Windows default cursor schemes (true / false)");
            sb.AppendLine("SkipDefaultSchemes=" + (cfg.SkipDefaultSchemes ? "true" : "false"));
            sb.AppendLine();
            sb.AppendLine("# Optional: only pick from these schemes (comma-separated). Leave empty to use all installed schemes.");
            sb.AppendLine("IncludeSchemes=" + string.Join(", ", new List<string>(cfg.IncludeSchemes).ToArray()));
            sb.AppendLine();
            sb.AppendLine("# Optional: skip specific schemes (comma-separated), managed automatically by UI checkboxes");
            sb.AppendLine("ExcludeSchemes=" + string.Join(", ", new List<string>(cfg.ExcludeSchemes).ToArray()));
            sb.AppendLine();
            sb.AppendLine("# Internal flag: whether first-run startup prompt was already shown (true / false)");
            sb.AppendLine("StartupPrompted=" + (cfg.StartupPrompted ? "true" : "false"));
            File.WriteAllText(ConfigPath, sb.ToString(), Encoding.UTF8);
        }

        public static string GetCurrentSchemeName()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors"))
            {
                if (key == null) return "";
                object val = key.GetValue("");
                return val != null ? val.ToString().Trim() : "";
            }
        }

        public static List<SchemeEntry> LoadAllSchemes(AppConfig cfg, bool includeExcluded, StringBuilder log)
        {
            var list = new List<SchemeEntry>();
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. Scan user-selected CursorFolder directly (no copying)
            if (!string.IsNullOrEmpty(cfg.CursorFolder) && Directory.Exists(cfg.CursorFolder))
            {
                // If the selected folder itself directly holds cursor files, include it too
                if (HasCursorFiles(cfg.CursorFolder))
                {
                    string selfName = Path.GetFileName(cfg.CursorFolder.TrimEnd('\\', '/'));
                    if (!string.IsNullOrEmpty(selfName) &&
                        (includeExcluded || !cfg.ExcludeSchemes.Contains(selfName)) &&
                        (cfg.IncludeSchemes.Count == 0 || cfg.IncludeSchemes.Contains(selfName)))
                    {
                        string[] selfPaths = BuildPathsFromFolder(cfg.CursorFolder);
                        if (HasFirstExistingFile(selfPaths))
                        {
                            list.Add(new SchemeEntry
                            {
                                Name = selfName,
                                Paths = selfPaths,
                                IsCustomPack = true,
                                PackDir = cfg.CursorFolder
                            });
                            seenNames.Add(selfName);
                        }
                    }
                }

                try
                {
                    foreach (string dir in Directory.GetDirectories(cfg.CursorFolder))
                    {
                        string packName = Path.GetFileName(dir);
                        if (string.IsNullOrEmpty(packName) || seenNames.Contains(packName)) continue;
                        if (!includeExcluded && cfg.ExcludeSchemes.Contains(packName)) continue;
                        if (cfg.IncludeSchemes.Count > 0 && !cfg.IncludeSchemes.Contains(packName)) continue;

                        string cursorDir = FindCursorDir(dir);
                        if (cursorDir == null) continue;

                        string[] paths = BuildPathsFromFolder(cursorDir);
                        if (!HasFirstExistingFile(paths)) continue;

                        list.Add(new SchemeEntry
                        {
                            Name = packName,
                            Paths = paths,
                            IsCustomPack = true,
                            PackDir = dir
                        });
                        seenNames.Add(packName);
                    }
                }
                catch (Exception ex)
                {
                    if (log != null) log.AppendLine("CursorFolder scan error: " + ex.Message);
                }
            }

            // 2. Scan installed Windows cursor schemes in Registry
            string winCursorsRoot = Path.GetFullPath(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Cursors"))
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            using (RegistryKey schemesKey = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors\Schemes"))
            {
                if (schemesKey != null)
                {
                    foreach (string name in schemesKey.GetValueNames())
                    {
                        if (string.IsNullOrEmpty(name) || seenNames.Contains(name)) continue;
                        if (!includeExcluded && cfg.ExcludeSchemes.Contains(name)) continue;
                        if (cfg.IncludeSchemes.Count > 0 && !cfg.IncludeSchemes.Contains(name)) continue;

                        string raw = schemesKey.GetValue(name) as string;
                        if (string.IsNullOrEmpty(raw)) continue;

                        string[] paths = raw.Split(',');
                        for (int i = 0; i < paths.Length; i++)
                        {
                            string p = paths[i].Trim();
                            paths[i] = p.IndexOf('%') >= 0 ? Environment.ExpandEnvironmentVariables(p) : p;
                        }

                        if (cfg.SkipDefaultSchemes && IsDefaultWindowsScheme(name, paths, winCursorsRoot))
                        {
                            if (log != null) log.AppendLine("Skipped default Windows scheme: " + name);
                            continue;
                        }

                        if (!HasFirstExistingFile(paths))
                        {
                            if (log != null) log.AppendLine("Skipped missing scheme: " + name);
                            continue;
                        }

                        list.Add(new SchemeEntry
                        {
                            Name = name,
                            Paths = paths,
                            IsCustomPack = false,
                            PackDir = null
                        });
                        seenNames.Add(name);
                    }
                }
            }

            list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return list;
        }

        // Fast validation: stop at first existing cursor file (usually slot 0 Arrow)
        private static bool HasFirstExistingFile(string[] paths)
        {
            if (paths == null) return false;
            for (int i = 0; i < paths.Length; i++)
            {
                if (!string.IsNullOrEmpty(paths[i]) && File.Exists(paths[i])) return true;
            }
            return false;
        }

        public static string FindCursorDir(string rootDir)
        {
            if (HasCursorFiles(rootDir)) return rootDir;
            foreach (string sub in Directory.GetDirectories(rootDir))
            {
                if (HasCursorFiles(sub)) return sub;
                foreach (string sub2 in Directory.GetDirectories(sub))
                {
                    if (HasCursorFiles(sub2)) return sub2;
                }
            }
            return null;
        }

        private static bool HasCursorFiles(string dir)
        {
            return Directory.GetFiles(dir, "*.ani").Length > 0 || Directory.GetFiles(dir, "*.cur").Length > 0;
        }

        // Keywords per role (aligned with SchemeRoles). Keywords >= 4 chars match as substring of the
        // normalized file name; shorter keywords must match a whole token (e.g. "SizeNS" -> "ns").
        private static readonly string[][] RoleKeywords = new[]
        {
            new[] { "normal", "pointer", "arrow", "select", "通常" },                          // Arrow
            new[] { "help", "question", "ヘルプ" },                                            // Help
            new[] { "working", "work", "appstarting", "background", "バックグラウンド", "作業中" }, // AppStarting
            new[] { "busy", "wait", "loading", "待ち" },                                       // Wait
            new[] { "precision", "crosshair", "cross", "領域選択", "精密" },                   // Crosshair
            new[] { "text", "ibeam", "beam", "テキスト" },                                     // IBeam
            new[] { "handwriting", "nwpen", "pen", "手書き" },                                 // NWPen
            new[] { "unavailable", "notallowed", "forbidden", "no", "利用不可" },              // No
            new[] { "vertical", "sizens", "ns", "上下" },                                      // SizeNS
            new[] { "horizontal", "sizewe", "we", "左右" },                                    // SizeWE
            new[] { "diagonal1", "diagonalresize1", "diag1", "dgn1", "sizenwse", "nwse", "斜め1", "斜め" }, // SizeNWSE
            new[] { "diagonal2", "diagonalresize2", "diag2", "dgn2", "sizenesw", "nesw", "斜め2" },         // SizeNESW
            new[] { "move", "sizeall", "all", "移動" },                                        // SizeAll
            new[] { "alternate", "uparrow", "alt", "代替" },                                   // UpArrow
            new[] { "link", "hand", "リンク" },                                                // Hand
            new[] { "location", "pin", "場所" },                                               // Pin
            new[] { "person", "人の選択", "人" }                                               // Person
        };

        // Specific roles first so e.g. "Handwriting" is not taken by Hand, "UpArrow" not by Arrow, "斜め2" before "斜め".
        private static readonly int[] RoleMatchOrder = { 6, 13, 11, 10, 2, 3, 4, 5, 7, 8, 9, 12, 15, 16, 1, 14, 0 };

        public static string[] BuildPathsFromFolder(string dir)
        {
            string[] paths = new string[SchemeRoles.Length];
            for (int i = 0; i < paths.Length; i++) paths[i] = "";

            var allFiles = new List<string>();
            allFiles.AddRange(Directory.GetFiles(dir, "*.ani"));
            allFiles.AddRange(Directory.GetFiles(dir, "*.cur"));
            allFiles.Sort(StringComparer.OrdinalIgnoreCase);
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Layer 1: .crs (RW-Designer) and .inf mappings
            var maps = new List<Dictionary<string, string>> { ParseCrsMappings(dir), ParseInfMappings(dir) };
            foreach (var map in maps)
            {
                for (int i = 0; i < SchemeRoles.Length; i++)
                {
                    if (paths[i].Length > 0) continue;
                    string val;
                    if (!map.TryGetValue(SchemeRoles[i], out val)) continue;
                    string candidate = ResolveInDir(dir, val);
                    if (candidate != null)
                    {
                        paths[i] = candidate;
                        used.Add(candidate);
                    }
                }
            }

            // Layer 2: exact standard file names (Normal.ani, Link.cur, ...)
            for (int i = 0; i < SchemeRoles.Length; i++)
            {
                if (paths[i].Length > 0) continue;
                string found = FindFallbackCursor(dir, RoleFallbackNames[i]);
                if (found != null && !used.Contains(found))
                {
                    paths[i] = found;
                    used.Add(found);
                }
            }

            // Layer 3: fuzzy keyword matching on file names (handles "Madoka Link.ani", "Kyubey Diagonal 1.ani")
            foreach (int i in RoleMatchOrder)
            {
                if (paths[i].Length > 0) continue;
                foreach (string file in allFiles)
                {
                    if (used.Contains(file)) continue;
                    if (FileMatchesRole(Path.GetFileNameWithoutExtension(file), RoleKeywords[i]))
                    {
                        paths[i] = file;
                        used.Add(file);
                        break;
                    }
                }
            }

            // Layer 4: standard 1..17 numbered prefix fallback (e.g. "1.通常.ani" .. "17.人の選択.ani")
            foreach (string file in allFiles)
            {
                if (used.Contains(file)) continue;
                int num = ParseLeadingNumber(Path.GetFileNameWithoutExtension(file));
                if (num >= 1 && num <= SchemeRoles.Length && paths[num - 1].Length == 0)
                {
                    paths[num - 1] = file;
                    used.Add(file);
                }
            }

            // Layer 5: main Arrow fallback - file named after the pack, the only leftover, or the first leftover
            if (paths[0].Length == 0)
            {
                string packKey = Normalize(Path.GetFileName(dir.TrimEnd('\\', '/')));
                var leftovers = allFiles.FindAll(f => !used.Contains(f));
                string pick = null;
                if (packKey.Length > 0)
                {
                    pick = leftovers.Find(f =>
                    {
                        string n = Normalize(Path.GetFileNameWithoutExtension(f));
                        return n.Length > 0 && (n.Contains(packKey) || packKey.Contains(n));
                    });
                }
                if (pick == null && leftovers.Count > 0) pick = leftovers[0];
                if (pick == null && allFiles.Count > 0) pick = allFiles[0];
                if (pick != null)
                {
                    paths[0] = pick;
                    used.Add(pick);
                }
            }

            return paths;
        }

        public static int CountDetected(string[] paths)
        {
            int n = 0;
            foreach (string p in paths) if (!string.IsNullOrEmpty(p)) n++;
            return n;
        }

        private static string ResolveInDir(string dir, string value)
        {
            if (string.IsNullOrEmpty(value)) return null;
            value = value.Trim().Trim('"');
            string c1 = Path.Combine(dir, value);
            if (File.Exists(c1)) return c1;
            string c2 = Path.Combine(dir, Path.GetFileName(value));
            if (File.Exists(c2)) return c2;
            return null;
        }

        private static string Normalize(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        private static List<string> Tokenize(string s)
        {
            var tokens = new List<string>();
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (!char.IsLetterOrDigit(c))
                {
                    if (sb.Length > 0) { tokens.Add(sb.ToString().ToLowerInvariant()); sb.Clear(); }
                    continue;
                }
                // camelCase boundary: "SizeNS" -> "Size", "NS"
                if (sb.Length > 0 && char.IsUpper(c) && char.IsLower(s[i - 1]))
                {
                    tokens.Add(sb.ToString().ToLowerInvariant());
                    sb.Clear();
                }
                sb.Append(c);
            }
            if (sb.Length > 0) tokens.Add(sb.ToString().ToLowerInvariant());
            return tokens;
        }

        private static int ParseLeadingNumber(string s)
        {
            if (string.IsNullOrEmpty(s)) return -1;
            int i = 0;
            while (i < s.Length && char.IsDigit(s[i])) i++;
            if (i == 0 || i >= s.Length) return -1;
            char sep = s[i];
            if (char.IsLetter(sep)) return -1;
            int val;
            return int.TryParse(s.Substring(0, i), out val) ? val : -1;
        }

        private static bool HasNonAscii(string s)
        {
            foreach (char c in s)
            {
                if (c > 127) return true;
            }
            return false;
        }

        private static bool FileMatchesRole(string fileNameNoExt, string[] keywords)
        {
            string norm = Normalize(fileNameNoExt);
            List<string> tokens = null;
            foreach (string kw in keywords)
            {
                if (kw.Length >= 4 || HasNonAscii(kw))
                {
                    if (norm.Contains(kw)) return true;
                }
                else
                {
                    if (tokens == null) tokens = Tokenize(fileNameNoExt);
                    if (tokens.Contains(kw)) return true;
                }
            }
            return false;
        }

        // RW-Designer .crs format:  [Arrow]  Path=Madoka Magica.ani
        private static Dictionary<string, string> ParseCrsMappings(string dir)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string[] files = Directory.GetFiles(dir, "*.crs");
            if (files.Length == 0) return result;

            string section = "";
            foreach (string rawLine in File.ReadAllLines(files[0], Encoding.UTF8))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith(";")) continue;
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    section = line.Substring(1, line.Length - 2).Trim();
                    if (section.Equals("Precisionhair", StringComparison.OrdinalIgnoreCase)) section = "Crosshair";
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq > 0 && section.Length > 0 &&
                    line.Substring(0, eq).Trim().Equals("Path", StringComparison.OrdinalIgnoreCase))
                {
                    result[section] = line.Substring(eq + 1).Trim();
                }
            }
            return result;
        }

        private static string FindFallbackCursor(string dir, string[] baseNames)
        {
            foreach (string name in baseNames)
            {
                string ani = Path.Combine(dir, name + ".ani");
                if (File.Exists(ani)) return ani;
                string cur = Path.Combine(dir, name + ".cur");
                if (File.Exists(cur)) return cur;
            }
            return null;
        }

        private static Dictionary<string, string> ParseInfMappings(string dir)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string[] infs = Directory.GetFiles(dir, "*.inf");
            if (infs.Length == 0) return result;

            var strings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var wregLines = new List<string>();
            var schemeRegLines = new List<string>();
            string section = "";

            foreach (string rawLine in File.ReadAllLines(infs[0], Encoding.UTF8))
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith(";")) continue;
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    section = line.Substring(1, line.Length - 2).Trim();
                    continue;
                }

                if (section.Equals("Strings", StringComparison.OrdinalIgnoreCase))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0)
                    {
                        string k = line.Substring(0, eq).Trim();
                        string v = line.Substring(eq + 1).Trim().Trim('"');
                        strings[k] = v;
                    }
                }
                else if (section.Equals("Wreg", StringComparison.OrdinalIgnoreCase))
                {
                    wregLines.Add(line);
                }
                else if (section.Equals("Scheme.Reg", StringComparison.OrdinalIgnoreCase))
                {
                    schemeRegLines.Add(line);
                }
            }

            foreach (string line in wregLines)
            {
                if (!line.StartsWith("HKCU,", StringComparison.OrdinalIgnoreCase)) continue;
                string[] parts = SplitCsvRespectingQuotes(line);
                if (parts.Length < 5) continue;

                string role = parts[2].Trim().Trim('"');
                if (string.IsNullOrEmpty(role)) continue;

                string val = ExpandInfStrings(parts[4].Trim().Trim('"'), strings);
                string fileName = Path.GetFileName(val);
                if (!string.IsNullOrEmpty(fileName) && !fileName.Contains("%"))
                {
                    if (role.Equals("precisionhair", StringComparison.OrdinalIgnoreCase))
                        result["Crosshair"] = fileName;
                    else
                        result[role] = fileName;
                }
            }

            // Fallback: parse [Scheme.Reg] 17-slot comma-separated scheme string
            foreach (string line in schemeRegLines)
            {
                if (!line.StartsWith("HKCU,", StringComparison.OrdinalIgnoreCase)) continue;
                string[] parts = SplitCsvRespectingQuotes(line);
                if (parts.Length < 5) continue;

                string val = ExpandInfStrings(parts[4].Trim().Trim('"'), strings);
                string[] slots = val.Split(',');
                for (int i = 0; i < slots.Length && i < SchemeRoles.Length; i++)
                {
                    if (result.ContainsKey(SchemeRoles[i])) continue;
                    string fileName = Path.GetFileName(slots[i].Trim().Trim('"'));
                    if (!string.IsNullOrEmpty(fileName) && !fileName.Contains("%"))
                    {
                        result[SchemeRoles[i]] = fileName;
                    }
                }
            }

            return result;
        }

        private static string ExpandInfStrings(string val, Dictionary<string, string> strings)
        {
            foreach (var kv in strings)
            {
                val = ReplaceCaseInsensitive(val, "%" + kv.Key + "%", kv.Value);
            }
            return val;
        }

        private static string ReplaceCaseInsensitive(string input, string search, string replacement)
        {
            int idx = input.IndexOf(search, StringComparison.OrdinalIgnoreCase);
            while (idx >= 0)
            {
                input = input.Substring(0, idx) + replacement + input.Substring(idx + search.Length);
                idx = input.IndexOf(search, idx + replacement.Length, StringComparison.OrdinalIgnoreCase);
            }
            return input;
        }

        private static string[] SplitCsvRespectingQuotes(string line)
        {
            var list = new List<string>();
            var sb = new StringBuilder();
            bool inQuotes = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '"') inQuotes = !inQuotes;
                else if (c == ',' && !inQuotes)
                {
                    list.Add(sb.ToString());
                    sb.Clear();
                    continue;
                }
                sb.Append(c);
            }
            list.Add(sb.ToString());
            return list.ToArray();
        }

        private static bool IsDefaultWindowsScheme(string name, string[] paths, string winCursorsRoot)
        {
            if (name.StartsWith("Windows ", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("Magnified", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            string arrowPath = paths.Length > 0 ? paths[0] : "";
            if (string.IsNullOrEmpty(arrowPath)) return true;

            try
            {
                string dir = Path.GetFullPath(Path.GetDirectoryName(arrowPath) ?? "")
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (dir.Equals(winCursorsRoot, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            catch
            {
            }

            return false;
        }

        public static void ApplyScheme(SchemeEntry scheme, StringBuilder log)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Control Panel\Cursors"))
            {
                if (key == null) throw new InvalidOperationException("Cannot open HKCU\\Control Panel\\Cursors");

                key.SetValue("", scheme.Name, RegistryValueKind.String);
                key.SetValue("Scheme Source", 1, RegistryValueKind.DWord);

                for (int i = 0; i < SchemeRoles.Length; i++)
                {
                    string path = (i < scheme.Paths.Length) ? scheme.Paths[i] : "";
                    if (!string.IsNullOrEmpty(path) && !File.Exists(path))
                    {
                        path = "";
                    }
                    key.SetValue(SchemeRoles[i], path, RegistryValueKind.ExpandString);

                    if (SchemeRoles[i].Equals("Crosshair", StringComparison.OrdinalIgnoreCase))
                    {
                        key.SetValue("Precisionhair", path, RegistryValueKind.ExpandString);
                    }
                }
            }

            if (!SystemParametersInfo(SPI_SETCURSORS, 0, IntPtr.Zero, SPIF_SENDCHANGE))
            {
                int err = Marshal.GetLastWin32Error();
                if (log != null) log.AppendLine("NOTE: SystemParametersInfo returned false (Win32Error=" + err + ")");
            }

            File.WriteAllText(LastPackPath, scheme.Name, Encoding.UTF8);
        }

        public static SchemeEntry ChooseRandomFromPool(List<SchemeEntry> eligibleSchemes, AppConfig cfg, string forcedName)
        {
            if (eligibleSchemes == null || eligibleSchemes.Count == 0) return null;

            if (!string.IsNullOrEmpty(forcedName))
            {
                SchemeEntry forced = eligibleSchemes.Find(s => s.Name.Equals(forcedName, StringComparison.OrdinalIgnoreCase));
                if (forced != null) return forced;
            }

            string currentActive = GetCurrentSchemeName();
            string lastPack = !string.IsNullOrEmpty(currentActive)
                ? currentActive
                : (File.Exists(LastPackPath) ? File.ReadAllText(LastPackPath, Encoding.UTF8).Trim() : "");

            List<SchemeEntry> pool = eligibleSchemes;
            if (cfg.AvoidRepeat && eligibleSchemes.Count > 1 && !string.IsNullOrEmpty(lastPack))
            {
                var filtered = eligibleSchemes.FindAll(s => !s.Name.Equals(lastPack, StringComparison.OrdinalIgnoreCase));
                if (filtered.Count > 0) pool = filtered;
            }

            var rng = new Random(Guid.NewGuid().GetHashCode());
            return pool[rng.Next(pool.Count)];
        }

        public static SchemeEntry PickRandomAndApply(AppConfig cfg, string forcedName, StringBuilder log)
        {
            List<SchemeEntry> schemes = LoadAllSchemes(cfg, false, log);
            if (schemes.Count == 0) return null;

            if (log != null)
            {
                log.AppendLine("Available schemes: " + string.Join(", ", schemes.ConvertAll(s => s.Name).ToArray()));
            }

            SchemeEntry chosen = ChooseRandomFromPool(schemes, cfg, forcedName);
            if (chosen == null) return null;

            ApplyScheme(chosen, log);
            if (log != null) log.AppendLine("Applied scheme: " + chosen.Name);
            return chosen;
        }

        public static string ExtractZipToFolder(string zipPath, string targetRootDir)
        {
            if (string.IsNullOrEmpty(targetRootDir) || !Directory.Exists(targetRootDir))
            {
                throw new InvalidOperationException("Vui lòng chọn thư mục chứa con trỏ trước khi giải nén file .zip.");
            }
            return ZipImporter.ImportZipToPacks(zipPath, targetRootDir);
        }

        public static int CountDetectedInDir(string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return 0;
            string cursorDir = FindCursorDir(dir);
            return cursorDir == null ? 0 : CountDetected(BuildPathsFromFolder(cursorDir));
        }

        public static void ExportSchemeToZip(SchemeEntry scheme, string zipPath)
        {
            ZipImporter.ExportSchemeToZip(scheme, zipPath);
        }

        public static string GetSchemeFolder(SchemeEntry scheme)
        {
            if (scheme == null) return null;
            if (scheme.IsCustomPack && !string.IsNullOrEmpty(scheme.PackDir) && Directory.Exists(scheme.PackDir))
            {
                return scheme.PackDir;
            }
            if (scheme.Paths != null)
            {
                for (int i = 0; i < scheme.Paths.Length; i++)
                {
                    if (!string.IsNullOrEmpty(scheme.Paths[i]) && File.Exists(scheme.Paths[i]))
                    {
                        return Path.GetDirectoryName(scheme.Paths[i]);
                    }
                }
            }
            return null;
        }

        public static bool IsSafeToDeleteFolder(string folderPath, AppConfig cfg)
        {
            if (string.IsNullOrEmpty(folderPath) || !Directory.Exists(folderPath)) return false;
            try
            {
                string full = Path.GetFullPath(folderPath).TrimEnd('\\', '/');
                string root = Path.GetPathRoot(full).TrimEnd('\\', '/');
                if (full.Equals(root, StringComparison.OrdinalIgnoreCase)) return false;

                string winDir = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.Windows)).TrimEnd('\\', '/');
                string winCursors = Path.Combine(winDir, "Cursors");
                string localApp = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)).TrimEnd('\\', '/');
                string userProf = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)).TrimEnd('\\', '/');
                string baseFull = Path.GetFullPath(BaseDir).TrimEnd('\\', '/');
                string cursorRootFull = (cfg != null && !string.IsNullOrEmpty(cfg.CursorFolder))
                    ? Path.GetFullPath(cfg.CursorFolder).TrimEnd('\\', '/')
                    : "";

                if (full.Equals(winDir, StringComparison.OrdinalIgnoreCase) ||
                    full.Equals(winCursors, StringComparison.OrdinalIgnoreCase) ||
                    full.Equals(localApp, StringComparison.OrdinalIgnoreCase) ||
                    full.Equals(userProf, StringComparison.OrdinalIgnoreCase) ||
                    full.Equals(baseFull, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(cursorRootFull) && full.Equals(cursorRootFull, StringComparison.OrdinalIgnoreCase)))
                {
                    return false;
                }

                if (!string.IsNullOrEmpty(cursorRootFull) && full.StartsWith(cursorRootFull + "\\", StringComparison.OrdinalIgnoreCase)) return true;
                if (full.StartsWith(winCursors + "\\", StringComparison.OrdinalIgnoreCase)) return true;
                if (full.StartsWith(localApp + "\\", StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch
            {
            }
            return false;
        }

        public static void DeleteSchemeFromMachine(SchemeEntry scheme, bool deleteFiles, AppConfig cfg, List<SchemeEntry> allSchemes)
        {
            if (scheme == null) return;

            string active = GetCurrentSchemeName();
            if (active.Equals(scheme.Name, StringComparison.OrdinalIgnoreCase))
            {
                SchemeEntry fallback = allSchemes != null
                    ? allSchemes.Find(s => !s.Name.Equals(scheme.Name, StringComparison.OrdinalIgnoreCase))
                    : null;
                if (fallback != null) ApplyScheme(fallback, null);
                else ResetToWindowsDefault();
            }

            if (!scheme.IsCustomPack)
            {
                using (RegistryKey schemesKey = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors\Schemes", true))
                {
                    if (schemesKey != null && schemesKey.GetValue(scheme.Name) != null)
                    {
                        schemesKey.DeleteValue(scheme.Name, false);
                    }
                }
            }

            string folder = GetSchemeFolder(scheme);
            bool needsManualFolderDelete = false;
            if (deleteFiles && IsSafeToDeleteFolder(folder, cfg))
            {
                try
                {
                    Directory.Delete(folder, true);
                }
                catch (UnauthorizedAccessException)
                {
                    needsManualFolderDelete = true;
                }
            }

            cfg.ExcludeSchemes.Remove(scheme.Name);
            cfg.IncludeSchemes.Remove(scheme.Name);
            SaveConfig(cfg);

            if (needsManualFolderDelete)
            {
                try { Process.Start("explorer.exe", "/select,\"" + folder + "\""); } catch { }
                throw new InvalidOperationException("Đã gỡ khỏi danh sách, nhưng thư mục hệ thống cần quyền Admin để xóa thủ công: " + folder);
            }
        }

        public static void RenameScheme(SchemeEntry scheme, string newName, AppConfig cfg)
        {
            if (scheme == null) throw new ArgumentNullException("scheme");
            newName = SanitizeFolderName(newName);
            if (string.IsNullOrEmpty(newName)) throw new InvalidOperationException("Tên mới không hợp lệ.");
            if (newName.Equals(scheme.Name, StringComparison.OrdinalIgnoreCase)) return;

            bool wasActive = GetCurrentSchemeName().Equals(scheme.Name, StringComparison.OrdinalIgnoreCase);

            if (scheme.IsCustomPack)
            {
                string parentDir = Path.GetDirectoryName(scheme.PackDir.TrimEnd('\\', '/'));
                string newDir = Path.Combine(parentDir, newName);
                if (Directory.Exists(newDir)) throw new InvalidOperationException("Đã tồn tại thư mục tên '" + newName + "'.");
                Directory.Move(scheme.PackDir, newDir);
                scheme.PackDir = newDir;
                string cursorDir = FindCursorDir(newDir);
                if (cursorDir != null) scheme.Paths = BuildPathsFromFolder(cursorDir);
            }
            else
            {
                using (RegistryKey schemesKey = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors\Schemes", true))
                {
                    if (schemesKey == null) throw new InvalidOperationException("Không mở được Registry Schemes.");
                    if (schemesKey.GetValue(newName) != null)
                        throw new InvalidOperationException("Đã tồn tại bộ con trỏ tên '" + newName + "' trong Windows.");
                    object val = schemesKey.GetValue(scheme.Name);
                    if (val == null) throw new InvalidOperationException("Không tìm thấy scheme gốc trong Registry.");
                    schemesKey.SetValue(newName, val, RegistryValueKind.String);
                    schemesKey.DeleteValue(scheme.Name, false);
                }
            }

            if (cfg.ExcludeSchemes.Remove(scheme.Name)) cfg.ExcludeSchemes.Add(newName);
            if (cfg.IncludeSchemes.Remove(scheme.Name)) cfg.IncludeSchemes.Add(newName);
            SaveConfig(cfg);

            scheme.Name = newName;
            if (wasActive) ApplyScheme(scheme, null);
        }

        public static void ReplaceRoleCursor(SchemeEntry scheme, int roleIndex, string newCursorFile)
        {
            if (scheme == null || roleIndex < 0 || roleIndex >= SchemeRoles.Length) return;

            if (scheme.IsCustomPack)
            {
                string cursorDir = FindCursorDir(scheme.PackDir) ?? scheme.PackDir;
                string finalPath = "";
                if (!string.IsNullOrEmpty(newCursorFile) && File.Exists(newCursorFile))
                {
                    string destFile = Path.Combine(cursorDir, Path.GetFileName(newCursorFile));
                    if (!Path.GetFullPath(newCursorFile).Equals(Path.GetFullPath(destFile), StringComparison.OrdinalIgnoreCase))
                    {
                        File.Copy(newCursorFile, destFile, true);
                    }
                    finalPath = destFile;
                }
                scheme.Paths[roleIndex] = finalPath;
                SaveCrsForPack(cursorDir, scheme);
            }
            else
            {
                scheme.Paths[roleIndex] = (!string.IsNullOrEmpty(newCursorFile) && File.Exists(newCursorFile)) ? newCursorFile : "";
                using (RegistryKey schemesKey = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors\Schemes", true))
                {
                    if (schemesKey == null) throw new InvalidOperationException("Không mở được Registry Schemes.");
                    schemesKey.SetValue(scheme.Name, string.Join(",", scheme.Paths), RegistryValueKind.String);
                }
            }

            if (GetCurrentSchemeName().Equals(scheme.Name, StringComparison.OrdinalIgnoreCase))
            {
                ApplyScheme(scheme, null);
            }
        }

        private static void SaveCrsForPack(string cursorDir, SchemeEntry scheme)
        {
            string[] existing = Directory.GetFiles(cursorDir, "*.crs");
            string crsPath = existing.Length > 0
                ? existing[0]
                : Path.Combine(cursorDir, SanitizeFolderName(scheme.Name) + ".crs");

            var sb = new StringBuilder();
            for (int i = 0; i < SchemeRoles.Length && i < scheme.Paths.Length; i++)
            {
                if (string.IsNullOrEmpty(scheme.Paths[i])) continue;
                sb.AppendLine("[" + SchemeRoles[i] + "]");
                sb.AppendLine("Path=" + Path.GetFileName(scheme.Paths[i]));
                sb.AppendLine();
            }
            File.WriteAllText(crsPath, sb.ToString(), Encoding.UTF8);
        }

        public static void ResetToWindowsDefault()
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Control Panel\Cursors"))
            {
                if (key == null) throw new InvalidOperationException("Cannot open HKCU\\Control Panel\\Cursors");
                key.SetValue("", "Windows Default", RegistryValueKind.String);
                key.SetValue("Scheme Source", 2, RegistryValueKind.DWord);
                for (int i = 0; i < SchemeRoles.Length; i++)
                {
                    key.SetValue(SchemeRoles[i], "", RegistryValueKind.ExpandString);
                }
                key.SetValue("Precisionhair", "", RegistryValueKind.ExpandString);
            }
            SystemParametersInfo(SPI_SETCURSORS, 0, IntPtr.Zero, SPIF_SENDCHANGE);
        }

        public static int GetCursorBaseSize()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors"))
            {
                if (key == null) return 32;
                object val = key.GetValue("CursorBaseSize");
                if (val is int) return (int)val;
                return 32;
            }
        }

        public static void SetCursorBaseSize(int sizePx)
        {
            if (sizePx < 32) sizePx = 32;
            if (sizePx > 128) sizePx = 128;
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Control Panel\Cursors"))
            {
                if (key != null) key.SetValue("CursorBaseSize", sizePx, RegistryValueKind.DWord);
            }
            SystemParametersInfo(SPI_SETCURSORS, 0, IntPtr.Zero, SPIF_SENDCHANGE);
        }

        public static List<string> FindBrokenSchemes()
        {
            var broken = new List<string>();

            using (RegistryKey schemesKey = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors\Schemes"))
            {
                if (schemesKey != null)
                {
                    foreach (string name in schemesKey.GetValueNames())
                    {
                        if (string.IsNullOrEmpty(name)) continue;
                        string raw = schemesKey.GetValue(name) as string;
                        if (string.IsNullOrEmpty(raw)) continue;

                        string[] paths = raw.Split(',');
                        bool hasAnyPath = false;
                        bool hasAnyExisting = false;
                        for (int i = 0; i < paths.Length; i++)
                        {
                            string p = paths[i].Trim();
                            if (string.IsNullOrEmpty(p)) continue;
                            hasAnyPath = true;
                            if (p.IndexOf('%') >= 0) p = Environment.ExpandEnvironmentVariables(p);
                            if (File.Exists(p)) { hasAnyExisting = true; break; }
                        }

                        if (hasAnyPath && !hasAnyExisting)
                        {
                            broken.Add(name);
                        }
                    }
                }
            }
            return broken;
        }

        public static int CleanBrokenSchemes(List<string> brokenItems)
        {
            int removed = 0;
            using (RegistryKey schemesKey = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors\Schemes", true))
            {
                foreach (string item in brokenItems)
                {
                    if (schemesKey != null && schemesKey.GetValue(item) != null)
                    {
                        schemesKey.DeleteValue(item, false);
                        removed++;
                    }
                }
            }
            return removed;
        }

        public static string SanitizeFolderName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(c, '_');
            }
            return name.Trim();
        }

        private const string StartupApprovedRegPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";

        public static bool IsStartupEnabled()
        {
            if (!File.Exists(StartupShortcutPath)) return false;

            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupApprovedRegPath))
                {
                    if (key != null)
                    {
                        byte[] data = key.GetValue("RandomCursor.lnk") as byte[];
                        if (data != null && data.Length > 0 && (data[0] & 1) == 1)
                        {
                            return false;
                        }
                    }
                }
            }
            catch
            {
            }
            return true;
        }

        public static void SyncStartupShortcutIfMoved()
        {
            string lnkPath = StartupShortcutPath;
            if (!File.Exists(lnkPath)) return;

            try
            {
                Type wshType = Type.GetTypeFromProgID("WScript.Shell");
                object wsh = Activator.CreateInstance(wshType);
                object sc = wshType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, wsh, new object[] { lnkPath });
                Type scType = sc.GetType();
                string target = (scType.InvokeMember("TargetPath", BindingFlags.GetProperty, null, sc, null) as string) ?? "";
                string args = (scType.InvokeMember("Arguments", BindingFlags.GetProperty, null, sc, null) as string) ?? "";
                string currentExe = Assembly.GetExecutingAssembly().Location;

                if (!target.Trim().Equals(currentExe, StringComparison.OrdinalIgnoreCase) ||
                    !args.Trim().Equals("--silent", StringComparison.OrdinalIgnoreCase))
                {
                    bool wasEnabled = IsStartupEnabled();
                    if (wasEnabled)
                    {
                        SetStartupEnabled(true);
                    }
                }
            }
            catch
            {
            }
        }

        private static void ClearStartupApprovedFlag()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupApprovedRegPath, true))
                {
                    if (key != null && key.GetValue("RandomCursor.lnk") != null)
                    {
                        key.DeleteValue("RandomCursor.lnk", false);
                    }
                }
            }
            catch
            {
            }
        }

        public static void SetStartupEnabled(bool enabled)
        {
            string lnkPath = StartupShortcutPath;
            if (!enabled)
            {
                if (File.Exists(lnkPath)) File.Delete(lnkPath);
                ClearStartupApprovedFlag();
                return;
            }

            Type wshType = Type.GetTypeFromProgID("WScript.Shell");
            object wsh = Activator.CreateInstance(wshType);
            object sc = wshType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, wsh, new object[] { lnkPath });
            Type scType = sc.GetType();
            string exePath = Assembly.GetExecutingAssembly().Location;
            scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { exePath });
            scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, sc, new object[] { "--silent" });
            scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { BaseDir });
            scType.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { "Randomly pick a mouse cursor on Windows startup" });
            scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);

            ClearStartupApprovedFlag();
        }

        public static void RegisterAsWindowsApp()
        {
            string exePath = Assembly.GetExecutingAssembly().Location;

            // 1. Register Start Menu shortcut (update only if missing or moved)
            try
            {
                string smPath = StartMenuShortcutPath;
                bool needSave = true;
                Type wshType = Type.GetTypeFromProgID("WScript.Shell");
                object wsh = Activator.CreateInstance(wshType);
                object sc = wshType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, wsh, new object[] { smPath });
                Type scType = sc.GetType();

                if (File.Exists(smPath))
                {
                    string curTarget = (scType.InvokeMember("TargetPath", BindingFlags.GetProperty, null, sc, null) as string) ?? "";
                    string curIcon = (scType.InvokeMember("IconLocation", BindingFlags.GetProperty, null, sc, null) as string) ?? "";
                    if (curTarget.Trim().Equals(exePath, StringComparison.OrdinalIgnoreCase) &&
                        curIcon.StartsWith(exePath, StringComparison.OrdinalIgnoreCase))
                    {
                        needSave = false;
                    }
                }

                if (needSave)
                {
                    scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { exePath });
                    scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { BaseDir });
                    scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { exePath + ",0" });
                    scType.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { "Quản lý và đổi ngẫu nhiên con trỏ chuột Windows" });
                    scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
                }
            }
            catch
            {
            }

            // 2. Register in HKCU Uninstall (Settings -> Apps -> Installed apps)
            try
            {
                int sizeKb = 100;
                try { sizeKb = Math.Max(64, (int)(new FileInfo(exePath).Length / 1024)); } catch { }

                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallRegPath))
                {
                    if (key != null)
                    {
                        key.SetValue("DisplayName", "RandomCursor", RegistryValueKind.String);
                        key.SetValue("DisplayVersion", "1.3.0", RegistryValueKind.String);
                        key.SetValue("Publisher", "RandomCursor", RegistryValueKind.String);
                        key.SetValue("DisplayIcon", exePath + ",0", RegistryValueKind.String);
                        key.SetValue("InstallLocation", BaseDir.TrimEnd('\\'), RegistryValueKind.String);
                        key.SetValue("UninstallString", "\"" + exePath + "\" --uninstall", RegistryValueKind.String);
                        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                        key.SetValue("EstimatedSize", sizeKb, RegistryValueKind.DWord);
                    }
                }
            }
            catch
            {
            }
        }

        public static void UnregisterWindowsApp()
        {
            if (File.Exists(StartupShortcutPath)) File.Delete(StartupShortcutPath);
            ClearStartupApprovedFlag();
            if (File.Exists(StartMenuShortcutPath)) File.Delete(StartMenuShortcutPath);
            if (File.Exists(DesktopShortcutPath)) File.Delete(DesktopShortcutPath);
            Registry.CurrentUser.DeleteSubKeyTree(UninstallRegPath, false);
        }
    }

    internal static class UiTheme
    {
        // Primary pastel pink hero theme (#F8BED7)
        public static readonly Color PrimaryPink = Color.FromArgb(248, 190, 215);        // #F8BED7
        public static readonly Color PrimaryPinkHover = Color.FromArgb(242, 166, 200);   // #F2A6C8
        public static readonly Color PrimaryPinkPressed = Color.FromArgb(234, 143, 184); // #EA8FB8
        public static readonly Color PrimaryPinkBorder = Color.FromArgb(232, 154, 190);  // #E89ABE

        // Soft blush-white canvas & cards
        public static readonly Color BgForm = Color.FromArgb(255, 246, 250);             // #FFF6FA
        public static readonly Color BgCard = Color.FromArgb(255, 255, 255);             // #FFFFFF
        public static readonly Color BorderCard = Color.FromArgb(242, 210, 224);         // #F2D2E0

        // Typography (high contrast plum-charcoal)
        public static readonly Color TextPrimary = Color.FromArgb(53, 25, 38);           // #351926
        public static readonly Color TextSecondary = Color.FromArgb(122, 86, 104);       // #7A5668
        public static readonly Color TextAccent = Color.FromArgb(174, 62, 114);          // #AE3E72

        // Secondary buttons (white pill/card with soft pink border)
        public static readonly Color BtnSecondaryBg = Color.FromArgb(255, 255, 255);
        public static readonly Color BtnSecondaryHover = Color.FromArgb(255, 240, 246);
        public static readonly Color BtnSecondaryPressed = Color.FromArgb(252, 226, 238);
        public static readonly Color BtnSecondaryBorder = Color.FromArgb(236, 197, 215);

        // Soft pink-tinted accent buttons
        public static readonly Color BtnSoftBg = Color.FromArgb(253, 235, 243);          // #FDEBF3
        public static readonly Color BtnSoftHover = Color.FromArgb(250, 215, 231);       // #FAD7E7
        public static readonly Color BtnSoftPressed = Color.FromArgb(246, 196, 219);     // #F6C4DB
        public static readonly Color BtnSoftBorder = Color.FromArgb(240, 182, 208);      // #F0B6D0
        public static readonly Color BtnSoftText = Color.FromArgb(82, 31, 56);           // #521F38

        // Soft danger buttons
        public static readonly Color BtnDangerBg = Color.FromArgb(255, 240, 243);
        public static readonly Color BtnDangerHover = Color.FromArgb(255, 222, 228);
        public static readonly Color BtnDangerPressed = Color.FromArgb(252, 202, 211);
        public static readonly Color BtnDangerBorder = Color.FromArgb(240, 168, 180);
        public static readonly Color BtnDangerText = Color.FromArgb(180, 35, 60);

        // Solid danger CTA (Confirm Delete dialog)
        public static readonly Color BtnDangerSolidBg = Color.FromArgb(217, 70, 95);
        public static readonly Color BtnDangerSolidHover = Color.FromArgb(196, 52, 77);
        public static readonly Color BtnDangerSolidPressed = Color.FromArgb(175, 40, 64);

        // Disabled button state
        public static readonly Color DisabledBg = Color.FromArgb(247, 239, 243);
        public static readonly Color DisabledBorder = Color.FromArgb(235, 221, 228);
        public static readonly Color DisabledText = Color.FromArgb(176, 152, 164);

        // Toggle switch
        public static readonly Color ToggleOffBg = Color.FromArgb(227, 213, 220);
        public static readonly Color ToggleOffHover = Color.FromArgb(214, 196, 206);
        public static readonly Color ToggleOffBorder = Color.FromArgb(204, 184, 195);

        // Cursor preview box (subtle warm mauve tint so both white and dark cursors stand out)
        public static readonly Color PreviewBg = Color.FromArgb(244, 231, 238);
        public static readonly Color PreviewBorder = Color.FromArgb(235, 187, 209);

        // Status & health colors
        public static readonly Color SuccessText = Color.FromArgb(30, 122, 76);
        public static readonly Color ErrorText = Color.FromArgb(196, 43, 69);
        public static readonly Color WarnText = Color.FromArgb(194, 112, 20);

        public static GraphicsPath CreateRoundedRectPath(RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
            if (rect.Width <= 0f || rect.Height <= 0f)
            {
                path.AddRectangle(rect);
                return path;
            }
            float maxR = Math.Min(rect.Width, rect.Height) / 2f;
            float r = Math.Max(0f, Math.Min(radius, maxR));
            if (r < 0.5f)
            {
                path.AddRectangle(rect);
                return path;
            }
            float d = r * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        public static void StylePrimaryButton(HandButton btn, int radius, Color outerBg)
        {
            btn.CornerRadius = radius;
            btn.OuterBackColor = outerBg;
            btn.FillColor = PrimaryPink;
            btn.HoverColor = PrimaryPinkHover;
            btn.PressedColor = PrimaryPinkPressed;
            btn.BorderColor = PrimaryPinkBorder;
            btn.ForeColor = TextPrimary;
            btn.BorderThickness = 1f;
        }

        public static void StyleSecondaryButton(HandButton btn, int radius, Color outerBg)
        {
            btn.CornerRadius = radius;
            btn.OuterBackColor = outerBg;
            btn.FillColor = BtnSecondaryBg;
            btn.HoverColor = BtnSecondaryHover;
            btn.PressedColor = BtnSecondaryPressed;
            btn.BorderColor = BtnSecondaryBorder;
            btn.ForeColor = TextPrimary;
            btn.BorderThickness = 1f;
        }

        public static void StyleSoftPinkButton(HandButton btn, int radius, Color outerBg)
        {
            btn.CornerRadius = radius;
            btn.OuterBackColor = outerBg;
            btn.FillColor = BtnSoftBg;
            btn.HoverColor = BtnSoftHover;
            btn.PressedColor = BtnSoftPressed;
            btn.BorderColor = BtnSoftBorder;
            btn.ForeColor = BtnSoftText;
            btn.BorderThickness = 1f;
        }

        public static void StyleDangerButton(HandButton btn, int radius, Color outerBg)
        {
            btn.CornerRadius = radius;
            btn.OuterBackColor = outerBg;
            btn.FillColor = BtnDangerBg;
            btn.HoverColor = BtnDangerHover;
            btn.PressedColor = BtnDangerPressed;
            btn.BorderColor = BtnDangerBorder;
            btn.ForeColor = BtnDangerText;
            btn.BorderThickness = 1f;
        }

        public static void StyleDangerSolidButton(HandButton btn, int radius, Color outerBg)
        {
            btn.CornerRadius = radius;
            btn.OuterBackColor = outerBg;
            btn.FillColor = BtnDangerSolidBg;
            btn.HoverColor = BtnDangerSolidHover;
            btn.PressedColor = BtnDangerSolidPressed;
            btn.BorderColor = BtnDangerSolidPressed;
            btn.ForeColor = Color.White;
            btn.BorderThickness = 1f;
        }
    }

    internal class RoundedPanel : Panel
    {
        public int CornerRadius { get; set; }
        public Color CardBackColor { get; set; }
        public Color BorderColor { get; set; }
        public float BorderThickness { get; set; }

        public RoundedPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            CornerRadius = 14;
            CardBackColor = UiTheme.BgCard;
            BorderColor = UiTheme.BorderCard;
            BorderThickness = 1f;
            BackColor = UiTheme.BgForm;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Color outer = Parent != null ? Parent.BackColor : UiTheme.BgForm;
            e.Graphics.Clear(outer);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = UiTheme.CreateRoundedRectPath(rect, CornerRadius))
            {
                using (var br = new SolidBrush(CardBackColor))
                {
                    e.Graphics.FillPath(br, path);
                }
                if (BorderThickness > 0f)
                {
                    using (var pen = new Pen(BorderColor, BorderThickness))
                    {
                        e.Graphics.DrawPath(pen, path);
                    }
                }
            }
        }
    }

    internal class HandButton : Button
    {
        private const int WM_SETCURSOR = 0x0020;
        private static readonly IntPtr IDC_HAND = new IntPtr(32649);

        [DllImport("user32.dll")]
        private static extern IntPtr LoadCursor(IntPtr hInstance, IntPtr lpCursorName);

        [DllImport("user32.dll")]
        private static extern IntPtr SetCursor(IntPtr hCursor);

        private bool _isHovered;
        private bool _isPressed;
        private GraphicsPath _cachedPath;
        private int _cachedW = -1;
        private int _cachedH = -1;
        private int _cachedR = -1;

        public int CornerRadius { get; set; }
        public Color OuterBackColor { get; set; }
        public Color FillColor { get; set; }
        public Color HoverColor { get; set; }
        public Color PressedColor { get; set; }
        public Color BorderColor { get; set; }
        public float BorderThickness { get; set; }

        public HandButton()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            CornerRadius = 11;
            OuterBackColor = UiTheme.BgForm;
            FillColor = UiTheme.BtnSecondaryBg;
            HoverColor = UiTheme.BtnSecondaryHover;
            PressedColor = UiTheme.BtnSecondaryPressed;
            BorderColor = UiTheme.BtnSecondaryBorder;
            BorderThickness = 1f;
            ForeColor = UiTheme.TextPrimary;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_SETCURSOR)
            {
                SetCursor(LoadCursor(IntPtr.Zero, IDC_HAND));
                m.Result = new IntPtr(1);
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _isHovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _isHovered = false;
            _isPressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            if (mevent.Button == MouseButtons.Left)
            {
                _isPressed = true;
                Invalidate();
            }
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            _isPressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            if (!Enabled)
            {
                _isHovered = false;
                _isPressed = false;
            }
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(OuterBackColor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            Color fill = !Enabled
                ? UiTheme.DisabledBg
                : (_isPressed ? PressedColor : (_isHovered ? HoverColor : FillColor));
            Color border = !Enabled ? UiTheme.DisabledBorder : BorderColor;
            Color textColor = !Enabled ? UiTheme.DisabledText : ForeColor;

            if (_cachedPath == null || _cachedW != Width || _cachedH != Height || _cachedR != CornerRadius)
            {
                if (_cachedPath != null) _cachedPath.Dispose();
                _cachedPath = UiTheme.CreateRoundedRectPath(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), CornerRadius);
                _cachedW = Width;
                _cachedH = Height;
                _cachedR = CornerRadius;
            }

            using (var br = new SolidBrush(fill))
            {
                e.Graphics.FillPath(br, _cachedPath);
            }
            if (BorderThickness > 0f)
            {
                using (var pen = new Pen(border, BorderThickness))
                {
                    e.Graphics.DrawPath(pen, _cachedPath);
                }
            }

            TextRenderer.DrawText(
                e.Graphics,
                Text,
                Font,
                ClientRectangle,
                textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _cachedPath != null)
            {
                _cachedPath.Dispose();
                _cachedPath = null;
            }
            base.Dispose(disposing);
        }
    }

    internal class ToggleSwitch : Control
    {
        private const int WM_SETCURSOR = 0x0020;
        private static readonly IntPtr IDC_HAND = new IntPtr(32649);

        [DllImport("user32.dll")]
        private static extern IntPtr LoadCursor(IntPtr hInstance, IntPtr lpCursorName);

        [DllImport("user32.dll")]
        private static extern IntPtr SetCursor(IntPtr hCursor);

        private bool _checked;
        private bool _isHovered;

        public event EventHandler CheckedChanged;

        public Color OuterBackColor { get; set; }

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                Invalidate();
                EventHandler handler = CheckedChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        public ToggleSwitch()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable,
                true);
            Size = new Size(54, 28);
            TabStop = true;
            OuterBackColor = UiTheme.BgCard;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_SETCURSOR)
            {
                SetCursor(LoadCursor(IntPtr.Zero, IDC_HAND));
                m.Result = new IntPtr(1);
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _isHovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _isHovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnClick(EventArgs e)
        {
            Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                Checked = !Checked;
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(OuterBackColor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

            var trackRect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            float radius = trackRect.Height / 2f;

            Color trackFill = _checked
                ? (_isHovered ? UiTheme.PrimaryPinkHover : UiTheme.PrimaryPink)
                : (_isHovered ? UiTheme.ToggleOffHover : UiTheme.ToggleOffBg);
            Color trackBorder = _checked ? UiTheme.PrimaryPinkBorder : UiTheme.ToggleOffBorder;

            using (GraphicsPath trackPath = UiTheme.CreateRoundedRectPath(trackRect, radius))
            {
                using (var br = new SolidBrush(trackFill))
                {
                    e.Graphics.FillPath(br, trackPath);
                }
                using (var pen = new Pen(trackBorder, 1f))
                {
                    e.Graphics.DrawPath(pen, trackPath);
                }
            }

            float pad = 3.5f;
            float thumbSize = Height - pad * 2f;
            float thumbX = _checked ? (Width - thumbSize - pad) : pad;
            var thumbRect = new RectangleF(thumbX, pad, thumbSize, thumbSize);

            using (var shadowBr = new SolidBrush(Color.FromArgb(28, 53, 25, 38)))
            {
                e.Graphics.FillEllipse(shadowBr, thumbRect.X, thumbRect.Y + 1f, thumbRect.Width, thumbRect.Height);
            }
            using (var thumbBr = new SolidBrush(Color.White))
            {
                e.Graphics.FillEllipse(thumbBr, thumbRect);
            }
        }
    }

    internal sealed class CursorHandleCache : IDisposable
    {
        private const uint IMAGE_CURSOR = 2;
        private const uint LR_LOADFROMFILE = 0x0010;

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadImage(IntPtr hinst, string lpszName, uint uType, int cxDesired, int cyDesired, uint fuLoad);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyCursor(IntPtr hCursor);

        private readonly object _lock = new object();
        private readonly Dictionary<string, IntPtr> _cache = new Dictionary<string, IntPtr>(StringComparer.OrdinalIgnoreCase);

        public bool TryGetCached(string path, out IntPtr handle)
        {
            handle = IntPtr.Zero;
            if (string.IsNullOrEmpty(path)) return true;
            lock (_lock)
            {
                return _cache.TryGetValue(path, out handle);
            }
        }

        public IntPtr GetOrLoad(string path)
        {
            if (string.IsNullOrEmpty(path)) return IntPtr.Zero;
            lock (_lock)
            {
                IntPtr existing;
                if (_cache.TryGetValue(path, out existing)) return existing;
            }

            IntPtr loaded = IntPtr.Zero;
            if (File.Exists(path))
            {
                loaded = LoadImage(IntPtr.Zero, path, IMAGE_CURSOR, 48, 48, LR_LOADFROMFILE);
            }

            lock (_lock)
            {
                IntPtr existing;
                if (_cache.TryGetValue(path, out existing))
                {
                    if (loaded != IntPtr.Zero) DestroyCursor(loaded);
                    return existing;
                }
                _cache[path] = loaded;
                return loaded;
            }
        }

        public void Dispose()
        {
            lock (_lock)
            {
                foreach (IntPtr h in _cache.Values)
                {
                    if (h != IntPtr.Zero) DestroyCursor(h);
                }
                _cache.Clear();
            }
        }
    }

    internal class CursorPreviewBox : Control
    {
        private const uint DI_NORMAL = 0x0003;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DrawIconEx(IntPtr hdc, int xLeft, int yTop, IntPtr hIcon, int cxWidth, int cyWidth, uint istepIfAniCur, IntPtr hbrFlickerFreeDraw, uint diFlags);

        private IntPtr _hCursor = IntPtr.Zero;
        private uint _frameIndex;
        private bool _isAnimated;

        public int CornerRadius { get; set; }
        public Color OuterBackColor { get; set; }
        public bool IsAnimated { get { return _hCursor != IntPtr.Zero && _isAnimated; } }

        public CursorPreviewBox()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            CornerRadius = 12;
            OuterBackColor = UiTheme.BgCard;
            BackColor = UiTheme.PreviewBg;
            Size = new Size(74, 74);
        }

        public void SetCursorHandle(IntPtr handle, bool isAnimated)
        {
            _hCursor = handle;
            _frameIndex = 0;
            _isAnimated = isAnimated;
            Invalidate();
        }

        public void StepAnimation()
        {
            if (_hCursor != IntPtr.Zero && _isAnimated)
            {
                _frameIndex++;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(OuterBackColor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = UiTheme.CreateRoundedRectPath(rect, CornerRadius))
            {
                using (var br = new SolidBrush(UiTheme.PreviewBg))
                {
                    e.Graphics.FillPath(br, path);
                }
                using (var pen = new Pen(UiTheme.PreviewBorder, 1f))
                {
                    e.Graphics.DrawPath(pen, path);
                }
            }

            if (_hCursor == IntPtr.Zero)
            {
                using (var br = new SolidBrush(UiTheme.TextSecondary))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    e.Graphics.DrawString("—", Font, br, ClientRectangle, sf);
                }
                return;
            }

            int drawSize = 48;
            int x = (Width - drawSize) / 2;
            int y = (Height - drawSize) / 2;
            IntPtr hdc = e.Graphics.GetHdc();
            try
            {
                bool ok = DrawIconEx(hdc, x, y, _hCursor, drawSize, drawSize, _frameIndex, IntPtr.Zero, DI_NORMAL);
                if (!ok && _frameIndex > 0)
                {
                    _frameIndex = 0;
                    DrawIconEx(hdc, x, y, _hCursor, drawSize, drawSize, 0, IntPtr.Zero, DI_NORMAL);
                }
            }
            finally
            {
                e.Graphics.ReleaseHdc(hdc);
            }
        }
    }

    internal class MainForm : Form
    {
        private AppConfig _cfg = new AppConfig();
        private List<SchemeEntry> _schemes = new List<SchemeEntry>();
        private readonly CursorHandleCache _previewCache = new CursorHandleCache();

        private Font _fontTitle;
        private Font _fontBtnBold;
        private Font _fontSubBold;
        private Font _fontList;
        private Font _fontSmall;
        private Font _fontTiny;

        private Label _lblCurrent;
        private CheckedListBox _lstSchemes;
        private HandButton _btnRandom;
        private HandButton _btnApplySelected;
        private HandButton _btnAdd;
        private HandButton _btnManage;
        private HandButton _btnDeleteScheme;
        private HandButton _btnOpenFolder;
        private HandButton _btnExportZip;
        private HandButton _btnResetDefault;
        private HandButton _btnCleanBroken;
        private HandButton _btnBrowseFolder;
        private HandButton _btnRefresh;
        private Label _lblCursorFolder;
        private ComboBox _cboCursorSize;
        private CheckBox _chkAvoidRepeat;
        private CheckBox _chkSkipDefault;
        private ToggleSwitch _tglStartup;
        private Label _lblStartupState;
        private Label _lblStatus;
        private CursorPreviewBox _previewArrow;
        private CursorPreviewBox _previewHand;
        private System.Windows.Forms.Timer _animTimer;
        private System.Windows.Forms.Timer _watcherDebounceTimer;
        private FileSystemWatcher _folderWatcher;
        private string _watchedFolder = "";
        private bool _isLoadingUi;
        private int _previewGeneration;
        private bool _initialPromptChecked;

        public MainForm()
        {
            _fontTitle = new Font("Segoe UI", 16f, FontStyle.Bold);
            _fontBtnBold = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            _fontSubBold = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _fontList = new Font("Segoe UI", 9.75f);
            _fontSmall = new Font("Segoe UI", 8.5f);
            _fontTiny = new Font("Segoe UI", 8f);

            Text = "RandomCursor";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            AllowDrop = true;
            DoubleBuffered = true;
            KeyPreview = true;
            ClientSize = new Size(588, 676);
            BackColor = UiTheme.BgForm;
            ForeColor = UiTheme.TextPrimary;
            Font = new Font("Segoe UI", 9.25f, FontStyle.Regular);

            DragEnter += OnDragEnter;
            DragDrop += OnDragDrop;
            KeyDown += delegate(object s, KeyEventArgs ke)
            {
                if (ke.KeyCode == Keys.F5)
                {
                    ke.Handled = true;
                    RefreshNow(false);
                }
            };

            BuildLayout();

            _animTimer = new System.Windows.Forms.Timer { Interval = 150 };
            _animTimer.Tick += delegate
            {
                if (!Visible) return;
                _previewArrow.StepAnimation();
                _previewHand.StepAnimation();
            };

            _watcherDebounceTimer = new System.Windows.Forms.Timer { Interval = 600 };
            _watcherDebounceTimer.Tick += delegate
            {
                _watcherDebounceTimer.Stop();
                if (!IsDisposed && Visible) RefreshNow(true);
            };

            // Defer all disk/registry/icon/preview work until right after the window is visible
            Shown += delegate { LoadStateAsync(null); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            // Header accent pill
            DrawCard(e.Graphics, new RectangleF(22.5f, 18.5f, 7f, 23f), 4f, UiTheme.PrimaryPink, UiTheme.PrimaryPinkBorder);
            // Startup card
            DrawCard(e.Graphics, new RectangleF(22.5f, 132.5f, 543f, 55f), 14f, UiTheme.BgCard, UiTheme.BorderCard);
            // Pool list card
            DrawCard(e.Graphics, new RectangleF(22.5f, 222.5f, 353f, 173f), 14f, UiTheme.BgCard, UiTheme.BorderCard);
            // Preview card
            DrawCard(e.Graphics, new RectangleF(388.5f, 222.5f, 177f, 173f), 14f, UiTheme.BgCard, UiTheme.BorderCard);
            // Settings card
            DrawCard(e.Graphics, new RectangleF(22.5f, 494.5f, 543f, 129f), 14f, UiTheme.BgCard, UiTheme.BorderCard);
        }

        private static void DrawCard(Graphics g, RectangleF rect, float radius, Color fill, Color border)
        {
            using (GraphicsPath path = UiTheme.CreateRoundedRectPath(rect, radius))
            using (var br = new SolidBrush(fill))
            using (var pen = new Pen(border, 1f))
            {
                g.FillPath(br, path);
                g.DrawPath(pen, path);
            }
        }

        private void BuildLayout()
        {
            SuspendLayout();

            var lblTitle = new Label
            {
                Text = "RandomCursor",
                Font = _fontTitle,
                ForeColor = UiTheme.TextPrimary,
                BackColor = UiTheme.BgForm,
                Location = new Point(36, 12),
                AutoSize = true
            };
            Controls.Add(lblTitle);

            _lblCurrent = new Label
            {
                Text = "Đang tải...",
                ForeColor = UiTheme.TextAccent,
                BackColor = UiTheme.BgForm,
                Location = new Point(22, 45),
                Size = new Size(544, 22),
                AutoEllipsis = true
            };
            Controls.Add(_lblCurrent);

            // Hero CTA button (#F8BED7 pastel pink pill)
            _btnRandom = new HandButton
            {
                Text = "Đổi con trỏ ngẫu nhiên ngay",
                Font = _fontBtnBold,
                Location = new Point(22, 74),
                Size = new Size(544, 46),
                Enabled = false
            };
            UiTheme.StylePrimaryButton(_btnRandom, 18, UiTheme.BgForm);
            _btnRandom.Click += OnRandomClick;
            Controls.Add(_btnRandom);

            // Prominent Auto-Random on Startup card contents (painted on MainForm at 22, 132)
            var lblStartupTitle = new Label
            {
                Text = "Tự động đổi ngẫu nhiên khi mở máy",
                Font = _fontSubBold,
                ForeColor = UiTheme.TextPrimary,
                BackColor = UiTheme.BgCard,
                Location = new Point(38, 141),
                Size = new Size(340, 20)
            };
            Controls.Add(lblStartupTitle);

            var lblStartupSub = new Label
            {
                Text = "Chạy ngầm khi khởi động Windows để đổi bộ con trỏ mới",
                Font = _fontSmall,
                ForeColor = UiTheme.TextSecondary,
                BackColor = UiTheme.BgCard,
                Location = new Point(38, 162),
                Size = new Size(350, 18)
            };
            Controls.Add(lblStartupSub);

            _lblStartupState = new Label
            {
                Text = "Đang TẮT",
                Font = _fontSubBold,
                ForeColor = UiTheme.TextSecondary,
                BackColor = UiTheme.BgCard,
                Location = new Point(396, 149),
                Size = new Size(92, 22),
                TextAlign = ContentAlignment.MiddleRight
            };
            _lblStartupState.Click += delegate { _tglStartup.Checked = !_tglStartup.Checked; };
            Controls.Add(_lblStartupState);

            _tglStartup = new ToggleSwitch
            {
                Location = new Point(496, 146),
                Size = new Size(54, 28),
                OuterBackColor = UiTheme.BgCard
            };
            _tglStartup.CheckedChanged += OnStartupChanged;
            Controls.Add(_tglStartup);

            // Pool section header
            var lblList = new Label
            {
                Text = "Pool con trỏ (tích để bật/tắt trong random, nháy đúp để áp dụng):",
                ForeColor = UiTheme.TextSecondary,
                BackColor = UiTheme.BgForm,
                Font = _fontSmall,
                Location = new Point(24, 200),
                AutoSize = true
            };
            Controls.Add(lblList);

            // CheckedListBox inside painted card (22, 222)
            _lstSchemes = new CheckedListBox
            {
                Location = new Point(32, 232),
                Size = new Size(334, 154),
                BackColor = UiTheme.BgCard,
                ForeColor = UiTheme.TextPrimary,
                BorderStyle = BorderStyle.None,
                Font = _fontList,
                CheckOnClick = false,
                IntegralHeight = false,
                AllowDrop = true
            };
            _lstSchemes.DragEnter += OnDragEnter;
            _lstSchemes.DragDrop += OnDragDrop;
            _lstSchemes.SelectedIndexChanged += OnSchemeSelectionChanged;
            _lstSchemes.ItemCheck += OnSchemeItemCheck;
            _lstSchemes.DoubleClick += OnApplySelectedClick;
            Controls.Add(_lstSchemes);

            // Live cursor preview inside painted card (388, 222)
            var lblPreviewTitle = new Label
            {
                Text = "Xem trước",
                Font = _fontSubBold,
                ForeColor = UiTheme.TextPrimary,
                BackColor = UiTheme.BgCard,
                Location = new Point(400, 232),
                AutoSize = true
            };
            Controls.Add(lblPreviewTitle);

            _previewArrow = new CursorPreviewBox
            {
                Location = new Point(400, 258),
                Size = new Size(74, 74),
                CornerRadius = 12,
                OuterBackColor = UiTheme.BgCard
            };
            Controls.Add(_previewArrow);

            _previewHand = new CursorPreviewBox
            {
                Location = new Point(480, 258),
                Size = new Size(74, 74),
                CornerRadius = 12,
                OuterBackColor = UiTheme.BgCard
            };
            Controls.Add(_previewHand);

            Controls.Add(new Label
            {
                Text = "Mũi tên",
                ForeColor = UiTheme.TextSecondary,
                BackColor = UiTheme.BgCard,
                Location = new Point(400, 335),
                Size = new Size(74, 18),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = _fontSmall
            });

            Controls.Add(new Label
            {
                Text = "Bàn tay",
                ForeColor = UiTheme.TextSecondary,
                BackColor = UiTheme.BgCard,
                Location = new Point(480, 335),
                Size = new Size(74, 18),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = _fontSmall
            });

            Controls.Add(new Label
            {
                Text = "Kéo thả .zip / thư mục\nhoặc .exe vào cửa sổ",
                ForeColor = UiTheme.TextAccent,
                BackColor = UiTheme.BgCard,
                Location = new Point(396, 356),
                Size = new Size(162, 32),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = _fontTiny
            });

            // Row 1 primary actions
            _btnApplySelected = new HandButton
            {
                Text = "Áp dụng bộ chọn",
                Location = new Point(22, 408),
                Size = new Size(134, 34),
                Enabled = false
            };
            UiTheme.StyleSecondaryButton(_btnApplySelected, 11, UiTheme.BgForm);
            _btnApplySelected.Click += OnApplySelectedClick;
            Controls.Add(_btnApplySelected);

            _btnAdd = new HandButton
            {
                Text = "+ Thêm bộ con trỏ",
                Location = new Point(164, 408),
                Size = new Size(142, 34)
            };
            UiTheme.StyleSoftPinkButton(_btnAdd, 11, UiTheme.BgForm);
            _btnAdd.Click += OnAddClick;
            Controls.Add(_btnAdd);

            _btnManage = new HandButton
            {
                Text = "Quản lý / Chi tiết",
                Location = new Point(314, 408),
                Size = new Size(134, 34),
                Enabled = false
            };
            UiTheme.StyleSoftPinkButton(_btnManage, 11, UiTheme.BgForm);
            _btnManage.Click += OnManageClick;
            Controls.Add(_btnManage);

            _btnDeleteScheme = new HandButton
            {
                Text = "Xóa khỏi máy",
                Location = new Point(456, 408),
                Size = new Size(110, 34),
                Enabled = false
            };
            UiTheme.StyleDangerButton(_btnDeleteScheme, 11, UiTheme.BgForm);
            _btnDeleteScheme.Click += OnDeleteSchemeClick;
            Controls.Add(_btnDeleteScheme);

            // Row 2 management utilities
            _btnOpenFolder = new HandButton
            {
                Text = "Mở thư mục",
                Location = new Point(22, 450),
                Size = new Size(124, 32),
                Enabled = false
            };
            UiTheme.StyleSecondaryButton(_btnOpenFolder, 10, UiTheme.BgForm);
            _btnOpenFolder.Click += OnOpenSchemeFolderClick;
            Controls.Add(_btnOpenFolder);

            _btnExportZip = new HandButton
            {
                Text = "Xuất .zip",
                Location = new Point(154, 450),
                Size = new Size(114, 32),
                Enabled = false
            };
            UiTheme.StyleSecondaryButton(_btnExportZip, 10, UiTheme.BgForm);
            _btnExportZip.Click += OnExportZipClick;
            Controls.Add(_btnExportZip);

            _btnResetDefault = new HandButton
            {
                Text = "Về mặc định Win",
                Location = new Point(276, 450),
                Size = new Size(144, 32)
            };
            UiTheme.StyleSecondaryButton(_btnResetDefault, 10, UiTheme.BgForm);
            _btnResetDefault.Click += OnResetDefaultClick;
            Controls.Add(_btnResetDefault);

            _btnCleanBroken = new HandButton
            {
                Text = "Dọn bộ hỏng",
                Location = new Point(428, 450),
                Size = new Size(138, 32)
            };
            UiTheme.StyleSecondaryButton(_btnCleanBroken, 10, UiTheme.BgForm);
            _btnCleanBroken.Click += OnCleanBrokenClick;
            Controls.Add(_btnCleanBroken);

            // Settings card contents (painted on MainForm at 22, 494)
            Controls.Add(new Label
            {
                Text = "Thư mục lưu:",
                Font = _fontSubBold,
                ForeColor = UiTheme.TextPrimary,
                BackColor = UiTheme.BgCard,
                Location = new Point(38, 509),
                AutoSize = true
            });

            _lblCursorFolder = new Label
            {
                Text = "(Chưa chọn thư mục)",
                Font = _fontSmall,
                ForeColor = UiTheme.TextAccent,
                BackColor = UiTheme.BgCard,
                Location = new Point(128, 511),
                Size = new Size(288, 18),
                AutoEllipsis = true
            };
            Controls.Add(_lblCursorFolder);

            _btnBrowseFolder = new HandButton
            {
                Text = "Chọn thư mục...",
                Location = new Point(422, 504),
                Size = new Size(128, 28)
            };
            UiTheme.StyleSoftPinkButton(_btnBrowseFolder, 10, UiTheme.BgCard);
            _btnBrowseFolder.Click += OnBrowseFolderClick;
            Controls.Add(_btnBrowseFolder);

            _chkAvoidRepeat = new CheckBox
            {
                Text = "Không chọn trùng bộ con trỏ vừa dùng",
                Location = new Point(38, 546),
                AutoSize = true,
                ForeColor = UiTheme.TextPrimary,
                BackColor = UiTheme.BgCard
            };
            _chkAvoidRepeat.CheckedChanged += OnOptionChanged;
            Controls.Add(_chkAvoidRepeat);

            _chkSkipDefault = new CheckBox
            {
                Text = "Tự động bỏ qua con trỏ mặc định của Windows",
                Location = new Point(38, 578),
                AutoSize = true,
                ForeColor = UiTheme.TextPrimary,
                BackColor = UiTheme.BgCard
            };
            _chkSkipDefault.CheckedChanged += OnOptionChanged;
            Controls.Add(_chkSkipDefault);

            var lblSize = new Label
            {
                Text = "Kích thước:",
                ForeColor = UiTheme.TextSecondary,
                BackColor = UiTheme.BgCard,
                Location = new Point(384, 547),
                AutoSize = true
            };
            Controls.Add(lblSize);

            _cboCursorSize = new ComboBox
            {
                Location = new Point(466, 543),
                Size = new Size(84, 24),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = UiTheme.BgForm,
                ForeColor = UiTheme.TextPrimary
            };
            _cboCursorSize.Items.AddRange(new object[] { "32 px", "48 px", "64 px", "80 px", "96 px" });
            _cboCursorSize.SelectedIndexChanged += OnCursorSizeChanged;
            Controls.Add(_cboCursorSize);

            _btnRefresh = new HandButton
            {
                Text = "Làm mới (F5)",
                Location = new Point(438, 576),
                Size = new Size(112, 30)
            };
            UiTheme.StyleSoftPinkButton(_btnRefresh, 10, UiTheme.BgCard);
            _btnRefresh.Click += delegate { RefreshNow(false); };
            Controls.Add(_btnRefresh);

            // Status bar
            _lblStatus = new Label
            {
                Text = "Sẵn sàng. Chọn thư mục chứa con trỏ hoặc kéo thả vào cửa sổ.",
                ForeColor = UiTheme.SuccessText,
                BackColor = UiTheme.BgForm,
                Font = _fontSmall,
                Location = new Point(24, 636),
                Size = new Size(540, 24),
                AutoEllipsis = true
            };
            Controls.Add(_lblStatus);

            ResumeLayout(false);
        }

        private void UpdateStartupStateLabel(bool enabled)
        {
            _lblStartupState.Text = enabled ? "Đang BẬT" : "Đang TẮT";
            _lblStartupState.ForeColor = enabled ? UiTheme.TextAccent : UiTheme.TextSecondary;
        }

        private void RefreshNow(bool fromAutoWatch)
        {
            var prevNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (SchemeEntry s in _schemes) prevNames.Add(s.Name);

            if (!fromAutoWatch) SetStatus("Đang quét lại thư mục con trỏ...");
            LoadStateAsync(null, true, prevNames, fromAutoWatch);
        }

        private void SetupFolderWatcher(string folderPath)
        {
            string normalized = (!string.IsNullOrEmpty(folderPath) && Directory.Exists(folderPath))
                ? Path.GetFullPath(folderPath).TrimEnd('\\', '/')
                : "";

            if (normalized.Equals(_watchedFolder, StringComparison.OrdinalIgnoreCase)) return;

            if (_folderWatcher != null)
            {
                try { _folderWatcher.EnableRaisingEvents = false; _folderWatcher.Dispose(); } catch { }
                _folderWatcher = null;
            }
            _watchedFolder = normalized;

            if (string.IsNullOrEmpty(normalized)) return;

            try
            {
                var watcher = new FileSystemWatcher(normalized)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.DirectoryName | NotifyFilters.FileName | NotifyFilters.LastWrite
                };
                FileSystemEventHandler onFsChange = delegate { TriggerWatcherDebounce(); };
                RenamedEventHandler onFsRename = delegate { TriggerWatcherDebounce(); };
                watcher.Created += onFsChange;
                watcher.Deleted += onFsChange;
                watcher.Renamed += onFsRename;
                watcher.EnableRaisingEvents = true;
                _folderWatcher = watcher;
            }
            catch
            {
            }
        }

        private void TriggerWatcherDebounce()
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    if (IsDisposed || _watcherDebounceTimer == null) return;
                    _watcherDebounceTimer.Stop();
                    _watcherDebounceTimer.Start();
                });
            }
            catch
            {
            }
        }

        private void LoadStateAsync(string selectName)
        {
            LoadStateAsync(selectName, false, null, false);
        }

        private void LoadStateAsync(string selectName, bool reportRefresh, HashSet<string> prevNames, bool fromAutoWatch)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    CursorService.RegisterAsWindowsApp();
                    CursorService.SyncStartupShortcutIfMoved();
                    AppConfig cfg = CursorService.LoadConfig();
                    bool startupEnabled = CursorService.IsStartupEnabled();
                    string active = CursorService.GetCurrentSchemeName();
                    int baseSize = CursorService.GetCursorBaseSize();
                    List<SchemeEntry> schemes = CursorService.LoadAllSchemes(cfg, true, null);
                    Icon appIcon = null;
                    if (!_initialPromptChecked)
                    {
                        try { appIcon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); } catch { }
                    }

                    if (!IsDisposed && IsHandleCreated)
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            if (IsDisposed) return;
                            if (appIcon != null) Icon = appIcon;
                            _isLoadingUi = true;
                            try
                            {
                                _cfg = cfg;
                                _chkAvoidRepeat.Checked = _cfg.AvoidRepeat;
                                _chkSkipDefault.Checked = _cfg.SkipDefaultSchemes;
                                _tglStartup.Checked = startupEnabled;
                                UpdateStartupStateLabel(startupEnabled);
                                UpdateCursorFolderLabel();
                                SetupFolderWatcher(_cfg.CursorFolder);
                                SelectCursorSizeItem(baseSize);
                                _lblCurrent.Text = "Đang dùng: " + (string.IsNullOrEmpty(active) ? "(Mặc định)" : active);
                                PopulateSchemesList(schemes, selectName ?? active);
                            }
                            finally
                            {
                                _isLoadingUi = false;
                            }

                            if (reportRefresh)
                            {
                                int added = 0;
                                if (prevNames != null)
                                {
                                    foreach (SchemeEntry s in schemes)
                                    {
                                        if (!prevNames.Contains(s.Name)) added++;
                                    }
                                }
                                if (added > 0)
                                {
                                    SetStatus((fromAutoWatch ? "Tự động cập nhật" : "Đã làm mới") + " — phát hiện thêm " + added + " bộ mới (tổng " + schemes.Count + " bộ).");
                                }
                                else if (!fromAutoWatch)
                                {
                                    SetStatus("Đã làm mới danh sách (" + schemes.Count + " bộ con trỏ).");
                                }
                            }

                            if (!_initialPromptChecked)
                            {
                                _initialPromptChecked = true;
                                if (!_cfg.StartupPrompted)
                                {
                                    _cfg.StartupPrompted = true;
                                    try { CursorService.SaveConfig(_cfg); } catch { }

                                    if (!startupEnabled)
                                    {
                                        DialogResult dr = MessageBox.Show(
                                            this,
                                            "Bạn có muốn tự động đổi con trỏ ngẫu nhiên mỗi khi mở máy (chạy ngầm) không?",
                                            "Thiết lập lần đầu - RandomCursor",
                                            MessageBoxButtons.YesNo,
                                            MessageBoxIcon.Question);

                                        if (dr == DialogResult.Yes)
                                        {
                                            try
                                            {
                                                CursorService.SetStartupEnabled(true);
                                                _isLoadingUi = true;
                                                _tglStartup.Checked = true;
                                                UpdateStartupStateLabel(true);
                                                _isLoadingUi = false;
                                                SetStatus("Đã bật tự động đổi con trỏ khi mở máy.");
                                            }
                                            catch (Exception ex)
                                            {
                                                _isLoadingUi = false;
                                                SetStatus("Lỗi bật Startup: " + ex.Message, true);
                                            }
                                        }
                                    }
                                }
                            }
                        });
                    }
                }
                catch (Exception ex)
                {
                    if (!IsDisposed && IsHandleCreated)
                    {
                        BeginInvoke((MethodInvoker)delegate { SetStatus("Lỗi tải cấu hình: " + ex.Message, true); });
                    }
                }
            });
        }

        private void PopulateSchemesList(List<SchemeEntry> schemes, string targetName)
        {
            _schemes = schemes;
            _lstSchemes.BeginUpdate();
            try
            {
                _lstSchemes.Items.Clear();
                int targetIdx = -1;
                int enabledCount = 0;

                for (int i = 0; i < _schemes.Count; i++)
                {
                    bool isIncluded = !_cfg.ExcludeSchemes.Contains(_schemes[i].Name);
                    if (isIncluded) enabledCount++;
                    _lstSchemes.Items.Add(_schemes[i], isIncluded);

                    if (!string.IsNullOrEmpty(targetName) &&
                        _schemes[i].Name.Equals(targetName, StringComparison.OrdinalIgnoreCase))
                    {
                        targetIdx = i;
                    }
                }

                if (targetIdx >= 0) _lstSchemes.SelectedIndex = targetIdx;
                else if (_lstSchemes.Items.Count > 0) _lstSchemes.SelectedIndex = 0;

                _btnRandom.Enabled = enabledCount > 0;
                _btnApplySelected.Enabled = _schemes.Count > 0;
            }
            finally
            {
                _lstSchemes.EndUpdate();
            }

            UpdatePreviewAndButtons();

            if (_schemes.Count == 0)
            {
                SetStatus("Chưa có bộ con trỏ nào. Hãy kéo thả .zip / thư mục / .exe vào cửa sổ.", true);
            }
        }

        private void UpdatePreviewAndButtons()
        {
            var selected = _lstSchemes.SelectedItem as SchemeEntry;
            if (selected == null)
            {
                _previewArrow.SetCursorHandle(IntPtr.Zero, false);
                _previewHand.SetCursorHandle(IntPtr.Zero, false);
                _animTimer.Stop();
                _btnManage.Enabled = false;
                _btnDeleteScheme.Enabled = false;
                _btnOpenFolder.Enabled = false;
                _btnExportZip.Enabled = false;
                return;
            }

            _btnManage.Enabled = true;
            _btnDeleteScheme.Enabled = true;
            _btnOpenFolder.Enabled = CursorService.GetSchemeFolder(selected) != null;
            _btnExportZip.Enabled = true;

            string arrowPath = (selected.Paths != null && selected.Paths.Length > 0) ? selected.Paths[0] : null;
            string handPath = (selected.Paths != null && selected.Paths.Length > 14) ? selected.Paths[14] : null;
            bool arrowAni = !string.IsNullOrEmpty(arrowPath) && arrowPath.EndsWith(".ani", StringComparison.OrdinalIgnoreCase);
            bool handAni = !string.IsNullOrEmpty(handPath) && handPath.EndsWith(".ani", StringComparison.OrdinalIgnoreCase);

            IntPtr hArrow, hHand;
            if (_previewCache.TryGetCached(arrowPath, out hArrow) && _previewCache.TryGetCached(handPath, out hHand))
            {
                ApplyPreviewHandles(hArrow, arrowAni, hHand, handAni);
                return;
            }

            int gen = Interlocked.Increment(ref _previewGeneration);
            ThreadPool.QueueUserWorkItem(delegate
            {
                IntPtr a = _previewCache.GetOrLoad(arrowPath);
                IntPtr h = _previewCache.GetOrLoad(handPath);
                if (gen != _previewGeneration || IsDisposed || !IsHandleCreated) return;

                BeginInvoke((MethodInvoker)delegate
                {
                    if (gen != _previewGeneration || IsDisposed) return;
                    ApplyPreviewHandles(a, arrowAni, h, handAni);
                });
            });
        }

        private void ApplyPreviewHandles(IntPtr hArrow, bool arrowAni, IntPtr hHand, bool handAni)
        {
            _previewArrow.SetCursorHandle(hArrow, arrowAni);
            _previewHand.SetCursorHandle(hHand, handAni);

            if (_previewArrow.IsAnimated || _previewHand.IsAnimated)
            {
                if (!_animTimer.Enabled) _animTimer.Start();
            }
            else
            {
                if (_animTimer.Enabled) _animTimer.Stop();
            }
        }

        private void OnSchemeSelectionChanged(object sender, EventArgs e)
        {
            UpdatePreviewAndButtons();
        }

        private void OnSchemeItemCheck(object sender, ItemCheckEventArgs e)
        {
            if (_isLoadingUi) return;
            var item = _lstSchemes.Items[e.Index] as SchemeEntry;
            if (item == null) return;

            if (e.NewValue == CheckState.Checked)
                _cfg.ExcludeSchemes.Remove(item.Name);
            else
                _cfg.ExcludeSchemes.Add(item.Name);

            try
            {
                CursorService.SaveConfig(_cfg);
                int enabledCount = 0;
                for (int i = 0; i < _schemes.Count; i++)
                {
                    if (!_cfg.ExcludeSchemes.Contains(_schemes[i].Name)) enabledCount++;
                }
                _btnRandom.Enabled = enabledCount > 0;
                SetStatus(e.NewValue == CheckState.Checked
                    ? ("Đã bật '" + item.Name + "' trong pool random.")
                    : ("Đã tắt '" + item.Name + "' khỏi pool random."));
            }
            catch (Exception ex)
            {
                SetStatus("Lỗi lưu pool: " + ex.Message, true);
            }
        }

        private void OnRandomClick(object sender, EventArgs e)
        {
            var eligible = _schemes.FindAll(s => !_cfg.ExcludeSchemes.Contains(s.Name));
            SchemeEntry chosen = CursorService.ChooseRandomFromPool(eligible, _cfg, null);
            if (chosen == null)
            {
                SetStatus("Không có bộ con trỏ nào đang được tích chọn.", true);
                return;
            }

            SelectSchemeInList(chosen.Name);
            ApplySchemeAsync(chosen, "UI", "Đã đổi ngẫu nhiên sang: " + chosen.Name);
        }

        private void OnApplySelectedClick(object sender, EventArgs e)
        {
            var selected = _lstSchemes.SelectedItem as SchemeEntry;
            if (selected == null) return;
            ApplySchemeAsync(selected, "UI-Manual", "Đã áp dụng bộ: " + selected.Name);
        }

        private void ApplySchemeAsync(SchemeEntry scheme, string tag, string successMsg)
        {
            _lblCurrent.Text = "Đang dùng: " + scheme.Name;
            SetStatus(successMsg);

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    var log = new StringBuilder();
                    log.AppendLine("Run at: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " (" + tag + ")");
                    CursorService.ApplyScheme(scheme, log);
                    log.AppendLine("Applied scheme: " + scheme.Name);
                    File.WriteAllText(CursorService.LogPath, log.ToString(), Encoding.UTF8);
                }
                catch (Exception ex)
                {
                    if (!IsDisposed && IsHandleCreated)
                    {
                        BeginInvoke((MethodInvoker)delegate { SetStatus("Lỗi: " + ex.Message, true); });
                    }
                }
            });
        }

        private void UpdateCursorFolderLabel()
        {
            if (string.IsNullOrEmpty(_cfg.CursorFolder))
            {
                _lblCursorFolder.Text = "(Chưa chọn — chỉ dùng bộ đã cài Windows)";
                _lblCursorFolder.ForeColor = UiTheme.TextSecondary;
            }
            else if (!Directory.Exists(_cfg.CursorFolder))
            {
                _lblCursorFolder.Text = _cfg.CursorFolder + " (Không tồn tại)";
                _lblCursorFolder.ForeColor = UiTheme.ErrorText;
            }
            else
            {
                _lblCursorFolder.Text = _cfg.CursorFolder;
                _lblCursorFolder.ForeColor = UiTheme.TextAccent;
            }
        }

        private bool ChooseCursorFolder()
        {
            using (var fbd = new FolderBrowserDialog())
            {
                fbd.Description = "Chọn thư mục chứa các bộ con trỏ chuột của bạn (không copy nhân bản)";
                if (!string.IsNullOrEmpty(_cfg.CursorFolder) && Directory.Exists(_cfg.CursorFolder))
                {
                    fbd.SelectedPath = _cfg.CursorFolder;
                }
                if (fbd.ShowDialog(this) != DialogResult.OK) return false;

                _cfg.CursorFolder = fbd.SelectedPath;
                CursorService.SaveConfig(_cfg);
                UpdateCursorFolderLabel();
                LoadStateAsync(null);
                SetStatus("Đã chọn thư mục chứa con trỏ: " + _cfg.CursorFolder);
                return true;
            }
        }

        private void OnBrowseFolderClick(object sender, EventArgs e)
        {
            ChooseCursorFolder();
        }

        private void OnAddClick(object sender, EventArgs e)
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("Chọn thư mục chứa con trỏ...", null, delegate { ChooseCursorFolder(); });
            menu.Items.Add("Giải nén file .zip vào thư mục đang chọn...", null, delegate
            {
                using (var ofd = new OpenFileDialog())
                {
                    ofd.Title = "Chọn file .zip chứa bộ con trỏ";
                    ofd.Filter = "ZIP Archive (*.zip)|*.zip";
                    ofd.Multiselect = true;
                    if (ofd.ShowDialog(this) == DialogResult.OK)
                    {
                        ImportItems(ofd.FileNames);
                    }
                }
            });
            menu.Items.Add("Chạy file cài đặt .exe...", null, delegate
            {
                using (var ofd = new OpenFileDialog())
                {
                    ofd.Title = "Chọn file cài đặt con trỏ (.exe)";
                    ofd.Filter = "Installer (*.exe)|*.exe";
                    ofd.Multiselect = true;
                    if (ofd.ShowDialog(this) == DialogResult.OK)
                    {
                        ImportItems(ofd.FileNames);
                    }
                }
            });
            menu.Show(_btnAdd, new Point(0, _btnAdd.Height));
        }

        private void OnManageClick(object sender, EventArgs e)
        {
            var selected = _lstSchemes.SelectedItem as SchemeEntry;
            if (selected == null) return;

            using (var mgr = new ManagerForm(selected, _cfg, _schemes, _previewCache))
            {
                mgr.ShowDialog(this);
                if (mgr.Changed)
                {
                    LoadStateAsync(mgr.Deleted ? null : selected.Name);
                    if (mgr.StatusMessage != null) SetStatus(mgr.StatusMessage);
                }
            }
        }

        private void OnOpenSchemeFolderClick(object sender, EventArgs e)
        {
            var selected = _lstSchemes.SelectedItem as SchemeEntry;
            string folder = CursorService.GetSchemeFolder(selected);
            if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
            {
                Process.Start("explorer.exe", folder);
            }
            else if (!string.IsNullOrEmpty(_cfg.CursorFolder) && Directory.Exists(_cfg.CursorFolder))
            {
                Process.Start("explorer.exe", _cfg.CursorFolder);
            }
            else
            {
                SetStatus("Chưa chọn thư mục chứa con trỏ.", true);
            }
        }

        private void OnDeleteSchemeClick(object sender, EventArgs e)
        {
            var selected = _lstSchemes.SelectedItem as SchemeEntry;
            if (selected == null) return;

            using (var dlg = new ConfirmDeleteDialog(selected, _cfg))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    CursorService.DeleteSchemeFromMachine(selected, dlg.DeleteFiles, _cfg, _schemes);
                    LoadStateAsync(null);
                    SetStatus("Đã xóa bộ con trỏ: " + selected.Name);
                }
                catch (Exception ex)
                {
                    SetStatus("Lỗi khi xóa: " + ex.Message, true);
                }
            }
        }

        private void OnExportZipClick(object sender, EventArgs e)
        {
            var selected = _lstSchemes.SelectedItem as SchemeEntry;
            if (selected == null) return;

            using (var sfd = new SaveFileDialog())
            {
                sfd.Title = "Xuất bộ con trỏ ra file .zip";
                sfd.Filter = "ZIP Archive (*.zip)|*.zip";
                sfd.FileName = CursorService.SanitizeFolderName(selected.Name) + ".zip";
                if (sfd.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    CursorService.ExportSchemeToZip(selected, sfd.FileName);
                    SetStatus("Đã xuất ra: " + Path.GetFileName(sfd.FileName));
                }
                catch (Exception ex)
                {
                    SetStatus("Lỗi xuất .zip: " + ex.Message, true);
                }
            }
        }

        private void OnResetDefaultClick(object sender, EventArgs e)
        {
            try
            {
                CursorService.ResetToWindowsDefault();
                _lblCurrent.Text = "Đang dùng: Windows Default";
                SetStatus("Đã khôi phục về con trỏ mặc định của Windows.");
            }
            catch (Exception ex)
            {
                SetStatus("Lỗi khôi phục mặc định: " + ex.Message, true);
            }
        }

        private void OnCleanBrokenClick(object sender, EventArgs e)
        {
            try
            {
                List<string> broken = CursorService.FindBrokenSchemes();
                if (broken.Count == 0)
                {
                    SetStatus("Không tìm thấy bộ con trỏ hỏng nào.");
                    return;
                }

                string msg = "Tìm thấy " + broken.Count + " bộ con trỏ bị thiếu/hỏng file gốc:\n\n• "
                    + string.Join("\n• ", broken.ToArray())
                    + "\n\nBạn có muốn dọn sạch khỏi danh sách không?";
                if (MessageBox.Show(this, msg, "Dọn bộ con trỏ hỏng", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                {
                    return;
                }

                int removed = CursorService.CleanBrokenSchemes(broken);
                LoadStateAsync(null);
                SetStatus("Đã dọn sạch " + removed + " bộ con trỏ hỏng.");
            }
            catch (Exception ex)
            {
                SetStatus("Lỗi dọn bộ hỏng: " + ex.Message, true);
            }
        }

        private void SelectCursorSizeItem(int sizePx)
        {
            string target = sizePx + " px";
            for (int i = 0; i < _cboCursorSize.Items.Count; i++)
            {
                if (_cboCursorSize.Items[i].ToString().Equals(target, StringComparison.OrdinalIgnoreCase))
                {
                    _cboCursorSize.SelectedIndex = i;
                    return;
                }
            }
            _cboCursorSize.SelectedIndex = 0;
        }

        private void OnCursorSizeChanged(object sender, EventArgs e)
        {
            if (_isLoadingUi || _cboCursorSize.SelectedItem == null) return;
            string s = _cboCursorSize.SelectedItem.ToString().Replace(" px", "").Trim();
            int sizePx;
            if (!int.TryParse(s, out sizePx)) return;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    CursorService.SetCursorBaseSize(sizePx);
                    if (!IsDisposed && IsHandleCreated)
                    {
                        BeginInvoke((MethodInvoker)delegate { SetStatus("Đã đổi kích thước con trỏ thành " + sizePx + " px."); });
                    }
                }
                catch (Exception ex)
                {
                    if (!IsDisposed && IsHandleCreated)
                    {
                        BeginInvoke((MethodInvoker)delegate { SetStatus("Lỗi đổi kích thước: " + ex.Message, true); });
                    }
                }
            });
        }

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Copy;
            }
        }

        private void OnDragDrop(object sender, DragEventArgs e)
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null && files.Length > 0)
            {
                ImportItems(files);
            }
        }

        private void ImportItems(string[] paths)
        {
            string lastImported = null;
            bool folderChanged = false;
            var exeQueue = new List<string>();

            foreach (string p in paths)
            {
                try
                {
                    if (Directory.Exists(p))
                    {
                        _cfg.CursorFolder = p;
                        CursorService.SaveConfig(_cfg);
                        UpdateCursorFolderLabel();
                        folderChanged = true;
                    }
                    else if (File.Exists(p))
                    {
                        string ext = Path.GetExtension(p).ToLowerInvariant();
                        if (ext == ".zip")
                        {
                            if (string.IsNullOrEmpty(_cfg.CursorFolder) || !Directory.Exists(_cfg.CursorFolder))
                            {
                                if (!ChooseCursorFolder()) return;
                            }
                            lastImported = CursorService.ExtractZipToFolder(p, _cfg.CursorFolder);
                            _cfg.ExcludeSchemes.Remove(lastImported);
                        }
                        else if (ext == ".inf" || ext == ".crs" || ext == ".ani" || ext == ".cur")
                        {
                            _cfg.CursorFolder = Path.GetDirectoryName(p);
                            CursorService.SaveConfig(_cfg);
                            UpdateCursorFolderLabel();
                            folderChanged = true;
                        }
                        else if (ext == ".exe")
                        {
                            exeQueue.Add(p);
                        }
                        else
                        {
                            SetStatus("Định dạng không hỗ trợ: " + Path.GetFileName(p), true);
                        }
                    }
                }
                catch (Exception ex)
                {
                    SetStatus("Lỗi nhập " + Path.GetFileName(p) + ": " + ex.Message, true);
                }
            }

            if (lastImported != null)
            {
                CursorService.SaveConfig(_cfg);
                LoadStateAsync(lastImported);
                int detected = CursorService.CountDetectedInDir(Path.Combine(_cfg.CursorFolder, lastImported));
                if (detected == 0)
                    SetStatus("Đã giải nén '" + lastImported + "' nhưng không nhận diện được con trỏ nào.", true);
                else
                    SetStatus("Đã giải nén '" + lastImported + "' — nhận diện " + detected + "/" + CursorService.SchemeRoles.Length + " con trỏ.");
            }
            else if (folderChanged)
            {
                LoadStateAsync(null);
                SetStatus("Đã chọn thư mục chứa con trỏ: " + _cfg.CursorFolder);
            }

            if (exeQueue.Count > 0)
            {
                RunExeInstallersAsync(exeQueue);
            }
        }

        private void RunExeInstallersAsync(List<string> exes)
        {
            SetStatus("Đang chạy trình cài đặt (" + Path.GetFileName(exes[0]) + ")...");
            ThreadPool.QueueUserWorkItem(delegate
            {
                foreach (string exe in exes)
                {
                    try
                    {
                        using (Process proc = Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true }))
                        {
                            if (proc != null) proc.WaitForExit();
                        }
                    }
                    catch
                    {
                    }
                }

                if (!IsDisposed && IsHandleCreated)
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        LoadStateAsync(null);
                        SetStatus("Đã cài xong và làm mới danh sách con trỏ.");
                    });
                }
            });
        }

        private void OnOptionChanged(object sender, EventArgs e)
        {
            if (_isLoadingUi) return;
            try
            {
                _cfg.AvoidRepeat = _chkAvoidRepeat.Checked;
                _cfg.SkipDefaultSchemes = _chkSkipDefault.Checked;
                CursorService.SaveConfig(_cfg);
                LoadStateAsync(null);
                SetStatus("Đã lưu cấu hình.");
            }
            catch (Exception ex)
            {
                SetStatus("Lỗi lưu cấu hình: " + ex.Message, true);
            }
        }

        private void OnStartupChanged(object sender, EventArgs e)
        {
            if (_isLoadingUi) return;
            bool desired = _tglStartup.Checked;
            try
            {
                CursorService.SetStartupEnabled(desired);
                UpdateStartupStateLabel(desired);
                SetStatus(desired
                    ? "Đã bật tự động đổi con trỏ khi mở máy."
                    : "Đã tắt tự động đổi con trỏ khi mở máy.");
            }
            catch (Exception ex)
            {
                bool actual = CursorService.IsStartupEnabled();
                _isLoadingUi = true;
                _tglStartup.Checked = actual;
                UpdateStartupStateLabel(actual);
                _isLoadingUi = false;
                SetStatus("Lỗi cài Startup: " + ex.Message, true);
            }
        }

        private void SelectSchemeInList(string name)
        {
            for (int i = 0; i < _lstSchemes.Items.Count; i++)
            {
                var item = _lstSchemes.Items[i] as SchemeEntry;
                if (item != null && item.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    _lstSchemes.SelectedIndex = i;
                    break;
                }
            }
        }

        private void SetStatus(string msg, bool isError = false)
        {
            _lblStatus.ForeColor = isError ? UiTheme.ErrorText : UiTheme.SuccessText;
            _lblStatus.Text = msg;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_animTimer != null)
                {
                    _animTimer.Stop();
                    _animTimer.Dispose();
                }
                if (_watcherDebounceTimer != null)
                {
                    _watcherDebounceTimer.Stop();
                    _watcherDebounceTimer.Dispose();
                }
                if (_folderWatcher != null)
                {
                    try { _folderWatcher.EnableRaisingEvents = false; _folderWatcher.Dispose(); } catch { }
                    _folderWatcher = null;
                }
                _previewCache.Dispose();
                if (_fontTitle != null) _fontTitle.Dispose();
                if (_fontBtnBold != null) _fontBtnBold.Dispose();
                if (_fontSubBold != null) _fontSubBold.Dispose();
                if (_fontList != null) _fontList.Dispose();
                if (_fontSmall != null) _fontSmall.Dispose();
                if (_fontTiny != null) _fontTiny.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal static class Program
    {
        private const int SW_RESTORE = 9;

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        private static void ActivateExistingInstance()
        {
            IntPtr hWnd = IntPtr.Zero;
            try
            {
                using (Process current = Process.GetCurrentProcess())
                {
                    foreach (Process p in Process.GetProcessesByName(current.ProcessName))
                    {
                        try
                        {
                            if (p.Id != current.Id && p.MainWindowHandle != IntPtr.Zero)
                            {
                                hWnd = p.MainWindowHandle;
                                break;
                            }
                        }
                        finally
                        {
                            p.Dispose();
                        }
                    }
                }
            }
            catch
            {
            }

            if (hWnd == IntPtr.Zero)
            {
                hWnd = FindWindow(null, "RandomCursor");
            }

            if (hWnd != IntPtr.Zero)
            {
                if (IsIconic(hWnd)) ShowWindow(hWnd, SW_RESTORE);
                SetForegroundWindow(hWnd);
            }
        }

        [STAThread]
        private static int Main(string[] args)
        {
            // --register : register Start Menu shortcut and Installed Apps entry
            if (args.Length >= 1 && args[0].Equals("--register", StringComparison.OrdinalIgnoreCase))
            {
                CursorService.RegisterAsWindowsApp();
                return 0;
            }

            // --uninstall : remove Start Menu, Startup, and Installed Apps registration
            if (args.Length >= 1 && args[0].Equals("--uninstall", StringComparison.OrdinalIgnoreCase))
            {
                Application.EnableVisualStyles();
                DialogResult dr = MessageBox.Show(
                    "Bạn có muốn gỡ đăng ký RandomCursor khỏi Start Menu, Desktop, Startup và danh sách Installed Apps của Windows không?\n\n(Thư mục chứa app và các bộ con trỏ vẫn được giữ nguyên để bạn xóa thủ công nếu cần.)",
                    "Gỡ cài đặt RandomCursor",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (dr == DialogResult.Yes)
                {
                    try
                    {
                        CursorService.UnregisterWindowsApp();
                        MessageBox.Show("Đã gỡ đăng ký RandomCursor khỏi Windows.", "Hoàn tất", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Lỗi khi gỡ đăng ký: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return 1;
                    }
                }
                return 0;
            }

            // --import <path> : import a .zip / folder into Packs and log the detected role mapping
            if (args.Length >= 2 && args[0].Equals("--import", StringComparison.OrdinalIgnoreCase))
            {
                return RunImportCli(args[1]);
            }

            // Dragging a .zip / folder onto RandomCursor.exe: import it, then open the UI
            if (args.Length == 1 && !args[0].StartsWith("-") && (File.Exists(args[0]) || Directory.Exists(args[0])))
            {
                RunImportCli(args[0]);
                args = new string[0];
            }

            bool silent = false;
            string forcedPick = null;

            for (int i = 0; i < args.Length; i++)
            {
                if (args[i].Equals("--silent", StringComparison.OrdinalIgnoreCase) ||
                    args[i].Equals("-s", StringComparison.OrdinalIgnoreCase))
                {
                    silent = true;
                }
                else if (args[i].Equals("--pick", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    silent = true;
                    forcedPick = args[++i];
                }
            }

            if (silent)
            {
                var log = new StringBuilder();
                log.AppendLine("Run at: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " (Silent)");
                try
                {
                    AppConfig cfg = CursorService.LoadConfig();
                    SchemeEntry chosen = CursorService.PickRandomAndApply(cfg, forcedPick, log);
                    if (chosen == null)
                    {
                        log.AppendLine("ERROR: No valid cursor schemes found.");
                        File.WriteAllText(CursorService.LogPath, log.ToString(), Encoding.UTF8);
                        return 1;
                    }
                    File.WriteAllText(CursorService.LogPath, log.ToString(), Encoding.UTF8);
                    return 0;
                }
                catch (Exception ex)
                {
                    log.AppendLine("EXCEPTION: " + ex);
                    File.WriteAllText(CursorService.LogPath, log.ToString(), Encoding.UTF8);
                    return 1;
                }
            }

            bool createdNew;
            using (var singleInstanceMutex = new Mutex(true, @"Local\RandomCursor_SingleInstance_UI", out createdNew))
            {
                if (!createdNew)
                {
                    ActivateExistingInstance();
                    return 0;
                }

                try
                {
                    ProfileOptimization.SetProfileRoot(CursorService.BaseDir);
                    ProfileOptimization.StartProfile("startup.profile");
                }
                catch
                {
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm());
                GC.KeepAlive(singleInstanceMutex);
                return 0;
            }
        }

        private static int RunImportCli(string path)
        {
            var log = new StringBuilder();
            log.AppendLine("Folder/Import at: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " -> " + path);
            try
            {
                AppConfig cfg = CursorService.LoadConfig();
                string inspectDir;
                if (Directory.Exists(path))
                {
                    cfg.CursorFolder = path;
                    CursorService.SaveConfig(cfg);
                    inspectDir = path;
                }
                else if (path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    string targetRoot = !string.IsNullOrEmpty(cfg.CursorFolder) && Directory.Exists(cfg.CursorFolder)
                        ? cfg.CursorFolder
                        : Path.GetDirectoryName(path);
                    cfg.CursorFolder = targetRoot;
                    string name = CursorService.ExtractZipToFolder(path, targetRoot);
                    cfg.ExcludeSchemes.Remove(name);
                    CursorService.SaveConfig(cfg);
                    inspectDir = Path.Combine(targetRoot, name);
                }
                else
                {
                    cfg.CursorFolder = Path.GetDirectoryName(path);
                    CursorService.SaveConfig(cfg);
                    inspectDir = cfg.CursorFolder;
                }

                string cursorDir = CursorService.FindCursorDir(inspectDir);
                if (cursorDir != null)
                {
                    string[] paths = CursorService.BuildPathsFromFolder(cursorDir);
                    log.AppendLine("Detected (" + CursorService.CountDetected(paths) + "/" + paths.Length + ") in: " + cursorDir);
                }
                else
                {
                    log.AppendLine("CursorFolder set to: " + cfg.CursorFolder);
                }
                File.WriteAllText(CursorService.LogPath, log.ToString(), Encoding.UTF8);
                return 0;
            }
            catch (Exception ex)
            {
                log.AppendLine("EXCEPTION: " + ex.Message);
                File.WriteAllText(CursorService.LogPath, log.ToString(), Encoding.UTF8);
                return 1;
            }
        }
    }
}
