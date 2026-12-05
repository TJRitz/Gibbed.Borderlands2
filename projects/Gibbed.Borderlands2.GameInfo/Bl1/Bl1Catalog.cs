// Borderlands 1 mission / challenge / skill-tree catalogs
// (TJRitz fork, 1.4.0 BL1 unification).
//
// Loads the embedded catalog tables extracted from the game
// data (226 quests with givers, summaries and objective texts;
// 30 challenge groups with level thresholds; 4 characters'
// skill trees in in-game layout). Objective targets are the
// in-game completion counts (1 = a plain yes/no objective);
// every count above 1 was verified against the Borderlands
// wiki / walkthroughs on 2026-12-05. Four Knoxx roadkill
// quests exist in the data but were cut before release; they
// are flagged Cut so the UI can say so honestly.

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Newtonsoft.Json.Linq;

namespace Gibbed.Borderlands2.GameInfo.Bl1
{
    public sealed class Bl1QuestObjectiveInfo
    {
        public string Text { get; set; }
        public int Target { get; set; }
    }

    public sealed class Bl1QuestInfo
    {
        public string Asset { get; set; }
        public string Name { get; set; }
        public string Group { get; set; }
        public string Giver { get; set; }
        public string Summary { get; set; }
        public string Description { get; set; }
        public string TurnIn { get; set; }
        public bool Cut { get; set; }
        public List<Bl1QuestObjectiveInfo> Objectives { get; set; }
    }

    public sealed class Bl1ChallengeLevelInfo
    {
        public string Label { get; set; }
        public int Threshold { get; set; }
    }

    public sealed class Bl1ChallengeInfo
    {
        // Numeric id as stored in the save's challenge records;
        // -1 for the "12 Days of Pandora" composite, which has no
        // record id of its own (its twelve sub-counts ride other
        // challenges).
        public int Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public List<Bl1ChallengeLevelInfo> Levels { get; set; }

        // Highest level reached at this value (null = none yet).
        public Bl1ChallengeLevelInfo LevelReached(int value)
        {
            Bl1ChallengeLevelInfo reached = null;
            foreach (var level in this.Levels)
            {
                if (value >= level.Threshold)
                {
                    reached = level;
                }
            }

            return reached;
        }

        // Next level above this value (null = maxed).
        public Bl1ChallengeLevelInfo NextLevel(int value)
        {
            foreach (var level in this.Levels)
            {
                if (value < level.Threshold)
                {
                    return level;
                }
            }

            return null;
        }
    }

    public sealed class Bl1SkillInfo
    {
        public string Name { get; set; }
        public string Asset { get; set; }
        public string Description { get; set; }
        public int MaxPoints { get; set; }
    }

    public sealed class Bl1SkillTierInfo
    {
        public int Tier { get; set; }
        public int RequiredPointsInTree { get; set; }
        public List<Bl1SkillInfo> Skills { get; set; }
    }

    public sealed class Bl1SkillTreeInfo
    {
        public string Name { get; set; }
        public List<Bl1SkillTierInfo> Tiers { get; set; }
    }

    public sealed class Bl1CharacterSkillsInfo
    {
        public string CharacterName { get; set; }
        public Bl1SkillInfo ActionSkill { get; set; }
        public List<Bl1SkillTreeInfo> Trees { get; set; }
        // The four elemental action-skill artifacts (Acid Wing
        // and friends). Saves may carry them as skill entries
        // whose level is the artifact level.
        public List<Bl1SkillInfo> ElementalArtifacts { get; set; }
    }

    public static class Bl1Catalog
    {
        private static readonly object _Lock = new object();
        private static List<Bl1QuestInfo> _Quests;
        private static Dictionary<string, Bl1QuestInfo> _QuestByAsset;
        private static List<Bl1ChallengeInfo> _Challenges;
        private static Dictionary<int, Bl1ChallengeInfo> _ChallengeById;
        private static List<Bl1CharacterSkillsInfo> _Characters;

        public static List<Bl1QuestInfo> Quests
        {
            get
            {
                EnsureLoaded();
                return _Quests;
            }
        }

