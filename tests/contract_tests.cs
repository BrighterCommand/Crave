#nullable enable
using System.Text.RegularExpressions;

// Tests for the .agent_instructions contract (contract/README.md). They check that every
// .agent_instructions file Crave's library names has a stub, that each stub carries the note telling
// a project what it is, and that the stubs keep the headings skills cite by name.
//
// Run from the repository root: dotnet run tests/contract_tests.cs

string[] library = [".claude", ".agents/crave"];
const string Stubs = "contract/agent_instructions";
const string RootStubs = "contract/root";
const string StubNote = "> **Stub from Crave.**";

// Files the library may name that are not part of the contract. Empty: no core skill depends on a
// project-only file. An entry is a stopgap, and the test fails once nothing names it.
string[] projectOnly = [];

// Headings that skills cite by name. The installer records them in each project's lock, and the
// project's check enforces them there; here, every stub must have the headings listed for it.
const string RequiredHeadings = "contract/required_headings.txt";

if (!Directory.Exists(Stubs) || !Directory.Exists(RootStubs) || !library.All(Directory.Exists) || !File.Exists(RequiredHeadings))
{
    Console.WriteLine($"FAIL setup: {Stubs}, {string.Join(", ", library)} or {RequiredHeadings} not found; run from the repository root");
    return 1;
}

var citedHeadings = File.ReadAllLines(RequiredHeadings)
    .Select(line => line.Trim())
    .Where(line => line.Length > 0 && !line.StartsWith('#'))
    .Select(line => line.Split(':', 2, StringSplitOptions.TrimEntries))
    .Select(parts => (File: parts[0], Heading: parts.Length == 2 ? parts[1] : ""))
    .ToList();

var failures = new List<string>();
var stubs = Directory.GetFiles(Stubs, "*.md").Select(Path.GetFileName).ToHashSet(StringComparer.Ordinal)!;

var referenced = library.SelectMany(root => Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
    .Where(path => path.EndsWith(".md", StringComparison.Ordinal) || path.EndsWith(".cs", StringComparison.Ordinal))
    .SelectMany(path => Regex.Matches(File.ReadAllText(path), @"\.agent_instructions/([a-z_]+\.md)")
        .Select(match => (File: match.Groups[1].Value, From: path)))
    .ToList();

foreach (var group in referenced.GroupBy(reference => reference.File))
{
    if (!stubs.Contains(group.Key) && !projectOnly.Contains(group.Key))
        failures.Add($".agent_instructions/{group.Key} is named by {group.First().From} but has no stub in {Stubs}");
}

foreach (var entry in projectOnly)
{
    if (referenced.All(reference => reference.File != entry))
        failures.Add($"{entry} is listed as project-only but nothing names it any more; remove it from the list");
}

var stubPaths = Directory.GetFiles(Stubs, "*.md").Concat(Directory.GetFiles(RootStubs, "*.md"))
    .Select(path => path.Replace('\\', '/'));
foreach (var stub in stubPaths.Order(StringComparer.Ordinal))
{
    var lines = File.ReadAllLines(stub);
    if (lines.Length == 0 || !lines[0].StartsWith("# ", StringComparison.Ordinal))
        failures.Add($"{stub}: must start with a '# ' title");
    if (!lines.Any(line => line.StartsWith(StubNote, StringComparison.Ordinal)))
        failures.Add($"{stub}: must carry the note starting '{StubNote}'");

    // Crave sections (Architecture 12): each begin has a matching end, none nest, no name repeats.
    // A malformed stub would make every install fail.
    string? open = null;
    var names = new HashSet<string>(StringComparer.Ordinal);
    for (var i = 0; i < lines.Length; i++)
    {
        var marker = Regex.Match(lines[i], @"^<!-- crave:(begin|end) (\S+) -->$");
        if (!marker.Success)
        {
            if (lines[i].Contains("<!-- crave:", StringComparison.Ordinal))
                failures.Add($"{stub}:{i + 1}: a Crave marker must be a whole line, '<!-- crave:begin <name> -->'");
            continue;
        }

        var (kind, name) = (marker.Groups[1].Value, marker.Groups[2].Value);
        if (!Regex.IsMatch(name, "^[a-z0-9][a-z0-9-]*$"))
            failures.Add($"{stub}:{i + 1}: section name '{name}' must be lowercase kebab-case");
        if (kind == "begin" && (open is not null || !names.Add(name)))
            failures.Add($"{stub}:{i + 1}: section '{name}' nests inside another or repeats");
        if (kind == "end" && open != name)
            failures.Add($"{stub}:{i + 1}: crave:end {name} does not close the open section");
        open = kind == "begin" ? name : null;
    }

    if (open is not null)
        failures.Add($"{stub}: section '{open}' has no crave:end");
}

foreach (var (file, heading) in citedHeadings)
{
    if (heading.Length == 0)
    {
        failures.Add($"{RequiredHeadings}: '{file}' is not '<file>: <heading>'");
        continue;
    }

    var path = Path.Combine(Stubs, file);
    if (!File.Exists(path))
    {
        failures.Add($"{file}: cited heading '{heading}' but the stub does not exist");
        continue;
    }

    if (!File.ReadAllLines(path).Any(line => Regex.IsMatch(line, $@"^#{{2,4}} {Regex.Escape(heading)}$")))
        failures.Add($"{file}: skills cite the heading '{heading}', which the stub lacks");
}

foreach (var failure in failures)
    Console.WriteLine($"FAIL {failure}");
Console.WriteLine(failures.Count == 0
    ? $"PASS contract_tests ({stubs.Count} stubs, {referenced.Count} references, {citedHeadings.Count} cited headings)"
    : $"{failures.Count} failure(s).");
return failures.Count == 0 ? 0 : 1;
