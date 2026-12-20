// Every repository path the library names under .claude/ or .agents/ must exist in Crave, so a move
// or rename cannot leave a skill, script, ADR or workflow pointing at nothing. Run from the
// repository root: dotnet run tests/references_tests.cs
using System.Diagnostics;
using System.Text.RegularExpressions;

// Files that name paths: the library, the ADRs about it, the docs and CI. Fixtures are left out:
// their paths are synthetic.
string[] scanned = [".claude/commands", ".claude/skills", ".agents/crave/scripts", ".agents/crave/flows",
    ".agents/crave/check.cs", "docs/adr", "contract", "AGENTS.md", ".github/workflows"];

// Paths that live in a project, not in Crave.
string[] projectPaths = [".claude/settings.json", ".claude/settings.local.json"];

var pathPattern = new Regex(@"(?<![\w/.\-])\.(claude|agents)/[A-Za-z0-9_./{}<>*\-]+");

var failures = new List<string>();
var checkedCount = 0;

foreach (var file in TrackedFiles(scanned))
{
    var lines = File.ReadAllLines(file);
    for (var index = 0; index < lines.Length; index++)
    {
        foreach (Match match in pathPattern.Matches(lines[index]))
        {
            var path = match.Value.TrimEnd('.', ',', ')', ':', ';');
            if (path.IndexOfAny(['{', '<', '*']) >= 0 || projectPaths.Contains(path))
                continue;
            checkedCount++;
            if (!File.Exists(path) && !Directory.Exists(path))
                failures.Add($"{file}:{index + 1}: {path} does not exist");
        }
    }
}

foreach (var failure in failures)
    Console.WriteLine($"FAIL {failure}");

if (failures.Count > 0)
{
    Console.WriteLine($"FAIL references_tests ({failures.Count} of {checkedCount} paths do not resolve)");
    return 1;
}

Console.WriteLine($"PASS references_tests ({checkedCount} paths resolve)");
return 0;

static IEnumerable<string> TrackedFiles(string[] roots)
{
    var start = new ProcessStartInfo("git") { RedirectStandardOutput = true };
    foreach (var argument in new[] { "ls-files", "--" }.Concat(roots))
        start.ArgumentList.Add(argument);
    using var git = Process.Start(start)!;
    var output = git.StandardOutput.ReadToEnd();
    git.WaitForExit();
    return output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
        .Where(path => path.EndsWith(".md") || path.EndsWith(".cs") || path.EndsWith(".yml") || path.EndsWith(".flow"));
}
