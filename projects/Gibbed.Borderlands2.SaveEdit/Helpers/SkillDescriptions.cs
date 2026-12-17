// Skill descriptions (added 2026-12-04, TJRitz fork): what each
// skill does, in plain words, with its per-rank effect — the
// same information the game's skill screen shows. Data lives in
// GameInfo's embedded SkillDescriptions.json (BL2 + TPS, keyed
// by skill code, numbers verified against the game data). A
// skill with no entry simply shows no description; nothing is
// guessed.

using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal sealed class SkillDescription
    {
        public string Name;
        public string Description;
        public string PerRank;
    }

    internal static class SkillDescriptions
    {
        private static bool _Loaded;
        private static readonly Dictionary<string, SkillDescription> _ByCode =
            new Dictionary<string, SkillDescription>(StringComparer.Ordinal);

        public static SkillDescription For(string code)
        {
            EnsureLoaded();
            SkillDescription description;
            return code != null && _ByCode.TryGetValue(code, out description) == true
                ? description
                : null;
        }

        private static void EnsureLoaded()
        {
            if (_Loaded == true)
            {
                return;
            }

            _Loaded = true;
            try
            {
                var assembly = typeof(Gibbed.Borderlands2.GameInfo.GameInfoSet).Assembly;
                using (var stream = assembly.GetManifestResourceStream(
                    "Gibbed.Borderlands2.GameInfo.Resources.SkillDescriptions.json"))
                {
                    if (stream == null)
                    {
                        return;
                    }

                    string text;
                    using (var reader = new StreamReader(stream))
                    {
                        text = reader.ReadToEnd();
                    }

                    var root = TjJson.Parse(text) as JObject;
                    if (root == null)
                    {
                        return;
                    }

                    foreach (var member in root.Properties())
                    {
                        var obj = member.Value as JObject;
                        if (obj == null)
                        {
                            continue;
                        }

                        _ByCode[member.Name] = new SkillDescription()
                        {
                            Name = GetString(obj, "name"),
                            Description = GetString(obj, "description"),
                            PerRank = GetString(obj, "perRank"),
                        };
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Log("SkillDescriptions.json failed to load", ex);
            }
        }

        private static string GetString(JObject obj, string key)
        {
            JToken value;
            if (obj.TryGetValue(key, out value) == false)
            {
                return null;
            }

            var str = value.JsonStringOrNull();
            return str == null ? null : str;
        }
    }
}
