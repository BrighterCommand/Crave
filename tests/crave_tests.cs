#nullable enable
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

// Tests for crave.cs, the installer. No test framework: each row builds a throwaway Crave source
// repository (git, with committed tooling files) and a target directory, runs the installer as a
// child process, and checks its exit code, output, the target's files and .crave.lock.
//
// Run from the repository root: dotnet run tests/crave_tests.cs

const string Installer = "crave.cs";
const int Ok = 0;
const int Drift = 1;
const int Usage = 2;

var installerPath = Path.GetFullPath(Installer);
if (!File.Exists(installerPath))
{
    Console.WriteLine($"FAIL setup: {Installer} not found; run from the repository root");
    return 1;
}

var failures = 0;
var rows = 0;

Row("first install copies every managed file and writes the lock", t =>
{
    var source = t.Source(new()
    {
        [".claude/commands/spec/new.md"] = "new\n",
        [".claude/flows/feature.flow"] = "flow\n",
        [".claude/test-fixtures/a/b.txt"] = "fixture\n",
    });
    var target = t.Target();

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.FileEquals(target, ".claude/commands/spec/new.md", "new\n");
    t.FileEquals(target, ".claude/flows/feature.flow", "flow\n");
    t.FileEquals(target, ".claude/test-fixtures/a/b.txt", "fixture\n");
    var lockFile = t.Lock(target);
    t.Equal("lock commit", lockFile?["crave"]?["commit"]?.GetValue<string>(), source.Head);
    t.Equal("lock agents", lockFile?["agents"]?.ToJsonString(), "[\"claude\"]");
    t.Equal("lock hash", lockFile?["files"]?[".claude/commands/spec/new.md"]?.GetValue<string>(), Sha256("new\n"));
    t.Equal("lock file count", (lockFile?["files"] as JsonObject)?.Count, 3);
});

Row("files outside the managed directories are neither installed nor touched", t =>
{
    var source = t.Source(new()
    {
        [".claude/commands/spec/new.md"] = "new\n",
        ["docs/adr/0071-tdd-review-gear.md"] = "adr\n",
        ["tests/crave_tests.cs"] = "test\n",
    });
    var target = t.Target(new() { [".claude/settings.json"] = "{}\n" });

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.Missing(target, "docs/adr/0071-tdd-review-gear.md");
    t.Missing(target, "tests/crave_tests.cs");
    t.FileEquals(target, ".claude/settings.json", "{}\n");
});

Row("installs the committed content, not uncommitted edits or untracked files", t =>
{
    var source = t.Source(new() { [".claude/commands/spec/new.md"] = "committed\n" });
    source.Write(".claude/commands/spec/new.md", "uncommitted\n");
    source.Write(".claude/commands/spec/untracked.md", "untracked\n");
    var target = t.Target();

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.FileEquals(target, ".claude/commands/spec/new.md", "committed\n");
    t.Missing(target, ".claude/commands/spec/untracked.md");
});

Row("first install adopts files that already match", t =>
{
    var source = t.Source(new() { [".claude/commands/spec/new.md"] = "same\n" });
    var target = t.Target(new() { [".claude/commands/spec/new.md"] = "same\n" });

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.FileEquals(target, ".claude/commands/spec/new.md", "same\n");
    t.Equal("lock hash", t.Lock(target)?["files"]?[".claude/commands/spec/new.md"]?.GetValue<string>(), Sha256("same\n"));
});

Row("first install refuses a file that differs and writes nothing", t =>
{
    var source = t.Source(new()
    {
        [".claude/commands/spec/new.md"] = "crave\n",
        [".claude/commands/spec/tasks.md"] = "tasks\n",
    });
    var target = t.Target(new() { [".claude/commands/spec/new.md"] = "local\n" });

    var run = t.Install(source, target);

    t.ExitCode(run, Drift);
    t.OutputContains(run, ".claude/commands/spec/new.md");
    t.FileEquals(target, ".claude/commands/spec/new.md", "local\n");
    t.Missing(target, ".claude/commands/spec/tasks.md");
    t.Missing(target, ".crave.lock");
});

Row("re-install with nothing changed leaves the lock byte-identical", t =>
{
    var source = t.Source(new() { [".claude/commands/spec/new.md"] = "new\n" });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);
    var before = File.ReadAllBytes(Path.Combine(target, ".crave.lock"));

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.Equal("lock unchanged", Convert.ToHexString(File.ReadAllBytes(Path.Combine(target, ".crave.lock"))), Convert.ToHexString(before));
});