        public static List<Bl1ChallengeInfo> Challenges
        {
            get
            {
                EnsureLoaded();
                return _Challenges;
            }
        }

        public static List<Bl1CharacterSkillsInfo> Characters
        {
            get
            {
                EnsureLoaded();
                return _Characters;
            }
        }

        public static Bl1QuestInfo QuestByAsset(string asset)
        {
            EnsureLoaded();
            if (asset == null)
            {
                return null;
            }

            Bl1QuestInfo info;
            return _QuestByAsset.TryGetValue(asset, out info) == true ? info : null;
        }

        public static Bl1ChallengeInfo ChallengeById(int id)
        {
            EnsureLoaded();
            Bl1ChallengeInfo info;
            return _ChallengeById.TryGetValue(id, out info) == true ? info : null;
        }

        // Skill trees for a save's player class path (matching is
        // case-insensitive, like Bl1Data.PlayerClasses). Null for
        // an unknown class.
        public static Bl1CharacterSkillsInfo SkillsForClass(string classPath)
        {
            EnsureLoaded();
            if (classPath == null)
            {
                return null;
            }

            foreach (var character in _Characters)
            {
                if (classPath.IndexOf(character.CharacterName, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return character;
                }
            }

            return null;
        }

        private static void EnsureLoaded()
        {
            if (_Quests != null)
            {
                return;
            }

            lock (_Lock)
            {
                if (_Quests != null)
                {
                    return;
                }

                _Quests = LoadQuests();
                _QuestByAsset = new Dictionary<string, Bl1QuestInfo>(StringComparer.OrdinalIgnoreCase);
                foreach (var quest in _Quests)
                {
                    if (_QuestByAsset.ContainsKey(quest.Asset) == false)
                    {
                        _QuestByAsset.Add(quest.Asset, quest);
                    }
                }

                _Challenges = LoadChallenges();
                _ChallengeById = new Dictionary<int, Bl1ChallengeInfo>();
                foreach (var challenge in _Challenges)
                {
                    if (challenge.Id >= 0 && _ChallengeById.ContainsKey(challenge.Id) == false)
                    {
                        _ChallengeById.Add(challenge.Id, challenge);
                    }
                }

                _Characters = LoadCharacters();
            }
        }

        private static JToken LoadResource(string name)
        {
            var resource = "Gibbed.Borderlands2.GameInfo.Resources.Bl1." + name + ".json";
            var assembly = Assembly.GetExecutingAssembly();
            using (var stream = assembly.GetManifestResourceStream(resource))
            {
                if (stream == null)
                {
                    return null;
                }

                using (var reader = new StreamReader(stream))
                {
                    return JToken.Parse(reader.ReadToEnd());
                }
            }
        }

        private static List<Bl1QuestInfo> LoadQuests()
        {
            var list = new List<Bl1QuestInfo>();
            var root = LoadResource("quests") as JArray;
            if (root == null)
            {
                return list;
            }

            foreach (var token in root)
            {
                var obj = token as JObject;
                if (obj == null)
                {
                    continue;
                }

                var quest = new Bl1QuestInfo
                {
                    Asset = (string)obj["asset"],
                    Name = (string)obj["name"],
                    Group = (string)obj["group"],
                    Giver = (string)obj["giver"],
                    Summary = (string)obj["summary"],
                    Description = (string)obj["description"],
                    TurnIn = (string)obj["turnIn"],
                    Cut = (bool?)obj["cut"] == true,
                    Objectives = new List<Bl1QuestObjectiveInfo>(),
                };
                var objectives = obj["objectives"] as JArray;
                if (objectives != null)
                {
                    foreach (var objectiveToken in objectives)
                    {
                        var objective = objectiveToken as JObject;
                        if (objective == null)
                        {
                            continue;
                        }

                        quest.Objectives.Add(new Bl1QuestObjectiveInfo
                        {
                            Text = (string)objective["text"],
                            Target = (int?)objective["target"] ?? 1,
                        });
                    }
                }

                if (string.IsNullOrEmpty(quest.Asset) == false)
                {
                    list.Add(quest);
                }
            }

            return list;
        }

        private static List<Bl1ChallengeInfo> LoadChallenges()
        {
            var list = new List<Bl1ChallengeInfo>();
            var root = LoadResource("challenges") as JArray;
            if (root == null)
            {
                return list;
            }

            foreach (var token in root)
            {
                var obj = token as JObject;
                if (obj == null)
                {
                    continue;
                }

                int id;
                if (int.TryParse((string)obj["id"], out id) == false)
                {
                    id = -1;
                }

                var challenge = new Bl1ChallengeInfo
                {
                    Id = id,
                    Name = (string)obj["group"],
                    Description = (string)obj["description"],
                    Levels = new List<Bl1ChallengeLevelInfo>(),
                };
                var levels = obj["levels"] as JArray;
                if (levels != null)
                {
                    foreach (var levelToken in levels)
                    {
                        var level = levelToken as JObject;
                        if (level == null)
                        {
                            continue;
                        }

                        challenge.Levels.Add(new Bl1ChallengeLevelInfo
                        {
                            Label = (string)level["label"],
                            Threshold = (int?)level["threshold"] ?? 0,
                        });
                    }
                }

                list.Add(challenge);
            }

            return list;
        }

        private static Bl1SkillInfo ReadSkill(JObject obj)
        {
            if (obj == null)
            {
                return null;
            }

            return new Bl1SkillInfo
            {
                Name = (string)obj["name"],
                Asset = (string)obj["asset"],
                Description = (string)obj["description"],
                MaxPoints = (int?)obj["maxPoints"] ?? 5,
            };
        }

        private static List<Bl1CharacterSkillsInfo> LoadCharacters()
        {
            var list = new List<Bl1CharacterSkillsInfo>();
            var root = LoadResource("skill-trees") as JObject;
            if (root == null)
            {
                return list;
            }

            foreach (var property in root.Properties())
            {
                var obj = property.Value as JObject;
                if (obj == null)
                {
                    continue;
                }

                var character = new Bl1CharacterSkillsInfo
                {
                    CharacterName = property.Name,
                    ActionSkill = ReadSkill(obj["actionSkill"] as JObject),
                    Trees = new List<Bl1SkillTreeInfo>(),
                    ElementalArtifacts = new List<Bl1SkillInfo>(),
                };
                var trees = obj["trees"] as JArray;
                if (trees != null)
                {
                    foreach (var treeToken in trees)
                    {
                        var treeObj = treeToken as JObject;
                        if (treeObj == null)
                        {
                            continue;
                        }

                        var tree = new Bl1SkillTreeInfo
                        {
                            Name = (string)treeObj["name"],
                            Tiers = new List<Bl1SkillTierInfo>(),
                        };
                        var tiers = treeObj["tiers"] as JArray;
                        if (tiers != null)
                        {
                            foreach (var tierToken in tiers)
                            {
                                var tierObj = tierToken as JObject;
                                if (tierObj == null)
                                {
                                    continue;
                                }

                                var tier = new Bl1SkillTierInfo
                                {
                                    Tier = (int?)tierObj["tier"] ?? 0,
                                    RequiredPointsInTree = (int?)tierObj["requiredPointsInTree"] ?? 0,
                                    Skills = new List<Bl1SkillInfo>(),
                                };
                                var skills = tierObj["skills"] as JArray;
                                if (skills != null)
                                {
                                    foreach (var skillToken in skills)
                                    {
                                        var skill = ReadSkill(skillToken as JObject);
                                        if (skill != null)
                                        {
                                            tier.Skills.Add(skill);
                                        }
                                    }
                                }

                                tree.Tiers.Add(tier);
                            }
                        }

                        character.Trees.Add(tree);
                    }
                }

                var artifacts = obj["elementalArtifacts"] as JArray;
                if (artifacts != null)
                {
                    foreach (var artifactToken in artifacts)
                    {
                        var artifact = ReadSkill(artifactToken as JObject);
                        if (artifact != null)
                        {
                            // Artifact levels run 1-6 in game; the
                            // data table carries no maxPoints.
                            artifact.MaxPoints = 6;
                            character.ElementalArtifacts.Add(artifact);
                        }
                    }
                }

                list.Add(character);
            }

            return list;
        }
    }
}
