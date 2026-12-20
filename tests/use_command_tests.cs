#nullable enable
using System.Text.RegularExpressions;

// Pins the command name that /spec:tasks writes into a spec's TEST tasks. A spec planned in one
// agent may be implemented in another, and existing specs in Brighter and Darker already carry
// the line, so the name must stay in its canonical Claude form. Nothing in Crave's build may
// rewrite it (see specs/PLAN.md, Architecture 3). No test framework: a plain file-based app that reads
// the files under .claude/commands/, reports one FAIL line per failed assertion and exits 1 when
// anything failed.
//
// Run from the repository root: dotnet run tests/use_command_tests.cs

var repositoryRoot = Directory.GetCurrentDirectory();

const string SpecTasks = ".claude/commands/spec/tasks.md";
const string TemplateLine = "  - **USE COMMAND**: `/tdd:test-first [behavior description for command]`";

var useCommandLine = new Regex(@"^\s*- \*\*USE COMMAND\*\*:");
var canonicalForm = new Regex(@"^\s*- \*\*USE COMMAND\*\*: `/(?<family>[a-z-]+):(?<name>[a-z-]+) [^`]+`$");

var report = new Reporter();

var tasksPath = Path.Combine(repositoryRoot, SpecTasks);
if (!File.Exists(tasksPath))
{
    report.Fail("tasks file", $"{SpecTasks} not found; run from the repository root");
    return report.Summary();
}

var lines = File.ReadAllLines(tasksPath);

report.Checked();
var templateCount = lines.Count(line => line == TemplateLine);
if (templateCount != 1)
    report.Fail("template line", $"expected {SpecTasks} to hold the TEST task template line exactly once, found {templateCount}: {TemplateLine}");

var useCommandLines = lines
    .Select((text, index) => (Text: text, Number: index + 1))
    .Where(line => useCommandLine.IsMatch(line.Text))
    .ToList();

report.Checked();
if (useCommandLines.Count == 0)
    report.Fail("use command lines", $"expected {SpecTasks} to hold at least one USE COMMAND line");

foreach (var (text, number) in useCommandLines)
{
    report.Checked();
    var match = canonicalForm.Match(text);
    if (!match.Success)
    {
        report.Fail("canonical form", $"{SpecTasks}:{number} is not `/family:name <behaviour>` in backticks: {text.Trim()}");
        continue;
    }

    var family = match.Groups["family"].Value;
    var name = match.Groups["name"].Value;

    report.Checked();
    if ($"/{family}:{name}" != "/tdd:test-first")
        report.Fail("command name", $"{SpecTasks}:{number} names /{family}:{name}, expected /tdd:test-first");

    report.Checked();
    var commandFile = $".claude/commands/{family}/{name}.md";
    if (!File.Exists(Path.Combine(repositoryRoot, commandFile)))
        report.Fail("command resolves", $"{SpecTasks}:{number} names /{family}:{name}, but {commandFile} does not exist");
}

return report.Summary();

internal sealed class Reporter
{
    private int _checks;
    private int _failures;

    public void Checked() => _checks++;

    public void Fail(string check, string message)
    {
        _failures++;
        Console.WriteLine($"FAIL {check}: {message}");
    }

    public int Summary()
    {
        if (_failures == 0)
        {
            Console.WriteLine($"{_checks} check(s) passed.");
            return 0;
        }

        Console.WriteLine($"{_failures} failed assertion(s) across {_checks} check(s).");
        return 1;
    }
}