Row("re-install updates a file Crave changed and the target did not", t =>
{
    var source = t.Source(new() { [".claude/commands/spec/new.md"] = "v1\n" });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);
    source.Commit(new() { [".claude/commands/spec/new.md"] = "v2\n" });

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.FileEquals(target, ".claude/commands/spec/new.md", "v2\n");
    t.Equal("lock commit", t.Lock(target)?["crave"]?["commit"]?.GetValue<string>(), source.Head);
    t.Equal("lock hash", t.Lock(target)?["files"]?[".claude/commands/spec/new.md"]?.GetValue<string>(), Sha256("v2\n"));
});

Row("re-install refuses to overwrite a locally edited file, reports it and writes nothing", t =>
{
    var source = t.Source(new()
    {
        [".claude/commands/spec/new.md"] = "v1\n",
        [".claude/commands/spec/tasks.md"] = "tasks v1\n",
    });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);
    var lockBefore = File.ReadAllText(Path.Combine(target, ".crave.lock"));
    File.WriteAllText(Path.Combine(target, ".claude/commands/spec/new.md"), "edited locally\n");
    source.Commit(new()
    {
        [".claude/commands/spec/new.md"] = "v2\n",
        [".claude/commands/spec/tasks.md"] = "tasks v2\n",
    });

    var run = t.Install(source, target);

    t.ExitCode(run, Drift);
    t.OutputContains(run, ".claude/commands/spec/new.md");
    t.FileEquals(target, ".claude/commands/spec/new.md", "edited locally\n");
    t.FileEquals(target, ".claude/commands/spec/tasks.md", "tasks v1\n");
    t.Equal("lock unchanged", File.ReadAllText(Path.Combine(target, ".crave.lock")), lockBefore);
});

Row("re-install refuses a locally edited file even when Crave did not change it", t =>
{
    var source = t.Source(new() { [".claude/commands/spec/new.md"] = "v1\n" });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);
    File.WriteAllText(Path.Combine(target, ".claude/commands/spec/new.md"), "edited locally\n");

    var run = t.Install(source, target);

    t.ExitCode(run, Drift);
    t.FileEquals(target, ".claude/commands/spec/new.md", "edited locally\n");
});

Row("re-install restores a managed file deleted from the target", t =>
{
    var source = t.Source(new() { [".claude/commands/spec/new.md"] = "v1\n" });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);
    File.Delete(Path.Combine(target, ".claude/commands/spec/new.md"));

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.FileEquals(target, ".claude/commands/spec/new.md", "v1\n");
});

Row("--force overwrites locally edited files", t =>
{
    var source = t.Source(new() { [".claude/commands/spec/new.md"] = "crave\n" });
    var target = t.Target(new() { [".claude/commands/spec/new.md"] = "local\n" });

    var run = t.Install(source, target, "--force");

    t.ExitCode(run, Ok);
    t.FileEquals(target, ".claude/commands/spec/new.md", "crave\n");
    t.OutputContains(run, ".claude/commands/spec/new.md");
});

Row("a file Crave dropped is removed when the target did not edit it", t =>
{
    var source = t.Source(new()
    {
        [".claude/commands/spec/new.md"] = "new\n",
        [".claude/commands/spec/old.md"] = "old\n",
    });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);
    source.Remove(".claude/commands/spec/old.md");

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.Missing(target, ".claude/commands/spec/old.md");
    t.Equal("lock entry dropped", t.Lock(target)?["files"]?[".claude/commands/spec/old.md"], null);
});

Row("a released file Crave dropped is handed to the project: kept, and dropped from the lock", t =>
{
    var source = t.Source(new()
    {
        [".claude/commands/spec/new.md"] = "new\n",
        [".claude/commands/test-infra/run-tests.md"] = "run\n",
        [".claude/commands/test-infra/README.md"] = "readme\n",
    });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);
    File.WriteAllText(Path.Combine(target, ".claude/commands/test-infra/README.md"), "edited by the project\n");
    source.Remove(".claude/commands/test-infra/run-tests.md");
    source.Remove(".claude/commands/test-infra/README.md");
    source.Commit(new() { ["released.txt"] = "# handed to the project\n.claude/commands/test-infra/\n" });

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.FileEquals(target, ".claude/commands/test-infra/run-tests.md", "run\n");
    t.FileEquals(target, ".claude/commands/test-infra/README.md", "edited by the project\n");
    t.OutputContains(run, ".claude/commands/test-infra/run-tests.md");
    t.Equal("lock entry dropped", t.Lock(target)?["files"]?[".claude/commands/test-infra/run-tests.md"], null);
    t.Equal("lock entry dropped", t.Lock(target)?["files"]?[".claude/commands/test-infra/README.md"], null);
    t.ExitCode(t.Run("check", "--target", target), Ok);
});

