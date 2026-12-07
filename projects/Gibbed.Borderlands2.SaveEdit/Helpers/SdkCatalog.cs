// TJ Ritz's Borderlands Save Editor
// Copyright (C) 2026 TJ Ritz
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <https://www.gnu.org/licenses/>.
//
// SDK mod catalog (bl-sdk mod database), added 2026-12-06 (1.4.3).
// The database has no catalog JSON: bl-sdk.github.io is generated
// from github.com/bl-sdk/bl-sdk.github.io, one Markdown file per mod
// in _willow1_mods/ (Borderlands 1) and _willow2_mods/ (Borderlands 2
// / The Pre-Sequel). Modern entries carry a pyproject_url; the mod's
// real metadata (name, version, supported games, download,
// dependencies) lives in the author's pyproject.toml. Legacy entries
// carry the whole record as front matter. This file fetches the
// entry list through the GitHub Trees API, reads each entry and
// pyproject, and caches the result locally so browsing works
// offline. No hashes or dates exist upstream, so installs compute
// their own SHA-256 and compare version strings.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal enum SdkDownloadKind
    {
        Sdkmod,
        Zip,
        RawPython,
        ManualPage,
    }

    internal sealed class SdkCatalogEntry
    {
        public string Db { get; set; }              // "willow1" / "willow2"
        public string EntryFile { get; set; }       // database file stem
        public string ModuleName { get; set; }      // pyproject [project] name
        public string DisplayName { get; set; }
        public string Author { get; set; }
        public string Description { get; set; }
        public string Version { get; set; }
        public string DownloadUrl { get; set; }
        public string SourceUrl { get; set; }
        public string LicenseName { get; set; }
        public string ModType { get; set; }
        public bool IsLegacy { get; set; }
        public bool AutoEnable { get; set; }
        public bool UsesNativeModules { get; set; }
        public List<string> SupportedGames { get; set; }
        public List<string> Categories { get; set; }
        public List<string> Dependencies { get; set; }   // normalized names
        public string ManagerDependency { get; set; }    // "willow1_mod_manager" / "willow2_mod_manager" / ""
        public string ManagerMinVersion { get; set; }

        public SdkCatalogEntry()
        {
            this.Db = "";
            this.EntryFile = "";
            this.ModuleName = "";
            this.DisplayName = "";
            this.Author = "";
            this.Description = "";
            this.Version = "";
            this.DownloadUrl = "";
            this.SourceUrl = "";
            this.LicenseName = "";
            this.ModType = "";
            this.SupportedGames = new List<string>();
            this.Categories = new List<string>();
            this.Dependencies = new List<string>();
            this.ManagerDependency = "";
            this.ManagerMinVersion = "";
        }

        public string GamesText
        {
            get
            {
                if (this.SupportedGames.Count == 0)
                {
                    return this.Db == "willow1"
                        ? "Borderlands 1"
                        : "Borderlands 2 / The Pre-Sequel";
                }

                var parts = new List<string>();
                foreach (var game in this.SupportedGames)
                {
                    parts.Add(GameDisplayName(game));
                }

                return string.Join(", ", parts.ToArray());
            }
        }

        public static string GameDisplayName(string code)
        {
            switch ((code ?? "").ToUpperInvariant())
            {
                case "BL1": return "Borderlands 1";
                case "BL1E": return "Borderlands 1 GOTY Enhanced";
                case "BL2": return "Borderlands 2";
                case "TPS": return "The Pre-Sequel";
                case "AODK": return "Assault on Dragon Keep";
                default: return code ?? "";
            }
        }

        // gameCode: BL1 / BL1E / BL2 / TPS. An absent supported_games
        // list means every game in the entry's database.
        public bool SupportsGame(string gameCode)
        {
            if (this.SupportedGames.Count == 0)
            {
                return this.Db == "willow1"
                    ? (gameCode == "BL1" || gameCode == "BL1E")
                    : (gameCode == "BL2" || gameCode == "TPS");
            }

            foreach (var game in this.SupportedGames)
            {
                if (string.Equals(game, gameCode, StringComparison.OrdinalIgnoreCase) == true)
                {
                    return true;
                }
            }

            return false;
        }
    }

    internal static class SdkCatalog
    {
        internal const string TreesUrl =
            "https://api.github.com/repos/bl-sdk/bl-sdk.github.io/git/trees/master?recursive=1";
        internal const string RawBase =
            "https://raw.githubusercontent.com/bl-sdk/bl-sdk.github.io/master/";
        internal const int MaxCatalogBytes = 8 * 1024 * 1024;
        internal const int MaxEntryBytes = 512 * 1024;
        internal const int MaxDownloadBytes = 128 * 1024 * 1024;

        private static readonly object _Gate = new object();
        private static List<SdkCatalogEntry> _Entries;
        private static DateTime _FetchedUtc;

        // ------------------------------------------------------------
        // Normalization / version helpers (harness cores)
        // ------------------------------------------------------------

        internal static string NormalizeName(string name)
        {
            if (name == null)
            {
                return "";
            }

            var builder = new StringBuilder();
            foreach (var c in name.ToLowerInvariant())
            {
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
                {
                    builder.Append(c);
                }
            }

            return builder.ToString();
        }

        // Dotted-numeric compare; non-numeric tails compare as text.
        // Returns <0 when a is older, 0 when equal, >0 when newer.
        internal static int CompareVersions(string a, string b)
        {
            var pa = SplitVersion(a);
            var pb = SplitVersion(b);
            var count = Math.Max(pa.Count, pb.Count);
            for (int i = 0; i < count; i++)
            {
                var sa = i < pa.Count ? pa[i] : "0";
                var sb = i < pb.Count ? pb[i] : "0";
                int na, nb;
                var oka = int.TryParse(sa, NumberStyles.Integer, CultureInfo.InvariantCulture, out na);
                var okb = int.TryParse(sb, NumberStyles.Integer, CultureInfo.InvariantCulture, out nb);
                if (oka == true && okb == true)
                {
                    if (na != nb)
                    {
                        return na < nb ? -1 : 1;
                    }
                }
                else
                {
                    var cmp = string.Compare(sa, sb, StringComparison.OrdinalIgnoreCase);
                    if (cmp != 0)
                    {
                        return cmp < 0 ? -1 : 1;
                    }
                }
            }

            return 0;
        }

        private static List<string> SplitVersion(string version)
        {
            var parts = new List<string>();
            if (string.IsNullOrEmpty(version) == true)
            {
                return parts;
            }

            var current = new StringBuilder();
            foreach (var c in version.Trim())
            {
                if (c == '.' || c == '-' || c == '_' || c == '+')
                {
                    parts.Add(current.ToString());
                    current.Length = 0;
                }
                else
                {
                    current.Append(c);
                }
            }

            parts.Add(current.ToString());
            return parts;
        }

        internal static SdkDownloadKind ClassifyDownload(string url)
        {
            if (string.IsNullOrEmpty(url) == true)
            {
                return SdkDownloadKind.ManualPage;
            }

            var lower = url.ToLowerInvariant();
            var query = lower.IndexOf('?');
            if (query >= 0)
            {
                lower = lower.Substring(0, query);
            }

            if (lower.EndsWith(".sdkmod") == true)
            {
                return SdkDownloadKind.Sdkmod;
            }

            if (lower.EndsWith(".zip") == true)
            {
                return SdkDownloadKind.Zip;
            }

            if (lower.EndsWith(".py") == true)
            {
                return SdkDownloadKind.RawPython;
            }

            return SdkDownloadKind.ManualPage;
        }

        // ------------------------------------------------------------
        // Parsing cores (text in, entries out; harness drives these)
        // ------------------------------------------------------------

        // GitHub Trees JSON -> (db, entry file stem) pairs.
        // The same multi-game mod can be listed in both the
        // willow1 and willow2 databases (Terry's field test,
        // Dec 6 2026: EnemyBalancer appeared twice in Browse
        // Mods). Merge duplicates — same normalized module
        // name and author — into one entry carrying the union
        // of supported games, so the browse list shows each
        // mod once and per-game filtering still finds it
        // under every game it supports.
        internal static List<SdkCatalogEntry> MergeDuplicateEntries(
            List<SdkCatalogEntry> entries)
        {
            if (entries == null)
            {
                return new List<SdkCatalogEntry>();
            }

            // Identity: module names match AND (download URLs
            // are equal and non-empty OR authors are equal OR
            // either author is empty). A shared download URL
            // alone never merges different module names (the
            // census found three different mods sharing one
            // releases/latest manual URL). The empty-author
            // arm covers a one-sided pyproject fetch failure,
            // where one database copy knows the author and
            // the other does not.
            var merged = new List<SdkCatalogEntry>();
            foreach (var entry in entries)
            {
                SdkCatalogEntry existing = null;
                foreach (var candidate in merged)
                {
                    if (SameModIdentity(candidate, entry) == true)
                    {
                        existing = candidate;
                        break;
                    }
                }

                if (existing == null)
                {
                    merged.Add(entry);
                    continue;
                }

                MergeEntryInto(existing, entry);
            }

            return merged;
        }

        private static bool SameModIdentity(
            SdkCatalogEntry a, SdkCatalogEntry b)
        {
            if (NormalizeName(a.ModuleName) != NormalizeName(b.ModuleName))
            {
                return false;
            }

            var authorA = NormalizeName(a.Author);
            var authorB = NormalizeName(b.Author);
            if (authorA.Length == 0 || authorB.Length == 0 ||
                authorA == authorB)
            {
                return true;
            }

            return a.DownloadUrl.Length > 0 &&
                string.Equals(a.DownloadUrl, b.DownloadUrl,
                    StringComparison.OrdinalIgnoreCase);
        }

        private static void MergeEntryInto(
            SdkCatalogEntry target, SdkCatalogEntry source)
        {
            // Supported games: an empty list means "every game
            // in my database", so expand before unioning.
            var games = new List<string>();
            foreach (var game in ExpandedGames(target))
            {
                if (games.Contains(game) == false)
                {
                    games.Add(game);
                }
            }

            foreach (var game in ExpandedGames(source))
            {
                if (games.Contains(game) == false)
                {
                    games.Add(game);
                }
            }

            target.SupportedGames = games;

            foreach (var category in source.Categories)
            {
                if (target.Categories.Contains(category) == false)
                {
                    target.Categories.Add(category);
                }
            }

            foreach (var dependency in source.Dependencies)
            {
                if (target.Dependencies.Contains(dependency) == false)
                {
                    target.Dependencies.Add(dependency);
                }
            }

            // Keep the richer record's fields: a real download
            // beats none, the newer version wins, the longer
            // description wins.
            if (target.DownloadUrl.Length == 0 && source.DownloadUrl.Length > 0)
            {
                target.DownloadUrl = source.DownloadUrl;
            }

            if (CompareVersions(source.Version, target.Version) > 0)
            {
                target.Version = source.Version;
                if (source.DownloadUrl.Length > 0)
                {
                    target.DownloadUrl = source.DownloadUrl;
                }
            }

            if (source.Description.Length > target.Description.Length)
            {
                target.Description = source.Description;
            }

            if (target.SourceUrl.Length == 0)
            {
                target.SourceUrl = source.SourceUrl;
            }

            if (target.LicenseName.Length == 0)
            {
                target.LicenseName = source.LicenseName;
            }

            if (target.ManagerMinVersion.Length == 0)
            {
                target.ManagerMinVersion = source.ManagerMinVersion;
            }

            if (target.ModType.Length == 0)
            {
                target.ModType = source.ModType;
            }

            if (target.Author.Length == 0)
            {
                target.Author = source.Author;
            }

            target.AutoEnable = target.AutoEnable || source.AutoEnable;
            target.UsesNativeModules =
                target.UsesNativeModules || source.UsesNativeModules;
        }

        private static List<string> ExpandedGames(SdkCatalogEntry entry)
        {
            if (entry.SupportedGames.Count > 0)
            {
                return new List<string>(entry.SupportedGames);
            }

            return entry.Db == "willow1"
                ? new List<string> { "BL1", "BL1E" }
                : new List<string> { "BL2", "TPS" };
        }

        internal static List<KeyValuePair<string, string>> ParseTrees(string json)
        {
            var result = new List<KeyValuePair<string, string>>();
            JsonValue root;
            try
            {
                root = JsonParser.Parse(json ?? "");
            }
            catch
            {
                return result;
            }

            var obj = root as JsonObject;
            JsonValue treeValue;
            if (obj == null || obj.TryGetValue("tree", out treeValue) == false)
            {
                return result;
            }

            var tree = treeValue as JsonArray;
            if (tree == null)
            {
                return result;
            }

            foreach (var item in tree.Items)
            {
                var entryObj = item as JsonObject;
                JsonValue pathValue;
                if (entryObj == null || entryObj.TryGetValue("path", out pathValue) == false)
                {
                    continue;
                }

                var path = (pathValue as JsonString)?.Value ?? "";
                string db = null;
                if (path.StartsWith("_willow1_mods/") == true)
                {
                    db = "willow1";
                }
                else if (path.StartsWith("_willow2_mods/") == true)
                {
                    db = "willow2";
                }

                if (db == null || path.EndsWith(".md") == false)
                {
                    continue;
                }

                var stem = path.Substring(path.LastIndexOf('/') + 1);
                stem = stem.Substring(0, stem.Length - 3);
                result.Add(new KeyValuePair<string, string>(db, stem));
            }

            return result;
        }

        // One database Markdown entry. Returns the entry with legacy
        // fields filled; modern entries return the pyproject URL.
        internal static SdkCatalogEntry ParseEntryMarkdown(
            string text, string db, string entryFile, out string pyprojectUrl)
        {
            pyprojectUrl = "";
            var entry = new SdkCatalogEntry
            {
                Db = db ?? "",
                EntryFile = entryFile ?? "",
                ModuleName = entryFile ?? "",
                DisplayName = entryFile ?? "",
            };

            var front = ExtractFrontMatter(text ?? "");
            var body = ExtractBody(text ?? "");
            if (front == null)
            {
                entry.Description = FirstParagraph(body);
                return entry;
            }

            var fields = ParseYamlSubset(front);
            string value;
            if (fields.TryGetValue("pyproject_url", out value) == true)
            {
                pyprojectUrl = value.Trim();
            }

            entry.IsLegacy =
                fields.TryGetValue("legacy", out value) == true &&
                string.Equals(value.Trim(), "true", StringComparison.OrdinalIgnoreCase) == true;
            if (fields.TryGetValue("title", out value) == true && value.Trim().Length > 0)
            {
                entry.DisplayName = value.Trim();
            }

            if (fields.TryGetValue("author", out value) == true)
            {
                entry.Author = value.Trim();
            }

            if (fields.TryGetValue("version", out value) == true)
            {
                entry.Version = Unquote(value.Trim());
            }

            if (fields.TryGetValue("download", out value) == true)
            {
                entry.DownloadUrl = value.Trim();
            }

            if (fields.TryGetValue("license.name", out value) == true)
            {
                entry.LicenseName = value.Trim();
            }

            if (fields.TryGetValue("urls.Source Code", out value) == true)
            {
                entry.SourceUrl = value.Trim();
            }

            if (fields.TryGetValue("supported_games", out value) == true)
            {
                entry.SupportedGames = ParseYamlList(value);
            }

            if (fields.TryGetValue("dependencies", out value) == true)
            {
                foreach (var dep in ParseYamlList(value))
                {
                    AddDependency(entry, dep);
                }
            }

            if (fields.TryGetValue("mod_categories", out value) == true)
            {
                foreach (var cat in value.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    entry.Categories.Add(cat.Trim());
                }
            }

            entry.Description = FirstParagraph(body);
            return entry;
        }

        // Fills a modern entry from its pyproject.toml text.
        internal static void ParsePyproject(string text, SdkCatalogEntry entry)
        {
            if (text == null || entry == null)
            {
                return;
            }

            var project = ExtractTomlSection(text, "project");
            var sdkmod = ExtractTomlSection(text, "tool.sdkmod");

            var name = TomlString(project, "name");
            if (name.Length > 0)
            {
                entry.ModuleName = name;
            }

            var version = TomlString(project, "version");
            if (version.Length > 0)
            {
                entry.Version = version;
            }

            var description = TomlString(project, "description");
            if (description.Length > 0)
            {
                entry.Description = FirstParagraph(description.Replace("\\n", "\n"));
            }

            var author = TomlAuthor(text);
            if (author.Length > 0)
            {
                entry.Author = author;
            }

            foreach (var dep in TomlStringArray(project, "dependencies"))
            {
                AddDependency(entry, dep);
            }

            var display = TomlString(sdkmod, "name");
            if (display.Length > 0)
            {
                entry.DisplayName = display;
            }

            var download = TomlString(sdkmod, "download");
            if (download.Length > 0)
            {
                entry.DownloadUrl = download;
            }

            var games = TomlStringArray(sdkmod, "supported_games");
            if (games.Count > 0)
            {
                entry.SupportedGames = games;
            }

            entry.AutoEnable = TomlBool(sdkmod, "auto_enable");
            entry.UsesNativeModules = TomlBool(sdkmod, "uses_native_modules");
            var modType = TomlString(sdkmod, "mod_type");
            if (modType.Length > 0)
            {
                entry.ModType = modType;
            }

            var license = TomlInlineName(sdkmod, "license");
            if (license.Length == 0)
            {
                license = TomlInlineName(project, "license");
            }

            if (license.Length > 0)
            {
                entry.LicenseName = license;
            }
        }

        private static void AddDependency(SdkCatalogEntry entry, string raw)
        {
            if (string.IsNullOrEmpty(raw) == true)
            {
                return;
            }

            var match = Regex.Match(raw.Trim(), "^([A-Za-z0-9_.\\-]+)\\s*(.*)$");
            if (match.Success == false)
            {
                return;
            }

            var name = NormalizeName(match.Groups[1].Value);
            var rest = match.Groups[2].Value ?? "";
            if (name == "willow1modmanager" || name == "willow2modmanager")
            {
                entry.ManagerDependency =
                    name == "willow1modmanager" ? "willow1_mod_manager" : "willow2_mod_manager";
                var min = Regex.Match(rest, ">=\\s*([0-9][0-9A-Za-z.\\-]*)");
                entry.ManagerMinVersion = min.Success == true ? min.Groups[1].Value : "";
                return;
            }

            if (entry.Dependencies.Contains(name) == false)
            {
                entry.Dependencies.Add(name);
            }
        }

        // ------------------------------------------------------------
        // Install planning (dependency order; harness core)
        // ------------------------------------------------------------

        internal sealed class SdkInstallPlan
        {
            public readonly List<SdkCatalogEntry> Steps = new List<SdkCatalogEntry>();
            public readonly List<string> Notes = new List<string>();
            public bool NeedsManager;
            public string ManagerName = "";
            public string ManagerMinVersion = "";
            public string Blocker;
        }

        // Orders installs dependencies-first. installedNames are
        // normalized module names already in sdk_mods (including the
        // base stack). Unresolvable dependencies become notes, not
        // silent skips.
        internal static SdkInstallPlan PlanInstall(
            List<SdkCatalogEntry> catalog, SdkCatalogEntry target,
            HashSet<string> installedNames, bool sdkInstalled)
        {
            var plan = new SdkInstallPlan();
            if (target == null)
            {
                plan.Blocker = "no mod was picked.";
                return plan;
            }

            if (ClassifyDownload(target.DownloadUrl) == SdkDownloadKind.ManualPage)
            {
                plan.Blocker = target.DisplayName +
                    " is not a direct download — its database page links to a manual download.";
                return plan;
            }

            var byName = new Dictionary<string, SdkCatalogEntry>();
            if (catalog != null)
            {
                foreach (var candidate in catalog)
                {
                    var key = NormalizeName(candidate.ModuleName);
                    if (key.Length > 0 && byName.ContainsKey(key) == false)
                    {
                        byName.Add(key, candidate);
                    }
                }
            }

            var visiting = new HashSet<string>();
            var planned = new HashSet<string>();
            PlanEntry(target, byName, installedNames, visiting, planned, plan, 0);

            foreach (var step in plan.Steps)
            {
                if (step.ManagerDependency.Length > 0)
                {
                    plan.ManagerName = step.ManagerDependency;
                    plan.ManagerMinVersion = step.ManagerMinVersion;
                    if (sdkInstalled == false)
                    {
                        plan.NeedsManager = true;
                    }

                    break;
                }
            }

            if (sdkInstalled == false && plan.NeedsManager == false)
            {
                plan.NeedsManager = true;
                plan.ManagerName = target.Db == "willow1"
                    ? "willow1_mod_manager"
                    : "willow2_mod_manager";
            }

            return plan;
        }

        private static void PlanEntry(
            SdkCatalogEntry entry, Dictionary<string, SdkCatalogEntry> byName,
            HashSet<string> installedNames, HashSet<string> visiting,
            HashSet<string> planned, SdkInstallPlan plan, int depth)
        {
            var key = NormalizeName(entry.ModuleName);
            if (planned.Contains(key) == true)
            {
                return;
            }

            if (visiting.Contains(key) == true)
            {
                plan.Notes.Add(entry.DisplayName +
                    " depends on itself through a loop — the loop was skipped.");
                return;
            }

            if (depth > 8)
            {
                plan.Notes.Add("the dependency chain under " + entry.DisplayName +
                    " runs too deep — deeper parts were skipped.");
                return;
            }

            visiting.Add(key);
            foreach (var dep in entry.Dependencies)
            {
                if (installedNames != null && installedNames.Contains(dep) == true)
                {
                    continue;
                }

                SdkCatalogEntry depEntry;
                if (byName.TryGetValue(dep, out depEntry) == true)
                {
                    if (ClassifyDownload(depEntry.DownloadUrl) == SdkDownloadKind.ManualPage)
                    {
                        plan.Notes.Add(entry.DisplayName + " needs " + depEntry.DisplayName +
                            ", which is a manual download — install it by hand first.");
                        continue;
                    }

                    PlanEntry(depEntry, byName, installedNames, visiting, planned, plan, depth + 1);
                }
                else
                {
                    plan.Notes.Add(entry.DisplayName + " lists a dependency (" + dep +
                        ") that is not in the mod database — the mod may not load without it.");
                }
            }

            visiting.Remove(key);
            planned.Add(key);
            plan.Steps.Add(entry);
        }

        // ------------------------------------------------------------
        // Fetch + cache
        // ------------------------------------------------------------

        internal static string CachePath
        {
            get { return Path.Combine(AppPaths.AppDataFolder, "sdk-catalog-cache.json"); }
        }

        internal static List<SdkCatalogEntry> CachedEntries
        {
            get
            {
                lock (_Gate)
                {
                    return _Entries;
                }
            }
        }

        internal static DateTime FetchedUtc
        {
            get
            {
                lock (_Gate)
                {
                    return _FetchedUtc;
                }
            }
        }

        // Loads the on-disk cache into memory. Returns false when no
        // usable cache exists.
        internal static bool LoadCache()
        {
            try
            {
                if (File.Exists(CachePath) == false)
                {
                    return false;
                }

                var entries = ParseCache(File.ReadAllText(CachePath), out var fetched);
                if (entries == null || entries.Count == 0)
                {
                    return false;
                }

                lock (_Gate)
                {
                    _Entries = entries;
                    _FetchedUtc = fetched;
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        internal static List<SdkCatalogEntry> ParseCache(string json, out DateTime fetchedUtc)
        {
            fetchedUtc = DateTime.MinValue;
            var entries = new List<SdkCatalogEntry>();
            JsonValue root;
            try
            {
                root = JsonParser.Parse(json ?? "");
            }
            catch
            {
                return entries;
            }

            var obj = root as JsonObject;
            if (obj == null)
            {
                return entries;
            }

            JsonValue fetchedValue;
            if (obj.TryGetValue("fetchedUtc", out fetchedValue) == true)
            {
                var text = (fetchedValue as JsonString)?.Value ?? "";
                DateTime parsed;
                if (DateTime.TryParse(text, CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind, out parsed) == true)
                {
                    fetchedUtc = parsed;
                }
            }

            JsonValue listValue;
            if (obj.TryGetValue("entries", out listValue) == false)
            {
                return entries;
            }

            var list = listValue as JsonArray;
            if (list == null)
            {
                return entries;
            }

            foreach (var item in list.Items)
            {
                var e = item as JsonObject;
                if (e == null)
                {
                    continue;
                }

                var entry = new SdkCatalogEntry
                {
                    Db = JsonText(e, "db"),
                    EntryFile = JsonText(e, "entryFile"),
                    ModuleName = JsonText(e, "moduleName"),
                    DisplayName = JsonText(e, "displayName"),
                    Author = JsonText(e, "author"),
                    Description = JsonText(e, "description"),
                    Version = JsonText(e, "version"),
                    DownloadUrl = JsonText(e, "downloadUrl"),
                    SourceUrl = JsonText(e, "sourceUrl"),
                    LicenseName = JsonText(e, "licenseName"),
                    ModType = JsonText(e, "modType"),
                    IsLegacy = JsonBool(e, "isLegacy"),
                    AutoEnable = JsonBool(e, "autoEnable"),
                    UsesNativeModules = JsonBool(e, "usesNativeModules"),
                    ManagerDependency = JsonText(e, "managerDependency"),
                    ManagerMinVersion = JsonText(e, "managerMinVersion"),
                };
                entry.SupportedGames = JsonTextList(e, "supportedGames");
                entry.Categories = JsonTextList(e, "categories");
                entry.Dependencies = JsonTextList(e, "dependencies");
                entries.Add(entry);
            }

            return MergeDuplicateEntries(entries);
        }

        internal static string BuildCacheJson(List<SdkCatalogEntry> entries, DateTime fetchedUtc)
        {
            var root = new JsonObject();
            root.Add("fetchedUtc", new JsonString(fetchedUtc.ToString("o", CultureInfo.InvariantCulture)));
            var list = new JsonArray();
            foreach (var entry in entries)
            {
                var e = new JsonObject();
                e.Add("db", new JsonString(entry.Db));
                e.Add("entryFile", new JsonString(entry.EntryFile));
                e.Add("moduleName", new JsonString(entry.ModuleName));
                e.Add("displayName", new JsonString(entry.DisplayName));
                e.Add("author", new JsonString(entry.Author));
                e.Add("description", new JsonString(entry.Description));
                e.Add("version", new JsonString(entry.Version));
                e.Add("downloadUrl", new JsonString(entry.DownloadUrl));
                e.Add("sourceUrl", new JsonString(entry.SourceUrl));
                e.Add("licenseName", new JsonString(entry.LicenseName));
                e.Add("modType", new JsonString(entry.ModType));
                e.Add("isLegacy", new JsonBool(entry.IsLegacy));
                e.Add("autoEnable", new JsonBool(entry.AutoEnable));
                e.Add("usesNativeModules", new JsonBool(entry.UsesNativeModules));
                e.Add("managerDependency", new JsonString(entry.ManagerDependency));
                e.Add("managerMinVersion", new JsonString(entry.ManagerMinVersion));
                e.Add("supportedGames", TextArray(entry.SupportedGames));
                e.Add("categories", TextArray(entry.Categories));
                e.Add("dependencies", TextArray(entry.Dependencies));
                list.Add(e);
            }

            root.Add("entries", list);
            return JsonWriter.Write(root) + "\n";
        }

        private static JsonArray TextArray(List<string> values)
        {
            var array = new JsonArray();
            foreach (var value in values)
            {
                array.Add(new JsonString(value ?? ""));
            }

            return array;
        }

        private static string JsonText(JsonObject obj, string name)
        {
            JsonValue value;
            return obj.TryGetValue(name, out value) == true
                ? ((value as JsonString)?.Value ?? "")
                : "";
        }

        private static bool JsonBool(JsonObject obj, string name)
        {
            JsonValue value;
            return obj.TryGetValue(name, out value) == true &&
                   value is JsonBool && ((JsonBool)value).Value == true;
        }

        private static List<string> JsonTextList(JsonObject obj, string name)
        {
            var result = new List<string>();
            JsonValue value;
            if (obj.TryGetValue(name, out value) == false)
            {
                return result;
            }

            var array = value as JsonArray;
            if (array == null)
            {
                return result;
            }

            foreach (var item in array.Items)
            {
                result.Add((item as JsonString)?.Value ?? "");
            }

            return result;
        }

        // One tarball of the whole database repo: a single
        // request instead of ~312 (the per-file route
        // timed out under proxy throttling in testing,
        // Dec 6, 2026). The trees+raw route stays as the
        // fallback.
        internal const string TarballUrl =
            "https://codeload.github.com/bl-sdk/bl-sdk.github.io/tar.gz/refs/heads/master";

        // Reads the database entry files out of the repo
        // tarball: keys are "willow1|<stem>" /
        // "willow2|<stem>", values the Markdown text.
        // Handles ustar prefix fields, GNU long names and
        // pax path records — the three ways a long path
        // can arrive.
        internal static List<KeyValuePair<string, string>> ParseTarballEntries(
            byte[] gzipBytes)
        {
            // Streamed: the repo tarball carries ~50 MB of
            // site assets we never want in memory — only
            // the small entry Markdown files are kept,
            // everything else is skipped by size.
            var result = new List<KeyValuePair<string, string>>();
            using (var input = new MemoryStream(gzipBytes))
            using (var gzip = new System.IO.Compression.GZipStream(
                input, System.IO.Compression.CompressionMode.Decompress))
            {
                var header = new byte[512];
                string longName = null;
                string paxPath = null;
                long totalRead = 0;
                while (ReadExact(gzip, header, 512) == true)
                {
                    totalRead += 512;
                    if (totalRead > 512L * 1024 * 1024)
                    {
                        throw new InvalidDataException(
                            "the database archive is larger than expected");
                    }

                    var name = ReadTarString(header, 0, 100);
                    if (name.Length == 0)
                    {
                        break;
                    }

                    var size = ReadTarOctal(header, 124, 12);
                    var type = (char)header[156];
                    var prefix = ReadTarString(header, 345, 155);
                    if (prefix.Length > 0)
                    {
                        name = prefix + "/" + name;
                    }

                    if (size < 0)
                    {
                        break;
                    }

                    var padded = (size + 511) / 512 * 512;
                    var path = paxPath ?? longName ?? name;
                    var db = path.IndexOf("/_willow1_mods/", StringComparison.Ordinal) >= 0
                        ? "willow1"
                        : path.IndexOf("/_willow2_mods/", StringComparison.Ordinal) >= 0
                            ? "willow2"
                            : null;
                    var keep = (type == '0' || type == '\0') &&
                        db != null &&
                        path.EndsWith(".md", StringComparison.OrdinalIgnoreCase) == true &&
                        size <= MaxEntryBytes;
                    var wantText = type == 'L' || type == 'x' || keep == true;

                    string text = null;
                    if (wantText == true)
                    {
                        var data = new byte[(int)size];
                        if (size > 0 && ReadExact(gzip, data, (int)size) == false)
                        {
                            break;
                        }

                        text = Encoding.UTF8.GetString(data);
                        SkipExact(gzip, padded - size);
                    }
                    else
                    {
                        SkipExact(gzip, padded);
                    }

                    totalRead += padded;

                    if (type == 'L')
                    {
                        longName = text;
                    }
                    else if (type == 'x')
                    {
                        paxPath = ReadPaxPathText(text);
                    }
                    else if (keep == true)
                    {
                        var fileName = path.Substring(path.LastIndexOf('/') + 1);
                        var stem = fileName.Substring(0, fileName.Length - 3);
                        result.Add(new KeyValuePair<string, string>(
                            db + "|" + stem, text));
                        longName = null;
                        paxPath = null;
                    }
                    else if (type == '0' || type == '\0')
                    {
                        longName = null;
                        paxPath = null;
                    }
                }
            }

            return result;
        }

        private static bool ReadExact(Stream stream, byte[] buffer, int count)
        {
            var offset = 0;
            while (offset < count)
            {
                var read = stream.Read(buffer, offset, count - offset);
                if (read <= 0)
                {
                    return false;
                }

                offset += read;
            }

            return true;
        }

        private static void SkipExact(Stream stream, long count)
        {
            var scratch = new byte[8192];
            while (count > 0)
            {
                var read = stream.Read(
                    scratch, 0, (int)Math.Min(count, scratch.Length));
                if (read <= 0)
                {
                    return;
                }

                count -= read;
            }
        }

        private static string ReadTarString(byte[] data, int start, int length)
        {
            var end = start;
            var limit = Math.Min(data.Length, start + length);
            while (end < limit && data[end] != 0)
            {
                end++;
            }

            return Encoding.UTF8.GetString(data, start, end - start);
        }

        private static long ReadTarOctal(byte[] data, int start, int length)
        {
            long value = 0;
            var limit = Math.Min(data.Length, start + length);
            for (int i = start; i < limit; i++)
            {
                var c = (char)data[i];
                if (c >= '0' && c <= '7')
                {
                    value = value * 8 + (c - '0');
                }
                else if (c == '\0' || c == ' ')
                {
                    if (value > 0)
                    {
                        break;
                    }
                }
                else
                {
                    return -1;
                }
            }

            return value;
        }

        private static string ReadPaxPathText(string text)
        {
            if (text == null)
            {
                return null;
            }
            var marker = " path=";
            var index = text.IndexOf(marker, StringComparison.Ordinal);
            if (index < 0)
            {
                return null;
            }

            var valueStart = index + marker.Length;
            var valueEnd = text.IndexOf('\n', valueStart);
            return valueEnd < 0
                ? text.Substring(valueStart)
                : text.Substring(valueStart, valueEnd - valueStart);
        }

        // Fetches the whole catalog. Runs on a background thread.
        // Returns null + error on hard failure; partial results come
        // back with a note when some entries could not be read.
        internal static List<SdkCatalogEntry> FetchCatalog(out string error, out string note)
        {
            error = null;
            note = null;

            // Route 1: one tarball for every entry file.
            var texts = new List<KeyValuePair<string, string>>();
            string tarballError;
            var tarball = DownloadBytes(TarballUrl, 64 * 1024 * 1024, out tarballError);
            if (tarball != null)
            {
                try
                {
                    texts = ParseTarballEntries(tarball);
                }
                catch
                {
                    texts = new List<KeyValuePair<string, string>>();
                }
            }

            var pairs = new List<KeyValuePair<string, string>>();
            var prefetched = new Dictionary<string, string>();
            if (texts.Count > 0)
            {
                foreach (var item in texts)
                {
                    var split = item.Key.Split('|');
                    pairs.Add(new KeyValuePair<string, string>(split[0], split[1]));
                    prefetched[item.Key] = item.Value;
                }
            }
            else
            {
                // Route 2 (fallback): trees list + one raw
                // fetch per entry.
                var trees = FetchText(TreesUrl, MaxCatalogBytes, out error);
                if (trees == null)
                {
                    return null;
                }

                pairs = ParseTrees(trees);
                if (pairs.Count == 0)
                {
                    error = "the mod database list came back empty.";
                    return null;
                }
            }

            var entries = new List<SdkCatalogEntry>();
            var failures = 0;
            var rateLimited = 0;
            var gate = new object();
            // Four dedicated worker threads drain a shared
            // queue (ThreadPool + semaphore starves: pool
            // threads block waiting for slots). Four, not
            // eight: the tarball route leaves only the
            // pyproject fetches, and a gentler pace keeps
            // proxies and GitHub rate limits calm.
            var queue = new Queue<KeyValuePair<string, string>>(pairs);
            var workers = new List<Thread>();
            for (int w = 0; w < 4; w++)
            {
                var worker = new Thread(() =>
                {
                    while (true)
                    {
                        KeyValuePair<string, string> pair;
                        lock (gate)
                        {
                            if (queue.Count == 0)
                            {
                                return;
                            }

                            pair = queue.Dequeue();
                        }

                        string mdText;
                        prefetched.TryGetValue(pair.Key + "|" + pair.Value, out mdText);
                        var entry = CompleteEntry(pair.Key, pair.Value, mdText, out var entryError);
                        lock (gate)
                        {
                            if (entry != null)
                            {
                                entries.Add(entry);
                            }
                            else
                            {
                                failures++;
                                if (entryError != null && entryError.IndexOf("429") >= 0)
                                {
                                    rateLimited++;
                                }
                            }
                        }
                    }
                });
                worker.IsBackground = true;
                workers.Add(worker);
                worker.Start();
            }

            foreach (var worker in workers)
            {
                worker.Join();
            }

            entries = MergeDuplicateEntries(entries);
            entries.Sort((a, b) => string.Compare(
                a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));
            if (failures > 0)
            {
                note = failures + " of " + pairs.Count + " database entries could not be read" +
                    (rateLimited > 0 ? " (GitHub rate limit)" : "") +
                    " — the list may be missing a few mods. Refresh again in a little while.";
            }

            var fetched = DateTime.UtcNow;
            try
            {
                Directory.CreateDirectory(AppPaths.AppDataFolder);
                File.WriteAllText(CachePath, BuildCacheJson(entries, fetched));
            }
            catch
            {
                // A failed cache write never blocks browsing.
            }

            lock (_Gate)
            {
                _Entries = entries;
                _FetchedUtc = fetched;
            }

            return entries;
        }

        // Builds one entry from its Markdown text (already
        // fetched via the tarball, or fetched here on the
        // fallback route) plus its pyproject when the
        // entry points at one. A timed-out pyproject
        // fetch retries once; a 429 is honored, not
        // retried.
        private static SdkCatalogEntry CompleteEntry(
            string db, string stem, string mdText, out string error)
        {
            error = null;
            var text = mdText;
            if (text == null)
            {
                var folder = db == "willow1" ? "_willow1_mods/" : "_willow2_mods/";
                text = FetchText(RawBase + folder + stem + ".md", MaxEntryBytes, out error);
                if (text == null)
                {
                    return null;
                }
            }

            var entry = ParseEntryMarkdown(text, db, stem, out var pyprojectUrl);
            if (pyprojectUrl.Length > 0)
            {
                var pyproject = FetchText(pyprojectUrl, MaxEntryBytes, out error);
                if (pyproject == null &&
                    error != null &&
                    error.IndexOf("429", StringComparison.Ordinal) < 0)
                {
                    pyproject = FetchText(pyprojectUrl, MaxEntryBytes, out error);
                }

                if (pyproject == null)
                {
                    return null;
                }

                ParsePyproject(pyproject, entry);
            }

            if (entry.DisplayName.Length == 0)
            {
                entry.DisplayName = stem;
            }

            if (entry.ModuleName.Length == 0)
            {
                entry.ModuleName = stem;
            }

            return entry;
        }

        internal static string FetchText(string url, int maxBytes, out string error)
        {
            error = null;
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                var request = (HttpWebRequest)WebRequest.Create(url);
                request.UserAgent = "TJ-Ritzs-Borderlands-Save-Editor";
                request.Accept = "application/vnd.github+json, text/plain, */*";
                request.Timeout = 15000;
                request.ReadWriteTimeout = 15000;
                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    if (response.StatusCode != HttpStatusCode.OK)
                    {
                        error = "HTTP " + (int)response.StatusCode;
                        return null;
                    }

                    using (var stream = response.GetResponseStream())
                    using (var memory = new MemoryStream())
                    {
                        var buffer = new byte[65536];
                        int read;
                        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            memory.Write(buffer, 0, read);
                            if (memory.Length > maxBytes)
                            {
                                error = "the response was larger than expected.";
                                return null;
                            }
                        }

                        return Encoding.UTF8.GetString(memory.ToArray());
                    }
                }
            }
            catch (WebException ex)
            {
                var http = ex.Response as HttpWebResponse;
                error = http != null ? "HTTP " + (int)http.StatusCode : ex.Message;
                return null;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return null;
            }
        }

        internal static byte[] DownloadBytes(string url, int maxBytes, out string error)
        {
            error = null;
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                var request = (HttpWebRequest)WebRequest.Create(url);
                request.UserAgent = "TJ-Ritzs-Borderlands-Save-Editor";
                request.Timeout = 30000;
                request.ReadWriteTimeout = 30000;
                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    if (response.StatusCode != HttpStatusCode.OK)
                    {
                        error = "HTTP " + (int)response.StatusCode;
                        return null;
                    }

                    using (var stream = response.GetResponseStream())
                    using (var memory = new MemoryStream())
                    {
                        var buffer = new byte[65536];
                        int read;
                        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            memory.Write(buffer, 0, read);
                            if (memory.Length > maxBytes)
                            {
                                error = "the download was larger than the " +
                                    (maxBytes / (1024 * 1024)) + " MB safety cap.";
                                return null;
                            }
                        }

                        var bytes = memory.ToArray();
                        if (bytes.Length == 0)
                        {
                            error = "the download came back empty.";
                            return null;
                        }

                        return bytes;
                    }
                }
            }
            catch (WebException ex)
            {
                var http = ex.Response as HttpWebResponse;
                error = http != null ? "HTTP " + (int)http.StatusCode : ex.Message;
                return null;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return null;
            }
        }

        // ------------------------------------------------------------
        // YAML / TOML subset parsing
        // ------------------------------------------------------------

        private static string ExtractFrontMatter(string text)
        {
            var lines = SplitLines(text);
            if (lines.Count == 0 || lines[0].Trim() != "---")
            {
                return null;
            }

            var builder = new StringBuilder();
            for (int i = 1; i < lines.Count; i++)
            {
                if (lines[i].Trim() == "---")
                {
                    return builder.ToString();
                }

                builder.AppendLine(lines[i]);
            }

            return null;
        }

        private static string ExtractBody(string text)
        {
            var lines = SplitLines(text);
            if (lines.Count == 0 || lines[0].Trim() != "---")
            {
                return text;
            }

            for (int i = 1; i < lines.Count; i++)
            {
                if (lines[i].Trim() == "---")
                {
                    return string.Join("\n", lines.GetRange(i + 1, lines.Count - i - 1).ToArray());
                }
            }

            return "";
        }

        private static List<string> SplitLines(string text)
        {
            var lines = new List<string>();
            foreach (var line in (text ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                lines.Add(line);
            }

            return lines;
        }

        // Flat key -> value map; nested maps flatten as "parent.child";
        // dash lists flatten as comma-joined values.
        private static Dictionary<string, string> ParseYamlSubset(string front)
        {
            var fields = new Dictionary<string, string>();
            var lines = SplitLines(front);
            string parent = null;
            string listKey = null;
            var listItems = new List<string>();
            Action flushList = () =>
            {
                if (listKey != null)
                {
                    fields[listKey] = string.Join(",", listItems.ToArray());
                    listKey = null;
                    listItems.Clear();
                }
            };

            foreach (var raw in lines)
            {
                if (raw.Trim().Length == 0)
                {
                    continue;
                }

                var indent = raw.Length - raw.TrimStart().Length;
                var line = raw.Trim();
                if (line.StartsWith("- ") == true || line == "-")
                {
                    if (listKey != null)
                    {
                        listItems.Add(Unquote(line.Substring(1).Trim()));
                    }

                    continue;
                }

                flushList();
                var colon = line.IndexOf(':');
                if (colon <= 0)
                {
                    continue;
                }

                var key = line.Substring(0, colon).Trim();
                var value = line.Substring(colon + 1).Trim();
                if (indent > 0 && parent != null)
                {
                    fields[parent + "." + key] = Unquote(value);
                    continue;
                }

                parent = null;
                if (value.Length == 0)
                {
                    // Either a nested map or a dash list follows.
                    parent = key;
                    listKey = key;
                    continue;
                }

                if (value.StartsWith("[") == true)
                {
                    fields[key] = value;
                    continue;
                }

                fields[key] = Unquote(value);
            }

            flushList();
            return fields;
        }

        private static List<string> ParseYamlList(string value)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(value) == true)
            {
                return result;
            }

            var trimmed = value.Trim();
            if (trimmed.StartsWith("[") == true && trimmed.EndsWith("]") == true)
            {
                trimmed = trimmed.Substring(1, trimmed.Length - 2);
            }

            foreach (var part in trimmed.Split(','))
            {
                var item = Unquote(part.Trim());
                if (item.Length > 0)
                {
                    result.Add(item);
                }
            }

            return result;
        }

        private static string Unquote(string value)
        {
            if (value == null)
            {
                return "";
            }

            var trimmed = value.Trim();
            if (trimmed.Length >= 2 &&
                ((trimmed[0] == '\'' && trimmed[trimmed.Length - 1] == '\'') ||
                 (trimmed[0] == '"' && trimmed[trimmed.Length - 1] == '"')))
            {
                return trimmed.Substring(1, trimmed.Length - 2);
            }

            return trimmed;
        }

        private static string FirstParagraph(string text)
        {
            if (string.IsNullOrEmpty(text) == true)
            {
                return "";
            }

            var cleaned = text.Trim();
            var cut = cleaned.IndexOf("\n\n");
            if (cut > 0)
            {
                cleaned = cleaned.Substring(0, cut);
            }

            cleaned = Regex.Replace(cleaned, "\\s+", " ").Trim();
            cleaned = cleaned.Replace("\\[", "[").Replace("\\]", "]");
            if (cleaned.Length > 400)
            {
                cleaned = cleaned.Substring(0, 400).TrimEnd() + "…";
            }

            return cleaned;
        }

        private static string ExtractTomlSection(string text, string section)
        {
            var header = "[" + section + "]";
            var start = text.IndexOf(header, StringComparison.Ordinal);
            if (start < 0)
            {
                return "";
            }

            start += header.Length;
            var next = text.IndexOf("\n[", start, StringComparison.Ordinal);
            return next < 0 ? text.Substring(start) : text.Substring(start, next - start);
        }

        private static string TomlString(string section, string key)
        {
            if (section.Length == 0)
            {
                return "";
            }

            var triple = Regex.Match(section,
                "(?m)^" + Regex.Escape(key) + "\\s*=\\s*\"\"\"([\\s\\S]*?)\"\"\"");
            if (triple.Success == true)
            {
                return triple.Groups[1].Value.Trim();
            }

            var match = Regex.Match(section,
                "(?m)^" + Regex.Escape(key) + "\\s*=\\s*\"([^\"]*)\"");
            if (match.Success == true)
            {
                return match.Groups[1].Value;
            }

            match = Regex.Match(section,
                "(?m)^" + Regex.Escape(key) + "\\s*=\\s*'([^']*)'");
            return match.Success == true ? match.Groups[1].Value : "";
        }

        private static bool TomlBool(string section, string key)
        {
            if (section.Length == 0)
            {
                return false;
            }

            var match = Regex.Match(section,
                "(?m)^" + Regex.Escape(key) + "\\s*=\\s*(true|false)");
            return match.Success == true && match.Groups[1].Value == "true";
        }

        private static List<string> TomlStringArray(string section, string key)
        {
            var result = new List<string>();
            if (section.Length == 0)
            {
                return result;
            }

            var match = Regex.Match(section,
                "(?m)^" + Regex.Escape(key) + "\\s*=\\s*\\[([\\s\\S]*?)\\]");
            if (match.Success == false)
            {
                return result;
            }

            foreach (Match item in Regex.Matches(match.Groups[1].Value, "\"([^\"]*)\"|'([^']*)'"))
            {
                var value = item.Groups[1].Success == true ? item.Groups[1].Value : item.Groups[2].Value;
                if (value.Length > 0)
                {
                    result.Add(value);
                }
            }

            return result;
        }

        // Reads authors from the full pyproject text: the
        // inline authors = [{name = ...}] form inside
        // [project] AND the [[project.authors]] table form
        // (ExtractTomlSection stops at the subsection, so a
        // section-only read never sees table authors — the
        // census found most modern mods authorless for
        // exactly this reason).
        private static string TomlAuthor(string text)
        {
            if (text.Length == 0)
            {
                return "";
            }

            var authorNames = new List<string>();

            foreach (Match table in Regex.Matches(text,
                "\\[\\[project\\.authors\\]\\]([\\s\\S]*?)(?=\\n\\[|$)"))
            {
                var name = TomlString(table.Groups[1].Value, "name");
                if (name.Length > 0 && authorNames.Contains(name) == false)
                {
                    authorNames.Add(name);
                }
            }

            if (authorNames.Count > 0)
            {
                return string.Join(", ", authorNames.ToArray());
            }

            var project = ExtractTomlSection(text, "project");
            var authorsAt = project.IndexOf("authors", StringComparison.Ordinal);
            if (authorsAt < 0)
            {
                return "";
            }

            var tail = project.Substring(authorsAt);
            foreach (Match match in Regex.Matches(tail, "name\\s*=\\s*\"([^\"]*)\""))
            {
                if (authorNames.Contains(match.Groups[1].Value) == false)
                {
                    authorNames.Add(match.Groups[1].Value);
                }
            }

            return string.Join(", ", authorNames.ToArray());
        }

        private static string TomlInlineName(string section, string key)
        {
            if (section.Length == 0)
            {
                return "";
            }

            var match = Regex.Match(section,
                "(?m)^" + Regex.Escape(key) + "\\s*=\\s*\\{[^}]*name\\s*=\\s*\"([^\"]*)\"");
            return match.Success == true ? match.Groups[1].Value : "";
        }
    }
}
