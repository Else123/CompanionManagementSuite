using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace CompanionSuite.Tests
{
    /// <summary>
    /// Gauntlet gives a mouse click to the deepest widget under the cursor that accepts events
    /// (EventManager.GetWidgetAtPositionForEvent: children are collected before their parent, the first widget whose
    /// PreviewEvent is true wins, and events do not bubble up). A plain child panel inside a ButtonWidget therefore
    /// swallows the click and the button's Command.Click never fires - the Alt+A rows were dead this way.
    /// Rule: a ButtonWidget either sets DoNotPassEventsToChildren="true", or every descendant that is not itself a
    /// button sets DoNotAcceptEvents="true" (HintWidget does that in its constructor).
    /// </summary>
    public class PrefabClickTargetsTests
    {
        // Widget types that never take a click themselves (verified by decompile: HintWidget ctor sets DoNotAcceptEvents).
        private static readonly HashSet<string> NeverAcceptEvents = new HashSet<string>(StringComparer.Ordinal) { "HintWidget" };

        internal static List<string> FindClickThieves(string file, string xml)
        {
            var problems = new List<string>();
            XDocument doc = XDocument.Parse(xml);
            // The rule below only knows ButtonWidget; a click command on another widget type would escape it.
            foreach (XElement other in doc.Descendants().Where(e => e.Name.LocalName != "ButtonWidget" && e.Attribute("Command.Click") != null))
            {
                problems.Add(file + ": " + other.Name.LocalName + " has Command.Click; only ButtonWidget click targets are checked here");
            }

            foreach (XElement button in doc.Descendants("ButtonWidget"))
            {
                if ((string)button.Attribute("DoNotPassEventsToChildren") == "true")
                {
                    continue;
                }

                string name = (string)button.Attribute("Id") ?? (string)button.Attribute("Command.Click") ?? "(unnamed)";
                foreach (XElement thief in Thieves(button))
                {
                    problems.Add(file + ": ButtonWidget " + name + " has a child " + thief.Name.LocalName
                        + ((string)thief.Attribute("Id") is string id ? " (" + id + ")" : string.Empty)
                        + " that takes its clicks (set DoNotAcceptEvents=\"true\" on it or DoNotPassEventsToChildren=\"true\" on the button)");
                }
            }

            return problems;
        }

        private static IEnumerable<XElement> Thieves(XElement parent)
        {
            foreach (XElement child in parent.Elements())
            {
                string tag = child.Name.LocalName;
                if (tag == "Children" || tag == "ItemTemplate")
                {
                    foreach (XElement inner in Thieves(child))
                    {
                        yield return inner;
                    }

                    continue;
                }

                // A nested button handles its own clicks and is checked on its own.
                if (tag == "ButtonWidget")
                {
                    continue;
                }

                if ((string)child.Attribute("DoNotAcceptEvents") != "true" && !NeverAcceptEvents.Contains(tag))
                {
                    yield return child;
                }

                if ((string)child.Attribute("DoNotPassEventsToChildren") != "true")
                {
                    foreach (XElement inner in Thieves(child))
                    {
                        yield return inner;
                    }
                }
            }
        }

        [Fact]
        public void No_prefab_button_has_a_child_that_swallows_its_clicks()
        {
            string dir = Path.Combine(RepoRoot(), "GUI", "Prefabs");
            string[] files = Directory.GetFiles(dir, "*.xml", SearchOption.AllDirectories);
            Assert.NotEmpty(files);

            var problems = new List<string>();
            foreach (string f in files.OrderBy(x => x, StringComparer.Ordinal))
            {
                problems.AddRange(FindClickThieves(Path.GetFileName(f), File.ReadAllText(f)));
            }

            Assert.True(problems.Count == 0, "Click-stealing children:" + Environment.NewLine + string.Join(Environment.NewLine, problems));
        }

        [Fact]
        public void Checker_flags_the_roster_row_shape_and_accepts_the_safe_shapes()
        {
            const string bad = "<Prefab><Window><ButtonWidget Command.Click=\"ExecuteSelect\"><Children>"
                + "<ListPanel><Children><TextWidget DoNotAcceptEvents=\"true\" /></Children></ListPanel>"
                + "</Children></ButtonWidget></Window></Prefab>";
            const string fixedRow = "<Prefab><Window><ButtonWidget Command.Click=\"ExecuteSelect\"><Children>"
                + "<ListPanel DoNotAcceptEvents=\"true\"><Children><TextWidget DoNotAcceptEvents=\"true\" /></Children></ListPanel>"
                + "<ButtonWidget Command.Click=\"ExecuteMuster\"><Children><HintWidget /></Children></ButtonWidget>"
                + "</Children></ButtonWidget></Window></Prefab>";
            const string guarded = "<Prefab><Window><ButtonWidget DoNotPassEventsToChildren=\"true\"><Children>"
                + "<Widget><Children><ImageWidget /></Children></Widget></Children></ButtonWidget></Window></Prefab>";

            List<string> found = FindClickThieves("x.xml", bad);
            Assert.Single(found);
            Assert.Contains("ListPanel", found[0]);
            Assert.Empty(FindClickThieves("x.xml", fixedRow));
            Assert.Empty(FindClickThieves("x.xml", guarded));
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

            throw new InvalidOperationException("repo root not found from " + AppContext.BaseDirectory);
        }
    }
}