Row("released paths match by directory, not by name prefix", t =>
{
    var source = t.Source(new() { [".claude/commands/test-infra-extra/a.md"] = "a\n" });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);
    source.Remove(".claude/commands/test-infra-extra/a.md");
    source.Commit(new() { ["released.txt"] = ".claude/commands/test-infra/\n" });

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.Missing(target, ".claude/commands/test-infra-extra/a.md");
});

Row("a file Crave dropped is kept and reported when the target edited it", t =>
{
    var source = t.Source(new()
    {
        [".claude/commands/spec/new.md"] = "new\n",
        [".claude/commands/spec/old.md"] = "old\n",
    });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);
    File.WriteAllText(Path.Combine(target, ".claude/commands/spec/old.md"), "edited locally\n");
    source.Remove(".claude/commands/spec/old.md");

    var run = t.Install(source, target);

    t.ExitCode(run, Drift);
    t.OutputContains(run, ".claude/commands/spec/old.md");
    t.FileEquals(target, ".claude/commands/spec/old.md", "edited locally\n");
});

Row("binary and CRLF content is copied byte for byte", t =>
{
    var source = t.Source(new() { [".claude/test-fixtures/crlf.txt"] = "a\r\nb\r\n" });
    source.WriteBytes(".claude/test-fixtures/blob.bin", [0, 1, 2, 255, 13, 10]);
    source.Commit(new());
    var target = t.Target();

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.FileEquals(target, ".claude/test-fixtures/crlf.txt", "a\r\nb\r\n");
    t.Equal("binary bytes", Convert.ToHexString(File.ReadAllBytes(Path.Combine(target, ".claude/test-fixtures/blob.bin"))), "000102FF0D0A");
});

Row("lock hashes text with line endings normalised to LF and says so", t =>
{
    var source = t.Source(new() { [".claude/test-fixtures/crlf.txt"] = "a\r\nb\r\n" });
    var target = t.Target();

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.Equal("lock hash method", t.Lock(target)?["hash"]?.GetValue<string>(), "sha256, text normalised to LF");
    t.Equal("lock hash", t.Lock(target)?["files"]?[".claude/test-fixtures/crlf.txt"]?.GetValue<string>(), Sha256("a\nb\n"));
});

Row("first install adopts a file that differs only in line endings, as on a Windows checkout", t =>
{
    var source = t.Source(new() { [".claude/commands/spec/new.md"] = "one\ntwo\n" });
    var target = t.Target(new() { [".claude/commands/spec/new.md"] = "one\r\ntwo\r\n" });

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.FileEquals(target, ".claude/commands/spec/new.md", "one\r\ntwo\r\n");
});

Row("check and re-install accept installed text files that git turned into CRLF", t =>
{
    var source = t.Source(new() { [".claude/commands/spec/new.md"] = "one\ntwo\n" });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);
    File.WriteAllText(Path.Combine(target, ".claude/commands/spec/new.md"), "one\r\ntwo\r\n");

    t.ExitCode(t.Run("check", "--target", target), Ok);
    t.ExitCode(t.Install(source, target), Ok);
    t.FileEquals(target, ".claude/commands/spec/new.md", "one\r\ntwo\r\n");
});

Row("a line-ending change inside a binary file is still an edit", t =>
{
    var source = t.Source(new());
    source.WriteBytes(".claude/test-fixtures/blob.bin", [0, 1, 13, 10]);
    source.Commit(new());
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);
    File.WriteAllBytes(Path.Combine(target, ".claude/test-fixtures/blob.bin"), [0, 1, 10]);

    var run = t.Run("check", "--target", target);

    t.ExitCode(run, Drift);
    t.OutputContains(run, ".claude/test-fixtures/blob.bin");
});

Row("a real edit to a CRLF text file is still an edit", t =>
{
    var source = t.Source(new() { [".claude/commands/spec/new.md"] = "one\ntwo\n" });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);
    File.WriteAllText(Path.Combine(target, ".claude/commands/spec/new.md"), "one\r\nTWO\r\n");

    t.ExitCode(t.Run("check", "--target", target), Drift);
});

Row("install creates a missing root contract file (AGENTS.md, CLAUDE.md) from contract/root", t =>
{
    var source = t.Source(new()
    {
        [".claude/commands/spec/new.md"] = "new\n",
        ["contract/root/AGENTS.md"] = "# AGENTS.md\n<!-- crave:begin workflow -->\nuse the skills\n<!-- crave:end workflow -->\n",
        ["contract/root/CLAUDE.md"] = "# CLAUDE.md\n<!-- crave:begin import-agents -->\n@AGENTS.md\n<!-- crave:end import-agents -->\n",
    });
    var target = t.Target();

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.FileEquals(target, "AGENTS.md", "# AGENTS.md\n<!-- crave:begin workflow -->\nuse the skills\n<!-- crave:end workflow -->\n");
    t.FileEquals(target, "CLAUDE.md", "# CLAUDE.md\n<!-- crave:begin import-agents -->\n@AGENTS.md\n<!-- crave:end import-agents -->\n");
    t.Missing(target, "root/AGENTS.md");
    t.Equal("lock section", t.Lock(target)?["sections"]?["AGENTS.md"]?["workflow"]?.GetValue<string>(), Sha256(Section("workflow", "use the skills\n")));
    t.ExitCode(t.Run("check", "--target", target), Ok);
});

