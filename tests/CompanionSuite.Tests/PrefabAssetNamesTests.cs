using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace CompanionSuite.Tests
{
    /// <summary>
    /// Gauntlet silently draws nothing for a sprite or brush name it does not know (a wrong name such as
    /// <c>BlankWhiteSquare9</c> instead of <c>BlankWhiteSquare_9</c> gives no error, just an invisible widget).
    /// This checks every literal <c>*Sprite</c> / <c>*Brush</c> attribute of GUI/Prefabs/*.xml against the names the
    /// installed game defines (Modules/*/GUI/*SpriteData.xml and Modules/*/GUI/Brushes/*.xml) plus the mod's own
    /// brushes. Needs a game install; without one the game-dependent tests are reported as skipped.
    /// </summary>
    public class PrefabAssetNamesTests
    {
        /// <summary>Skips visibly (xUnit 2.x has no runtime skip) when no Bannerlord install is found.</summary>
        public sealed class NeedsGameFactAttribute : FactAttribute
        {
            public NeedsGameFactAttribute()
            {
                if (GameModules() == null)
                {
                    Skip = "No Bannerlord install found (set BANNERLORD_PATH or install to a known Steam path): "
                           + "prefab sprite/brush names cannot be verified.";
                }
            }
        }

        private static readonly string[] KnownGamePaths =
        {
            @"C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord",
            @"D:\SteamLibrary\steamapps\common\Mount & Blade II Bannerlord",
            @"E:\SteamLibrary\steamapps\common\Mount & Blade II Bannerlord",
            @"F:\SteamLibrary\steamapps\common\Mount & Blade II Bannerlord",
        };

        // Same candidates as src/Directory.Build.props, with BANNERLORD_PATH taking precedence.
        private static string GameModules()
        {
            var candidates = new List<string>();
            string env = Environment.GetEnvironmentVariable("BANNERLORD_PATH");
            if (!string.IsNullOrWhiteSpace(env))
            {
                candidates.Add(env);
            }

            candidates.AddRange(KnownGamePaths);
            foreach (string c in candidates)
            {
                string modules = Path.Combine(c, "Modules");
                if (Directory.Exists(Path.Combine(modules, "Native", "GUI")))
                {
                    return modules;
                }
            }

            return null;
        }

        private static string RepoRoot()
        {
            string dir = AppContext.BaseDirectory;
            while (!string.IsNullOrEmpty(dir))
            {
                if (File.Exists(Path.Combine(dir, "src", "CompanionSuite.csproj")))
                {
                    return dir;
                }

                dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            }

            Assert.Fail("Repo root (the folder holding src/CompanionSuite.csproj) not found above " + AppContext.BaseDirectory);
            return null;
        }

        private sealed class Names
        {
            public HashSet<string> Sprites = new HashSet<string>(StringComparer.Ordinal);
            public HashSet<string> Brushes = new HashSet<string>(StringComparer.Ordinal);
        }

        private static Names _names;

        private static Names LoadNames()
        {
            if (_names != null)
            {
                return _names;
            }

            var names = new Names();
            string modules = GameModules();
            Assert.NotNull(modules);

            foreach (string module in Directory.GetDirectories(modules))
            {
                string gui = Path.Combine(module, "GUI");
                if (!Directory.Exists(gui))
                {
                    continue;
                }

                // <SpriteData><SpritePartData>/<SpritePart><Name>x</Name>. Also categories: harmless extras.
                foreach (string f in Directory.GetFiles(gui, "*SpriteData.xml", SearchOption.TopDirectoryOnly))
                {
                    foreach (XElement n in XDocument.Load(f).Descendants("Name"))
                    {
                        names.Sprites.Add(n.Value.Trim());
                    }
                }

                string brushes = Path.Combine(gui, "Brushes");
                if (Directory.Exists(brushes))
                {
                    AddBrushes(names, Directory.GetFiles(brushes, "*.xml", SearchOption.AllDirectories));
                }
            }

            // Brushes the mod defines itself.
            string own = Path.Combine(RepoRoot(), "GUI", "Brushes");
            if (Directory.Exists(own))
            {
                AddBrushes(names, Directory.GetFiles(own, "*.xml", SearchOption.AllDirectories));
            }

            Assert.True(names.Sprites.Count > 1000 && names.Brushes.Count > 100,
                "Game asset index looks wrong: " + names.Sprites.Count + " sprites, " + names.Brushes.Count + " brushes.");
            _names = names;
            return names;
        }

        private static void AddBrushes(Names names, IEnumerable<string> files)
        {
            foreach (string f in files)
            {
                foreach (XElement b in XDocument.Load(f).Descendants("Brush"))
                {
                    string name = (string)b.Attribute("Name");
                    if (!string.IsNullOrEmpty(name))
                    {
                        names.Brushes.Add(name);
                    }
                }
            }
        }

        // Attributes that carry a literal sprite name (Sprite, HoveredSprite, ScrollbarHandleSprite, ...) or a brush
        // name (Brush, BrushName, ...). BrushLayer/BrushValueType etc. do not end this way and are ignored.
        private static bool IsSpriteAttr(string a) => a.EndsWith("Sprite", StringComparison.Ordinal);

        private static bool IsBrushAttr(string a) => a.EndsWith("Brush", StringComparison.Ordinal) || a == "BrushName";

        // Bindings (@Prop), constants (*Name), templates ({...}/$...) and empty values are not literal names.
        private static bool IsLiteral(string v) =>
            !string.IsNullOrWhiteSpace(v) && v[0] != '@' && v[0] != '*' && v[0] != '$' && !v.Contains("{");

        private static List<string> FindUnknown(string file, string xml, Names names)
        {
            var problems = new List<string>();
            foreach (XElement e in XDocument.Parse(xml, LoadOptions.SetLineInfo).Descendants())
            {
                foreach (XAttribute a in e.Attributes())
                {
                    string attr = a.Name.LocalName;
                    string v = a.Value.Trim();
                    if (!IsLiteral(v))
                    {
                        continue;
                    }

                    string kind = null;
                    if (IsSpriteAttr(attr) && !names.Sprites.Contains(v))
                    {
                        kind = "sprite";
                    }
                    else if (IsBrushAttr(attr) && !names.Brushes.Contains(v))
                    {
                        kind = "brush";
                    }

                    if (kind != null)
                    {
                        int line = ((System.Xml.IXmlLineInfo)a).LineNumber;
                        problems.Add(file + ":" + line + "  <" + e.Name.LocalName + " " + attr + "=\"" + v + "\">  unknown " + kind + " name");
                    }
                }
            }

            return problems;
        }

        [NeedsGameFact]
        public void Every_prefab_sprite_and_brush_name_exists_in_the_game()
        {
            string dir = Path.Combine(RepoRoot(), "GUI", "Prefabs");
            string[] files = Directory.GetFiles(dir, "*.xml");
            Assert.NotEmpty(files);

            Names names = LoadNames();
            var problems = new List<string>();
            foreach (string f in files.OrderBy(x => x, StringComparer.Ordinal))
            {
                problems.AddRange(FindUnknown(Path.GetFileName(f), File.ReadAllText(f), names));
            }

            Assert.True(problems.Count == 0,
                "Unknown sprite/brush names (Gauntlet would draw nothing):" + Environment.NewLine + string.Join(Environment.NewLine, problems));
        }

        [NeedsGameFact]
        public void Checker_flags_the_wrong_sprite_name_from_the_roster_bug()
        {
            Names names = LoadNames();
            const string wrong = "<Prefab><Window><ImageWidget Sprite=\"BlankWhiteSquare9\" /></Window></Prefab>";
            const string right = "<Prefab><Window><ImageWidget Sprite=\"BlankWhiteSquare_9\" Brush=\"@B\" HoveredSprite=\"*C\" /></Window></Prefab>";

            List<string> bad = FindUnknown("x.xml", wrong, names);
            Assert.Single(bad);
            Assert.Contains("BlankWhiteSquare9", bad[0]);
            Assert.Empty(FindUnknown("x.xml", right, names));
        }
    }
}