Row("install leaves an existing root file without Crave markers alone, as not adopted", t =>
{
    var source = t.Source(new()
    {
        [".claude/commands/spec/new.md"] = "new\n",
        ["contract/root/CLAUDE.md"] = "# CLAUDE.md\n<!-- crave:begin import-agents -->\n@AGENTS.md\n<!-- crave:end import-agents -->\n",
    });
    var target = t.Target(new() { ["CLAUDE.md"] = "# The project's own notes\n" });

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.FileEquals(target, "CLAUDE.md", "# The project's own notes\n");
    t.OutputContains(run, "CLAUDE.md (not adopted");
});

Row("install creates a missing contract file from its stub and leaves it out of the lock", t =>
{
    var source = t.Source(new()
    {
        [".claude/commands/spec/new.md"] = "new\n",
        ["contract/agent_instructions/testing.md"] = "# Testing stub\n",
        ["contract/agent_instructions/code_style.md"] = "# Code style stub\n",
        ["contract/README.md"] = "about the contract\n",
    });
    var target = t.Target();

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.FileEquals(target, ".agent_instructions/testing.md", "# Testing stub\n");
    t.FileEquals(target, ".agent_instructions/code_style.md", "# Code style stub\n");
    t.OutputContains(run, ".agent_instructions/testing.md");
    t.Missing(target, ".agent_instructions/README.md");
    t.Missing(target, "contract/README.md");
    t.Equal("lock file count", (t.Lock(target)?["files"] as JsonObject)?.Count, 1);
    t.ExitCode(t.Run("check", "--target", target), Ok);
});

Row("install never touches an existing contract file, even with --force", t =>
{
    var source = t.Source(new() { ["contract/agent_instructions/testing.md"] = "# Testing stub\n" });
    var target = t.Target(new() { [".agent_instructions/testing.md"] = "the project's own rules\n" });
    t.ExitCode(t.Install(source, target), Ok);
    source.Commit(new() { ["contract/agent_instructions/testing.md"] = "# Testing stub, v2\n" });

    var run = t.Install(source, target, "--force");

    t.ExitCode(run, Ok);
    t.FileEquals(target, ".agent_instructions/testing.md", "the project's own rules\n");
    t.Equal("lock entry", t.Lock(target)?["files"]?[".agent_instructions/testing.md"], null);
});

Row("a project's edits to a created stub survive a re-install", t =>
{
    var source = t.Source(new() { ["contract/agent_instructions/testing.md"] = "# Testing stub\n" });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);
    File.WriteAllText(Path.Combine(target, ".agent_instructions/testing.md"), "filled in\n");

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.FileEquals(target, ".agent_instructions/testing.md", "filled in\n");
    t.ExitCode(t.Run("check", "--target", target), Ok);
});

Row("an install refused for a conflict creates no contract file", t =>
{
    var source = t.Source(new()
    {
        [".claude/commands/spec/new.md"] = "crave\n",
        ["contract/agent_instructions/testing.md"] = "# Testing stub\n",
    });
    var target = t.Target(new() { [".claude/commands/spec/new.md"] = "local\n" });

    var run = t.Install(source, target);

    t.ExitCode(run, Drift);
    t.Missing(target, ".agent_instructions/testing.md");
});

const string Stub = "contract/agent_instructions/testing.md";
const string Contract = ".agent_instructions/testing.md";
static string Section(string name, string body) => $"<!-- crave:begin {name} -->\n{body}<!-- crave:end {name} -->\n";
static string Template(string gate) => "# Testing\n\n## TDD Style\n\n" + Section("tdd-gate", gate) + "\nAnswer: what tests do you write?\n";

Row("creating a contract file records its Crave sections in the lock", t =>
{
    var source = t.Source(new() { [Stub] = Template("Use test-first.\n") });
    var target = t.Target();

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.FileEquals(target, Contract, Template("Use test-first.\n"));
    t.Equal("section hash", t.Lock(target)?["sections"]?[Contract]?["tdd-gate"]?.GetValue<string>(),
        Sha256(Section("tdd-gate", "Use test-first.\n")));
    t.Equal("not a managed file", t.Lock(target)?["files"]?[Contract], null);
});

Row("re-install updates an unedited Crave section and keeps the project's text", t =>
{
    var source = t.Source(new() { [Stub] = Template("v1\n") });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);
    var projectText = "# Testing\n\n## TDD Style\n\n" + Section("tdd-gate", "v1\n") + "\nWe write developer tests.\n";
    File.WriteAllText(Path.Combine(target, Contract), projectText);
    source.Commit(new() { [Stub] = Template("v2\n") });

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.FileEquals(target, Contract, projectText.Replace("v1\n", "v2\n"));
    t.OutputContains(run, "tdd-gate");
    t.Equal("section hash", t.Lock(target)?["sections"]?[Contract]?["tdd-gate"]?.GetValue<string>(), Sha256(Section("tdd-gate", "v2\n")));
});

Row("an edited Crave section is a conflict; --force replaces only that section", t =>
{
    var source = t.Source(new() { [Stub] = Template("v1\n") });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);
    var edited = "# Testing\n\n## TDD Style\n\n" + Section("tdd-gate", "edited\n") + "\nWe write developer tests.\n";
    File.WriteAllText(Path.Combine(target, Contract), edited);
    source.Commit(new() { [Stub] = Template("v2\n") });

    var refused = t.Install(source, target);

    t.ExitCode(refused, Drift);
    t.OutputContains(refused, "tdd-gate");
    t.FileEquals(target, Contract, edited);

    var forced = t.Install(source, target, "--force");

    t.ExitCode(forced, Ok);
    t.FileEquals(target, Contract, edited.Replace("edited\n", "v2\n"));
});

Row("a new Crave section is inserted after its heading in an adopted file", t =>
{
    var source = t.Source(new() { [Stub] = Template("gate\n") });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);
    var withGear = Template("gate\n") + "\n## The review gear\n\n" + Section("gear", "Default: review-before.\n") + "\nAnswer: any limits?\n";
    File.WriteAllText(Path.Combine(target, Contract), Template("gate\n") + "\n## The review gear\n\nNo limits.\n");
    source.Commit(new() { [Stub] = withGear });

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.FileEquals(target, Contract, Template("gate\n") + "\n## The review gear\n\n" + Section("gear", "Default: review-before.\n") + "\nNo limits.\n");
});

Row("a Crave section the project deleted is reported and restored", t =>
{
    var source = t.Source(new() { [Stub] = Template("gate\n") });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);
    File.WriteAllText(Path.Combine(target, Contract), "# Testing\n\n## TDD Style\n\nWe write developer tests.\n");

    var check = t.Run("check", "--target", target);
    t.ExitCode(check, Drift);
    t.OutputContains(check, "tdd-gate");

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.FileEquals(target, Contract, "# Testing\n\n## TDD Style\n\n" + Section("tdd-gate", "gate\n") + "\nWe write developer tests.\n");
});

Row("a Crave section Crave dropped is removed when unedited, and a conflict when edited", t =>
{
    var both = Template("gate\n") + "\n" + Section("old", "old rule\n");
    var source = t.Source(new() { [Stub] = both });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);
    source.Commit(new() { [Stub] = Template("gate\n") });

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.FileEquals(target, Contract, Template("gate\n") + "\n");
    t.Equal("lock entry dropped", t.Lock(target)?["sections"]?[Contract]?["old"], null);

    var edited = t.Target();
    t.ExitCode(t.Install(source, edited), Ok);
    File.WriteAllText(Path.Combine(edited, Contract), both);
    source.Commit(new() { [Stub] = both });
    t.ExitCode(t.Install(source, edited), Ok);
    File.WriteAllText(Path.Combine(edited, Contract), both.Replace("old rule", "old rule, edited"));
    source.Commit(new() { [Stub] = Template("gate\n") });

    var refused = t.Install(source, edited);

    t.ExitCode(refused, Drift);
    t.OutputContains(refused, "old");
});

Row("an existing file with no Crave markers is left alone and reported as not adopted", t =>
{
    var source = t.Source(new() { [Stub] = Template("gate\n") });
    var target = t.Target(new() { [Contract] = "# Testing\n\nOur own rules.\n" });

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.FileEquals(target, Contract, "# Testing\n\nOur own rules.\n");
    t.OutputContains(run, "not adopted");
    t.Equal("no lock entry", t.Lock(target)?["sections"]?[Contract], null);
    t.ExitCode(t.Run("check", "--target", target), Ok);
});

Row("an adopted file whose Crave sections match is recorded without changes", t =>
{
    var source = t.Source(new() { [Stub] = Template("gate\n") });
    var adopted = "# Testing\n\n## TDD Style\n\n" + Section("tdd-gate", "gate\n") + "\nOur own rules.\n";
    var target = t.Target(new() { [Contract] = adopted });

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.FileEquals(target, Contract, adopted);
    t.Equal("section hash", t.Lock(target)?["sections"]?[Contract]?["tdd-gate"]?.GetValue<string>(), Sha256(Section("tdd-gate", "gate\n")));
});

Row("an adopted file whose Crave section differs from Crave's and was never installed is a conflict", t =>
{
    var source = t.Source(new() { [Stub] = Template("gate\n") });
    var target = t.Target(new() { [Contract] = "# Testing\n\n" + Section("tdd-gate", "our gate\n") });

    t.ExitCode(t.Install(source, target), Drift);
});

Row("updating a Crave section in a CRLF file keeps CRLF", t =>
{
    var source = t.Source(new() { [Stub] = Template("v1\n") });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);
    File.WriteAllText(Path.Combine(target, Contract), Template("v1\n").Replace("\n", "\r\n"));
    source.Commit(new() { [Stub] = Template("v2\n") });

    var run = t.Install(source, target);

    t.ExitCode(run, Ok);
    t.FileEquals(target, Contract, Template("v2\n").Replace("\n", "\r\n"));
});

Row("check fails on an edited Crave section and passes on edited project text", t =>
{
    var source = t.Source(new() { [Stub] = Template("gate\n") });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);

    File.WriteAllText(Path.Combine(target, Contract), Template("gate\n").Replace("Answer: what tests do you write?", "Developer tests."));
    t.ExitCode(t.Run("check", "--target", target), Ok);

    File.WriteAllText(Path.Combine(target, Contract), Template("edited\n"));
    var run = t.Run("check", "--target", target);
    t.ExitCode(run, Drift);
    t.OutputContains(run, "tdd-gate");
});

Row("malformed Crave markers are refused, even with --force", t =>
{
    var source = t.Source(new() { [Stub] = Template("gate\n") });
    var target = t.Target(new() { [Contract] = "# Testing\n\n<!-- crave:begin tdd-gate -->\nno end\n" });

    var run = t.Install(source, target, "--force");

    t.ExitCode(run, Drift);
    t.OutputContains(run, Contract);
    t.FileEquals(target, Contract, "# Testing\n\n<!-- crave:begin tdd-gate -->\nno end\n");
});

Row("a lock written before sections existed is still read", t =>
{
    var source = t.Source(new() { [".claude/commands/spec/new.md"] = "new\n", [Stub] = Template("gate\n") });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);
    var lockPath = Path.Combine(target, ".crave.lock");
    var old = JsonNode.Parse(File.ReadAllText(lockPath))!.AsObject();
    old.Remove("sections");
    File.WriteAllText(lockPath, old.ToJsonString());

    t.ExitCode(t.Run("check", "--target", target), Ok);
    t.ExitCode(t.Install(source, target), Ok);
});

Row("check passes on an untouched install", t =>
{
    var source = t.Source(new() { [".claude/commands/spec/new.md"] = "new\n" });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);

    t.ExitCode(t.Run("check", "--target", target), Ok);
});

Row("install records the contract's files and required headings in the lock", t =>
{
    var source = t.Source(new()
    {
        [Stub] = Template("gate\n"),
        ["contract/agent_instructions/code_style.md"] = "# Code Style\n",
        ["contract/required_headings.txt"] = "# file: heading\ntesting.md: TDD Style\n",
    });
    var target = t.Target();

    t.ExitCode(t.Install(source, target), Ok);

    t.Equal("required headings", t.Lock(target)?["contract"]?[Contract]?.ToJsonString(), "[\"TDD Style\"]");
    t.Equal("contract file without headings", t.Lock(target)?["contract"]?[".agent_instructions/code_style.md"]?.ToJsonString(), "[]");
});

Row("check fails when a contract file is missing or lacks a heading skills cite", t =>
{
    var source = t.Source(new()
    {
        [Stub] = Template("gate\n"),
        ["contract/agent_instructions/code_style.md"] = "# Code Style\n",
        ["contract/required_headings.txt"] = "testing.md: TDD Style\n",
    });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);
    t.ExitCode(t.Run("check", "--target", target), Ok);

    File.Delete(Path.Combine(target, ".agent_instructions/code_style.md"));
    File.WriteAllText(Path.Combine(target, Contract), Template("gate\n").Replace("## TDD Style", "## Testing Style"));
    var run = t.Run("check", "--target", target);

    t.ExitCode(run, Drift);
    t.OutputContains(run, ".agent_instructions/code_style.md");
    t.OutputContains(run, "TDD Style");
});

Row("the installed check runs in the project, without Crave", t =>
{
    var source = t.Source(new()
    {
        [".claude/commands/spec/new.md"] = "new\n",
        [".agents/crave/check.cs"] = File.ReadAllText(Path.Combine(Path.GetDirectoryName(installerPath)!, ".agents/crave/check.cs")),
    });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);

    t.ExitCode(t.RunInstalledCheck(target), Ok);
    File.WriteAllText(Path.Combine(target, ".claude/commands/spec/new.md"), "edited\n");
    var run = t.RunInstalledCheck(target);

    t.ExitCode(run, Drift);
    t.OutputContains(run, ".claude/commands/spec/new.md");
});

Row("check reports edited and missing files", t =>
{
    var source = t.Source(new()
    {
        [".claude/commands/spec/new.md"] = "new\n",
        [".claude/commands/spec/tasks.md"] = "tasks\n",
    });
    var target = t.Target();
    t.ExitCode(t.Install(source, target), Ok);
    File.WriteAllText(Path.Combine(target, ".claude/commands/spec/new.md"), "edited\n");
    File.Delete(Path.Combine(target, ".claude/commands/spec/tasks.md"));

    var run = t.Run("check", "--target", target);

    t.ExitCode(run, Drift);
    t.OutputContains(run, ".claude/commands/spec/new.md");
    t.OutputContains(run, ".claude/commands/spec/tasks.md");
});

Row("check fails when there is no lock", t =>
{
    var target = t.Target();

    t.ExitCode(t.Run("check", "--target", target), Drift);
});

Row("usage errors exit 2", t =>
{
    var source = t.Source(new() { [".claude/commands/spec/new.md"] = "new\n" });
    var target = t.Target();

    t.ExitCode(t.Run(), Usage);
    t.ExitCode(t.Run("install"), Usage);
    t.ExitCode(t.Run("install", "--source", source.Root, "--target", Path.Combine(target, "missing")), Usage);
    t.ExitCode(t.Install(source, target, "--agents", "opencode"), Usage);
    t.ExitCode(t.Run("frobnicate", "--target", target), Usage);
});

Row("install refuses a source that is not a Crave checkout and writes nothing", t =>
{
    var source = t.Source(new() { [".claude/commands/spec/new.md"] = "new\n" }, isCrave: false);
    var target = t.Target();

    var run = t.Install(source, target);

    t.ExitCode(run, Usage);
    t.OutputContains(run, "not a Crave checkout");
    t.Missing(target, ".claude/commands/spec/new.md");
    t.Missing(target, ".crave.lock");
});

Row("install refuses a target that is the source repository", t =>
{
    var source = t.Source(new() { [".claude/commands/spec/new.md"] = "new\n" });

    var run = t.Run("install", "--source", source.Root, "--target", source.Root);

    t.ExitCode(run, Usage);
    t.OutputContains(run, "is the source");
    t.Missing(source.Root, ".crave.lock");
});

Row("with no --source, install uses the Crave the installer belongs to, wherever it is run from", t =>
{
    var target = t.Target();

    var run = t.Run("install", "--target", target);

    t.ExitCode(run, Ok);
    t.Equal("lock commit", t.Lock(target)?["crave"]?["commit"]?.GetValue<string>(), CraveHead());
    // Install copies the committed bytes (LF); a Windows checkout may hold the file with CRLF.
    t.FileEquals(target, ".agents/crave/check.cs",
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(installerPath)!, ".agents/crave/check.cs")).Replace("\r\n", "\n"));
});

Console.WriteLine(failures == 0 ? $"PASS crave_tests ({rows} rows)" : $"{failures} failed assertion(s) across {rows} row(s).");
return failures == 0 ? 0 : 1;

string CraveHead()
{
    var git = System.Diagnostics.Process.Start(new ProcessStartInfo("git", ["rev-parse", "HEAD"])
    {
        WorkingDirectory = Path.GetDirectoryName(installerPath)!,
        RedirectStandardOutput = true,
    })!;
    var head = git.StandardOutput.ReadToEnd().Trim();
    git.WaitForExit();
    return head;
}

void Row(string name, Action<Harness> body)
{
    rows++;
    using var harness = new Harness(installerPath);
    try
    {
        body(harness);
    }
    catch (Exception exception)
    {
        harness.Failures.Add($"threw {exception.GetType().Name}: {exception.Message}");
    }

    foreach (var failure in harness.Failures)
        Console.WriteLine($"FAIL {name}: {failure}");
    if (harness.Failures.Count == 0)
        Console.WriteLine($"ok   {name}");
    failures += harness.Failures.Count;
}

static string Sha256(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

internal sealed record ProcessResult(int ExitCode, string Output);

internal sealed class Harness(string installerPath) : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("crave-tests-").FullName;
    private int _next;

    public List<string> Failures { get; } = [];

    // A Crave source holds crave.cs at its root; the installer refuses one that does not.
    public SourceRepository Source(Dictionary<string, string> files, bool isCrave = true)
    {
        var source = new SourceRepository(Path.Combine(_root, $"source{_next++}"));
        source.Commit(isCrave ? new(files) { ["crave.cs"] = "// Crave's installer\n" } : files);
        return source;
    }

    public string Target(Dictionary<string, string>? files = null)
    {
        var target = Path.Combine(_root, $"target{_next++}");
        Directory.CreateDirectory(target);
        foreach (var (path, content) in files ?? [])
        {
            var full = Path.Combine(target, path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, content);
        }

        return target;
    }

    public ProcessResult Install(SourceRepository source, string target, params string[] extra) =>
        Run(["install", "--source", source.Root, "--target", target, .. extra]);

    public ProcessResult Run(params string[] arguments) =>
        Process("dotnet", _root, ["run", installerPath, "--", .. arguments]);

    // The project's own check, run from the project's root as a contributor would.
    public ProcessResult RunInstalledCheck(string target) =>
        Process("dotnet", target, ["run", Path.Combine(target, ".agents/crave/check.cs")]);

    public JsonObject? Lock(string target)
    {
        var path = Path.Combine(target, ".crave.lock");
        return File.Exists(path) ? JsonNode.Parse(File.ReadAllText(path)) as JsonObject : null;
    }

    public void ExitCode(ProcessResult result, int expected)
    {
        if (result.ExitCode != expected)
            Failures.Add($"expected exit {expected}, got {result.ExitCode}; output:\n{result.Output.TrimEnd()}");
    }

    public void OutputContains(ProcessResult result, string text)
    {
        if (!result.Output.Contains(text, StringComparison.Ordinal))
            Failures.Add($"expected output to mention {text}; output:\n{result.Output.TrimEnd()}");
    }

    public void FileEquals(string target, string path, string expected)
    {
        var full = Path.Combine(target, path);
        if (!File.Exists(full))
            Failures.Add($"expected {path} to exist");
        else if (File.ReadAllText(full) != expected)
            Failures.Add($"expected {path} to hold {Escape(expected)}, got {Escape(File.ReadAllText(full))}");
    }

    public void Missing(string target, string path)
    {
        if (File.Exists(Path.Combine(target, path)))
            Failures.Add($"expected {path} not to exist");
    }

    public void Equal<T>(string what, T actual, T expected)
    {
        if (!EqualityComparer<T>.Default.Equals(actual, expected))
            Failures.Add($"{what}: expected {expected?.ToString() ?? "null"}, got {actual?.ToString() ?? "null"}");
    }

    // Git writes its objects read-only, which Windows refuses to delete until the flag is cleared.
    // Cleanup is best effort: a leftover temp directory must not fail the run.
    public void Dispose()
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
                File.SetAttributes(file, FileAttributes.Normal);
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
    }

    private static string Escape(string text) => text.Replace("\r", "\\r").Replace("\n", "\\n");

    internal static ProcessResult Process(string fileName, string workingDirectory, IEnumerable<string> arguments)
    {
        var start = new ProcessStartInfo(fileName)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);

        using var process = System.Diagnostics.Process.Start(start)!;
        var stderr = process.StandardError.ReadToEndAsync();
        var stdout = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return new ProcessResult(process.ExitCode, stdout + stderr.Result);
    }
}

internal sealed class SourceRepository
{
    public SourceRepository(string root)
    {
        Root = root;
        Directory.CreateDirectory(root);
        Git("init", "--quiet");
        Git("config", "user.name", "Crave Tests");
        Git("config", "user.email", "crave-tests@example.invalid");
        Git("config", "core.autocrlf", "false");
    }

    public string Root { get; }

    public string Head => Git("rev-parse", "HEAD").Output.Trim();

    public void Write(string path, string content) => WriteBytes(path, Encoding.UTF8.GetBytes(content));

    public void WriteBytes(string path, byte[] content)
    {
        var full = Path.Combine(Root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, content);
    }

    public void Commit(Dictionary<string, string> files)
    {
        foreach (var (path, content) in files)
            Write(path, content);
        Git("add", "--all");
        Git("commit", "--quiet", "--allow-empty", "-m", "change");
    }

    public void Remove(string path)
    {
        Git("rm", "--quiet", path);
        Git("commit", "--quiet", "-m", "remove");
    }

    private ProcessResult Git(params string[] arguments)
    {
        var result = Harness.Process("git", Root, arguments);
        if (result.ExitCode != 0)
            throw new InvalidOperationException($"git {string.Join(' ', arguments)} failed: {result.Output}");
        return result;
    }
}
