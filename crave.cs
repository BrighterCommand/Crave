#nullable enable
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

// Crave's installer. It copies Crave's tooling into a target repository, where the files are
// committed, and records what it installed in the target's .crave.lock: the Crave commit, the
// agents, and a sha256 per file. A re-install never overwrites a file edited since the last install;
// it reports the drift and writes nothing. See specs/PLAN.md, Architecture 5.
//
//   dotnet run crave.cs -- install --target <repo> [--source <crave>] [--agents claude] [--force]
//   dotnet run crave.cs -- check --target <repo>
//
// The source defaults to the repository holding this crave.cs, wherever it is run from. A source
// must be a Crave checkout (crave.cs at its HEAD), and the target must not be the source: a
// project taken as its own source has no contract stubs, so install would strip its Crave sections.
//
// install  plans every change first and applies it only when no file conflicts (or --force).
//          It installs the content of the source's HEAD commit, never uncommitted edits.
// check    runs Crave's copy of .agents/crave/check.cs, the check installed into each project,
//          against the target: files, Crave sections and the contract, as .crave.lock records them.
//
// released.txt, in Crave's root, lists paths Crave once shipped and has handed to the projects
// (one per line, # for comments; a trailing / or a bare directory covers everything under it).
// When Crave stops shipping such a file, install keeps it in the target and drops it from the lock,
// even if the project edited it: it is the project's file now.
//
// contract/agent_instructions/, in Crave's root, holds a stub for each file of the
// .agent_instructions contract, and contract/root/ a stub for each contract file at the
// repository's root, AGENTS.md and CLAUDE.md (see contract/README.md). install creates any contract file the
// target lacks from its stub. Contract files are the project's, so they are not in the lock's
// files, and install never overwrites one. A stub may hold Crave sections, between
// `<!-- crave:begin <name> -->` and `<!-- crave:end <name> -->` lines: those are Crave's, and the
// lock records a hash for each under "sections" (Architecture 12 in specs/PLAN.md). In a contract
// file that has been adopted (it has Crave markers, or a lock entry), install updates, inserts,
// restores and removes Crave sections with the rules it uses for whole files, and never touches the
// text around them. A file with neither is reported as not adopted and left alone. check verifies
// the Crave sections the lock records.
//
// contract/required_headings.txt lists the headings skills cite in contract files
// (`<file>: <heading>`). install records every contract file, with its required headings, in the
// lock under "contract", so the project's check can verify them without Crave.
//
// Exit codes: 0 ok, 1 drift or conflict, 2 usage error.

const int Ok = 0;
const int Drift = 1;
const int Usage = 2;
const string ContractTarget = ".agent_instructions";
(string Stubs, string Target)[] contractRoots = [("contract/agent_instructions", ContractTarget + "/"), ("contract/root", "")];
const string RequiredHeadings = "contract/required_headings.txt";
const string ProjectCheck = ".agents/crave/check.cs";

string[] managedDirectories = [".claude/commands", ".claude/flows", ".claude/test-fixtures", ".agents/crave"];
string[] supportedAgents = ["claude"];

Options options;
try
{
    options = Options.Parse(args, supportedAgents);
}
catch (UsageException exception)
{
    Console.Error.WriteLine($"crave: {exception.Message}");
    Console.Error.WriteLine("usage: crave install --target <repo> [--source <crave>] [--agents claude] [--force]");
    Console.Error.WriteLine("       crave check --target <repo>");
    return Usage;
}

try
{
    return options.Command == "install" ? Install(options) : Check(options);
}
catch (UsageException exception)
{
    Console.Error.WriteLine($"crave: {exception.Message}");
    return Usage;
}

string InstallerDirectory() =>
    AppContext.GetData("EntryPointFileDirectoryPath") as string ?? Directory.GetCurrentDirectory();

bool SamePath(string left, string right) =>
    string.Equals(Path.GetFullPath(left).TrimEnd(Path.DirectorySeparatorChar),
        Path.GetFullPath(right).TrimEnd(Path.DirectorySeparatorChar),
        OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);

int Install(Options options)
{
    var source = Git.TopLevel(options.Source ?? InstallerDirectory());
    var commit = Git.Run(source, "rev-parse", "HEAD").Trim();
    if (Git.ReadTree(source, "HEAD", ["crave.cs"]).Count == 0)
        throw new UsageException($"source {source} is not a Crave checkout: its HEAD has no crave.cs");
    if (SamePath(source, Git.TopLevelOrSelf(options.Target)))
        throw new UsageException($"target {options.Target} is the source repository; run the installer from a Crave checkout with --target <project>");
    var wanted = Git.ReadTree(source, "HEAD", managedDirectories);
    var previous = LockFile.Read(options.Target);
    var released = Git.ReadReleased(source, "HEAD");
    var templates = contractRoots
        .SelectMany(root => Git.ReadTree(source, "HEAD", [root.Stubs])
            .Select(pair => (Path: root.Target + pair.Key[(root.Stubs.Length + 1)..], Content: pair.Value)))
        .ToDictionary(pair => pair.Path, pair => pair.Content, StringComparer.Ordinal);
    var contracts = templates.Keys.Union(previous.Sections.Keys)
        .Order(StringComparer.Ordinal)
        .Select(path => ContractPlan.Make(options.Target, path, templates.GetValueOrDefault(path),
            previous.Sections.GetValueOrDefault(path), options.Force))
        .ToList();
    var stubs = contracts.Where(contract => contract.Created).ToList();

    var malformed = contracts.Where(contract => contract.Error is not null).ToList();
    if (malformed.Count > 0)
    {
        foreach (var contract in malformed)
            Console.WriteLine($"! {contract.Path}: {contract.Error}; fix the markers by hand (--force cannot)");
        Console.WriteLine($"crave: {malformed.Count} contract file(s) have malformed Crave markers; nothing written.");
        return Drift;
    }

    var plan = new List<Change>();
    foreach (var (path, content) in wanted)
    {
        var wantedHash = ContentHash(content);
        var actualHash = HashOf(options.Target, path);
        previous.Files.TryGetValue(path, out var lockedHash);

        if (actualHash == wantedHash)
            plan.Add(new(path, ChangeKind.Unchanged, content));
        else if (actualHash is null)
            plan.Add(new(path, ChangeKind.Add, content));
        else if (actualHash == lockedHash)
            plan.Add(new(path, ChangeKind.Update, content));
        else
            plan.Add(new(path, ChangeKind.Conflict, content,
                lockedHash is null ? "exists and differs from Crave's copy" : "edited since the last install"));
    }

    foreach (var (path, lockedHash) in previous.Files)
    {
        if (wanted.ContainsKey(path))
            continue;
        var actualHash = HashOf(options.Target, path);
        if (actualHash is null)
            plan.Add(new(path, ChangeKind.Forget, null));
        else if (IsReleased(path, released))
            plan.Add(new(path, ChangeKind.Release, null));
        else if (actualHash == lockedHash)
            plan.Add(new(path, ChangeKind.Remove, null));
        else
            plan.Add(new(path, ChangeKind.Conflict, null, "dropped by Crave but edited since the last install"));
    }

    var conflicts = plan.Where(change => change.Kind == ChangeKind.Conflict).ToList();
    var sectionConflicts = contracts.SelectMany(contract => contract.Conflicts).ToList();
    if ((conflicts.Count > 0 || sectionConflicts.Count > 0) && !options.Force)
    {
        foreach (var conflict in conflicts)
            Console.WriteLine($"! {conflict.Path}: {conflict.Reason}");
        foreach (var conflict in sectionConflicts)
            Console.WriteLine($"! {conflict}");
        Console.WriteLine($"crave: {conflicts.Count + sectionConflicts.Count} file(s) or Crave section(s) would lose local edits; nothing written.");
        Console.WriteLine("crave: move the edits into Crave or the project's .agent_instructions, or re-run with --force.");
        return Drift;
    }

    foreach (var change in plan.OrderBy(change => change.Path, StringComparer.Ordinal))
    {
        switch (change.Kind)
        {
            case ChangeKind.Add:
            case ChangeKind.Update:
                WriteFile(options.Target, change.Path, change.Content!);
                Console.WriteLine($"{(change.Kind == ChangeKind.Add ? '+' : '~')} {change.Path}");
                break;
            case ChangeKind.Conflict when change.Content is not null:
                WriteFile(options.Target, change.Path, change.Content);
                Console.WriteLine($"~ {change.Path} (forced: {change.Reason})");
                break;
            case ChangeKind.Release:
                Console.WriteLine($"= {change.Path} (released to the project: kept, no longer managed)");
                break;
            case ChangeKind.Remove:
            case ChangeKind.Conflict:
                RemoveFile(options.Target, change.Path);
                Console.WriteLine(change.Kind == ChangeKind.Remove ? $"- {change.Path}" : $"- {change.Path} (forced: {change.Reason})");
                break;
        }
    }

    foreach (var contract in contracts)
    {
        if (contract.Content is not null)
            WriteFile(options.Target, contract.Path, contract.Content);
        if (contract.Created)
            Console.WriteLine($"+ {contract.Path} (contract stub: the project's to fill in; never overwritten)");
        foreach (var message in contract.Messages)
            Console.WriteLine(message);
    }

    var files = wanted.ToDictionary(pair => pair.Key, pair => ContentHash(pair.Value), StringComparer.Ordinal);
    var sections = contracts.Where(contract => contract.Locked.Count > 0)
        .ToDictionary(contract => contract.Path, contract => (IReadOnlyDictionary<string, string>)contract.Locked, StringComparer.Ordinal);
    var required = Git.ReadLines(source, "HEAD", RequiredHeadings)
        .Select(line => line.Split(':', 2, StringSplitOptions.TrimEntries))
        .Select(parts => parts.Length == 2 ? (File: ContractTarget + "/" + parts[0], Heading: parts[1])
            : throw new UsageException($"{RequiredHeadings}: '{string.Join(':', parts)}' is not '<file>: <heading>'"))
        .ToList();
    var contractHeadings = templates.Keys.ToDictionary(
        path => path,
        path => (IReadOnlyList<string>)required.Where(entry => entry.File == path).Select(entry => entry.Heading).ToList(),
        StringComparer.Ordinal);
    LockFile.Write(options.Target, new LockFile(commit, options.Agents, files, sections, contractHeadings));

    int Count(ChangeKind kind) => plan.Count(change => change.Kind == kind);
    Console.WriteLine(
        $"crave: installed {commit[..12]} into {options.Target}: {Count(ChangeKind.Add)} added, " +
        $"{Count(ChangeKind.Update) + (options.Force ? conflicts.Count(c => c.Content is not null) : 0)} updated, " +
        $"{Count(ChangeKind.Remove) + (options.Force ? conflicts.Count(c => c.Content is null) : 0)} removed, " +
        $"{Count(ChangeKind.Unchanged)} unchanged, {Count(ChangeKind.Release)} released, " +
        $"{stubs.Count} contract stub(s) created, {contracts.Sum(contract => contract.Changed)} Crave section change(s).");
    return Ok;
}

// One implementation: run Crave's own copy of the check that install puts into each project.
int Check(Options options)
{
    var craveRoot = Path.GetDirectoryName(AppContext.GetData("EntryPointFilePath") as string)
        ?? throw new UsageException("cannot tell where crave.cs is, so cannot find the check");
    var start = new ProcessStartInfo("dotnet") { UseShellExecute = false };
    foreach (var argument in new[] { "run", Path.Combine(craveRoot, ProjectCheck), "--", "--target", options.Target })
        start.ArgumentList.Add(argument);
    using var process = Process.Start(start)!;
    process.WaitForExit();
    return process.ExitCode;
}

// The hash in .crave.lock. Text is hashed with CRLF normalised to LF, so a Windows checkout (where
// git writes CRLF under `text=auto`) hashes the same as Linux and macOS. A file is text, as git
// decides, when its first 8000 bytes hold no NUL; binary files are hashed as they are.
static string ContentHash(byte[] content) => Hashing.Of(content);

static bool IsReleased(string path, IReadOnlyList<string> released) =>
    released.Any(entry => path == entry.TrimEnd('/') || path.StartsWith(entry.TrimEnd('/') + "/", StringComparison.Ordinal));

static string? HashOf(string root, string path)
{
    var full = Path.Combine(root, path);
    return File.Exists(full) ? ContentHash(File.ReadAllBytes(full)) : null;
}

static void WriteFile(string root, string path, byte[] content)
{
    var full = Path.Combine(root, path);
    Directory.CreateDirectory(Path.GetDirectoryName(full)!);
    var temporary = full + ".crave-tmp";
    File.WriteAllBytes(temporary, content);
    File.Move(temporary, full, overwrite: true);
}

static void RemoveFile(string root, string path)
{
    var full = Path.Combine(root, path);
    File.Delete(full);
    var rootFull = Path.GetFullPath(root);
    for (var directory = Path.GetDirectoryName(full);
         directory is not null && Path.GetFullPath(directory) != rootFull && !Directory.EnumerateFileSystemEntries(directory).Any();
         directory = Path.GetDirectoryName(directory))
        Directory.Delete(directory);
}

internal enum ChangeKind { Unchanged, Add, Update, Remove, Forget, Release, Conflict }

internal sealed record Change(string Path, ChangeKind Kind, byte[]? Content, string? Reason = null);

internal sealed class UsageException(string message) : Exception(message);

internal sealed record Options(string Command, string Target, string? Source, IReadOnlyList<string> Agents, bool Force)
{
    public static Options Parse(string[] args, string[] supportedAgents)
    {
        if (args.Length == 0)
            throw new UsageException("no command given");
        var command = args[0];
        if (command is not ("install" or "check"))
            throw new UsageException($"unknown command '{command}'");

        string? target = null;
        string? source = null;
        List<string> agents = ["claude"];
        var force = false;
        for (var i = 1; i < args.Length; i++)
        {
            string Value() => i + 1 < args.Length ? args[++i] : throw new UsageException($"{args[i]} needs a value");
            switch (args[i])
            {
                case "--target": target = Value(); break;
                case "--source" when command == "install": source = Value(); break;
                case "--agents" when command == "install":
                    agents = Value().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToList();
                    break;
                case "--force" when command == "install": force = true; break;
                default: throw new UsageException($"unknown option '{args[i]}' for {command}");
            }
        }

        if (target is null)
            throw new UsageException("--target is required");
        if (!Directory.Exists(target))
            throw new UsageException($"target {target} is not a directory");
        var unsupported = agents.Where(agent => !supportedAgents.Contains(agent)).ToList();
        if (agents.Count == 0 || unsupported.Count > 0)
            throw new UsageException($"unsupported agent(s): {string.Join(", ", unsupported)}; supported: {string.Join(", ", supportedAgents)}");

        return new Options(command, Path.GetFullPath(target), source, agents, force);
    }
}

internal sealed record LockFile(
    string Commit,
    IReadOnlyList<string> Agents,
    IReadOnlyDictionary<string, string> Files,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Sections,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Contract)
{
    private const string Name = ".crave.lock";
    private const string HashMethod = "sha256, text normalised to LF";

    public static LockFile Read(string target)
    {
        var path = Path.Combine(target, Name);
        if (!File.Exists(path))
            return new LockFile("", [], new Dictionary<string, string>(StringComparer.Ordinal),
                new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal),
                new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal));
        try
        {
            var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            var method = root["hash"]?.GetValue<string>();
            if (method != HashMethod)
                throw new UsageException($"{path} uses hash method '{method}'; this installer understands '{HashMethod}'");
            var files = root["files"]!.AsObject()
                .ToDictionary(pair => pair.Key, pair => pair.Value!.GetValue<string>(), StringComparer.Ordinal);
            var agents = root["agents"]!.AsArray().Select(agent => agent!.GetValue<string>()).ToList();
            // A lock written before Crave sections existed has no "sections".
            var sections = (root["sections"]?.AsObject() ?? [])
                .ToDictionary(
                    file => file.Key,
                    file => (IReadOnlyDictionary<string, string>)file.Value!.AsObject()
                        .ToDictionary(section => section.Key, section => section.Value!.GetValue<string>(), StringComparer.Ordinal),
                    StringComparer.Ordinal);
            var contract = (root["contract"]?.AsObject() ?? [])
                .ToDictionary(
                    file => file.Key,
                    file => (IReadOnlyList<string>)file.Value!.AsArray().Select(heading => heading!.GetValue<string>()).ToList(),
                    StringComparer.Ordinal);
            return new LockFile(root["crave"]!["commit"]!.GetValue<string>(), agents, files, sections, contract);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or NullReferenceException)
        {
            throw new UsageException($"{path} is not a valid Crave lock file: {exception.Message}");
        }
    }

    // Stable output: sorted paths, two-space indent, LF line ends, no timestamps, so a re-install
    // with nothing changed rewrites the same bytes.
    public static void Write(string target, LockFile lockFile)
    {
        var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true, NewLine = "\n" }))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("crave");
            writer.WriteString("commit", lockFile.Commit);
            writer.WriteEndObject();
            writer.WriteString("hash", HashMethod);
            writer.WriteStartArray("agents");
            foreach (var agent in lockFile.Agents.Order(StringComparer.Ordinal))
                writer.WriteStringValue(agent);
            writer.WriteEndArray();
            writer.WriteStartObject("files");
            foreach (var (path, hash) in lockFile.Files.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                writer.WriteString(path, hash);
            writer.WriteEndObject();
            writer.WriteStartObject("sections");
            foreach (var (path, sections) in lockFile.Sections.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                writer.WriteStartObject(path);
                foreach (var (name, hash) in sections.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                    writer.WriteString(name, hash);
                writer.WriteEndObject();
            }

            writer.WriteEndObject();
            writer.WriteStartObject("contract");
            foreach (var (path, headings) in lockFile.Contract.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                writer.WriteStartArray(path);
                foreach (var heading in headings)
                    writer.WriteStringValue(heading);
                writer.WriteEndArray();
            }

            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        buffer.WriteByte((byte)'\n');
        File.WriteAllBytes(Path.Combine(target, Name), buffer.ToArray());
    }
}

// A contract file as lines, with its Crave sections found. Lines carry no terminator; the file's
// line ending (LF or CRLF) and whether it ends with one are kept, so writing it back changes only
// the lines that were changed.
internal sealed record CraveSection(string Name, int Start, int End);

internal sealed class Document
{
    private static readonly Regex Begin = new(@"^<!-- crave:begin ([a-z0-9][a-z0-9-]*) -->$");
    private static readonly Regex End = new(@"^<!-- crave:end ([a-z0-9][a-z0-9-]*) -->$");

    private Document(List<string> lines, string newLine, bool finalNewLine)
    {
        Lines = lines;
        NewLine = newLine;
        FinalNewLine = finalNewLine;
    }

    public List<string> Lines { get; }
    public string NewLine { get; }
    public bool FinalNewLine { get; }
    public List<CraveSection> Sections { get; } = [];
    public string? Error { get; private set; }

    public static Document Parse(byte[] content)
    {
        var text = Encoding.UTF8.GetString(content);
        var finalNewLine = text.EndsWith('\n');
        var lines = text.Split('\n').Select(line => line.TrimEnd('\r')).ToList();
        if (finalNewLine)
            lines.RemoveAt(lines.Count - 1);
        var document = new Document(lines, text.Contains("\r\n") ? "\r\n" : "\n", finalNewLine || text.Length == 0);
        document.FindSections();
        return document;
    }

    public CraveSection? Find(string name) => Sections.FirstOrDefault(section => section.Name == name);

    public IEnumerable<string> LinesOf(CraveSection section) => Lines.Skip(section.Start).Take(section.End - section.Start + 1);

    // The section's text with LF line ends, which is what the lock's hash is taken over.
    public byte[] TextOf(CraveSection section) => Encoding.UTF8.GetBytes(string.Join("\n", LinesOf(section)) + "\n");

    public bool InSection(int line) => Sections.Any(section => line >= section.Start && line <= section.End);

    public byte[] ToBytes()
    {
        var text = string.Join(NewLine, Lines) + (FinalNewLine && Lines.Count > 0 ? NewLine : "");
        return Encoding.UTF8.GetBytes(text);
    }

    public void Replace(CraveSection section, IReadOnlyList<string> lines)
    {
        Lines.RemoveRange(section.Start, section.End - section.Start + 1);
        Lines.InsertRange(section.Start, lines);
        FindSections();
    }

    public void Remove(CraveSection section)
    {
        Lines.RemoveRange(section.Start, section.End - section.Start + 1);
        FindSections();
    }

    public void Insert(int at, IReadOnlyList<string> lines)
    {
        Lines.InsertRange(at, lines);
        FindSections();
    }

    private void FindSections()
    {
        Sections.Clear();
        Error = null;
        string? open = null;
        var start = 0;
        for (var i = 0; i < Lines.Count; i++)
        {
            var begin = Begin.Match(Lines[i]);
            var end = End.Match(Lines[i]);
            if (begin.Success)
            {
                if (open is not null)
                {
                    Error = $"Crave section '{begin.Groups[1].Value}' begins inside '{open}' (line {i + 1})";
                    return;
                }

                if (Find(begin.Groups[1].Value) is not null)
                {
                    Error = $"Crave section '{begin.Groups[1].Value}' appears twice (line {i + 1})";
                    return;
                }

                open = begin.Groups[1].Value;
                start = i;
            }
            else if (end.Success)
            {
                if (open != end.Groups[1].Value)
                {
                    Error = $"crave:end {end.Groups[1].Value} at line {i + 1} does not close {(open is null ? "an open section" : $"'{open}'")}";
                    return;
                }

                Sections.Add(new CraveSection(open, start, i));
                open = null;
            }
        }

        if (open is not null)
            Error = $"Crave section '{open}' has no crave:end";
    }
}

// What install does to one contract file: create it from its stub, or bring its Crave sections in
// line with the stub's. Content is the new file, or null when nothing changes.
internal sealed class ContractPlan
{
    private ContractPlan(string path) => Path = path;

    public string Path { get; }
    public bool Created { get; private set; }
    public byte[]? Content { get; private set; }
    public string? Error { get; private set; }
    public List<string> Conflicts { get; } = [];
    public List<string> Messages { get; } = [];
    public int Changed { get; private set; }
    public Dictionary<string, string> Locked { get; } = new(StringComparer.Ordinal);

    public static ContractPlan Make(string target, string path, byte[]? template, IReadOnlyDictionary<string, string>? locked, bool force)
    {
        var plan = new ContractPlan(path);
        var stub = template is null ? null : Document.Parse(template);
        if (stub?.Error is not null)
            throw new UsageException($"Crave's stub for {path} is malformed: {stub.Error}");

        var full = System.IO.Path.Combine(target, path);
        if (!File.Exists(full))
        {
            if (template is null)
                return plan; // Crave dropped the stub and the project deleted the file: the lock forgets it.
            plan.Created = true;
            plan.Content = template;
            foreach (var section in stub!.Sections)
                plan.Locked[section.Name] = Hashing.Of(stub.TextOf(section));
            return plan;
        }

        var document = Document.Parse(File.ReadAllBytes(full));
        if (document.Error is not null)
        {
            plan.Error = document.Error;
            return plan;
        }

        var wanted = stub?.Sections ?? [];
        if (locked is null && document.Sections.Count == 0)
        {
            if (wanted.Count > 0)
                plan.Messages.Add($"= {path} (not adopted: it has no Crave sections; adopt it to receive them)");
            return plan;
        }

        foreach (var section in wanted)
            plan.Reconcile(document, stub!, section, locked, force);

        foreach (var (name, lockedHash) in locked ?? new Dictionary<string, string>())
        {
            if (wanted.Any(section => section.Name == name))
                continue;
            var present = document.Find(name);
            if (present is null)
                continue;
            if (Hashing.Of(document.TextOf(present)) != lockedHash)
            {
                plan.Conflicts.Add($"{path} § {name}: dropped by Crave but edited since the last install");
                if (!force)
                    continue;
            }

            document.Remove(present);
            plan.Note($"- {path} § {name}");
        }

        if (plan.Changed > 0)
            plan.Content = document.ToBytes();
        return plan;
    }

    private void Reconcile(Document document, Document stub, CraveSection section, IReadOnlyDictionary<string, string>? locked, bool force)
    {
        var wantedHash = Hashing.Of(stub.TextOf(section));
        Locked[section.Name] = wantedHash;
        var wantedLines = stub.LinesOf(section).ToList();
        string? lockedHash = null;
        locked?.TryGetValue(section.Name, out lockedHash);

        var present = document.Find(section.Name);
        if (present is null)
        {
            document.Insert(InsertionPoint(document, stub, section, out var blankBefore, out var blankAfter),
                [.. blankBefore ? [""] : Array.Empty<string>(), .. wantedLines, .. blankAfter ? [""] : Array.Empty<string>()]);
            Note(lockedHash is null ? $"+ {Path} § {section.Name}" : $"+ {Path} § {section.Name} (restored: it had been deleted)");
            return;
        }

        var actualHash = Hashing.Of(document.TextOf(present));
        if (actualHash == wantedHash)
            return;
        if (actualHash != lockedHash)
        {
            Conflicts.Add($"{Path} § {section.Name}: " + (lockedHash is null ? "differs from Crave's" : "edited since the last install"));
            if (!force)
                return;
        }

        document.Replace(present, wantedLines);
        Note($"~ {Path} § {section.Name}");
    }

    // Where a missing Crave section goes: after the heading that precedes it in the stub, if the
    // file has that heading outside any Crave section; else after the Crave section that precedes
    // it in the stub; else at the end. A blank line separates it from text around it.
    private static int InsertionPoint(Document document, Document stub, CraveSection section, out bool blankBefore, out bool blankAfter)
    {
        var at = document.Lines.Count;
        var heading = Enumerable.Range(0, section.Start).Reverse()
            .Where(line => !stub.InSection(line) && stub.Lines[line].StartsWith('#'))
            .Select(line => stub.Lines[line])
            .FirstOrDefault();
        var headingLine = heading is null ? -1 : Enumerable.Range(0, document.Lines.Count)
            .FirstOrDefault(line => document.Lines[line] == heading && !document.InSection(line), -1);
        var previous = stub.Sections.TakeWhile(other => other != section).Select(other => document.Find(other.Name)).LastOrDefault(found => found is not null);

        if (headingLine >= 0)
            at = headingLine + 1 < document.Lines.Count && document.Lines[headingLine + 1].Length == 0 ? headingLine + 2 : headingLine + 1;
        else if (previous is not null)
            at = previous.End + 1;

        blankBefore = at > 0 && document.Lines[at - 1].Length > 0;
        blankAfter = at < document.Lines.Count && document.Lines[at].Length > 0;
        return at;
    }

    private void Note(string message)
    {
        Messages.Add(message);
        Changed++;
    }
}

internal static class Git
{
    public static string TopLevel(string directory)
    {
        if (!Directory.Exists(directory))
            throw new UsageException($"source {directory} is not a directory");
        try
        {
            return Run(directory, "rev-parse", "--show-toplevel").Trim();
        }
        catch (InvalidOperationException)
        {
            throw new UsageException($"source {directory} is not a git repository");
        }
    }

    // The repository's top level when the directory is inside one, otherwise the directory itself.
    public static string TopLevelOrSelf(string directory)
    {
        try
        {
            return Run(directory, "rev-parse", "--show-toplevel").Trim();
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception or DirectoryNotFoundException)
        {
            return directory;
        }
    }

    // Path -> content for every file under the given directories in a commit, read from git's
    // objects so the bytes are the committed ones whatever the checkout's line-ending settings.
    public static SortedDictionary<string, byte[]> ReadTree(string repository, string commit, IEnumerable<string> directories)
    {
        var listing = Run(repository, ["ls-tree", "-r", "-z", "--full-tree", commit, "--", .. directories]);
        var entries = new List<(string Path, string Id)>();
        foreach (var record in listing.Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            var tab = record.IndexOf('\t');
            var fields = record[..tab].Split(' ');
            var path = record[(tab + 1)..];
            if (fields[1] != "blob" || fields[0] is not ("100644" or "100755"))
                throw new UsageException($"{path} in the source is a {fields[1]} with mode {fields[0]}; Crave installs only regular files");
            entries.Add((path, fields[2]));
        }

        var contents = CatFileBatch(repository, entries.Select(entry => entry.Id).ToList());
        var tree = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        for (var i = 0; i < entries.Count; i++)
            tree[entries[i].Path] = contents[i];
        return tree;
    }

    public static IReadOnlyList<string> ReadReleased(string repository, string commit) =>
        ReadLines(repository, commit, "released.txt");

    // The non-blank, non-comment lines of a file in a commit; none if the file is absent.
    public static IReadOnlyList<string> ReadLines(string repository, string commit, string path)
    {
        string text;
        try
        {
            text = Run(repository, "show", $"{commit}:{path}");
        }
        catch (InvalidOperationException)
        {
            return [];
        }

        return text.Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .ToList();
    }

    public static string Run(string directory, params string[] arguments)
    {
        var start = Start(directory, arguments, redirectInput: false);
        using var process = Process.Start(start)!;
        var stderr = process.StandardError.ReadToEndAsync();
        var stdout = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"git {string.Join(' ', arguments)} failed: {stderr.Result.Trim()}");
        return stdout;
    }

    private static List<byte[]> CatFileBatch(string directory, IReadOnlyList<string> ids)
    {
        var start = Start(directory, ["cat-file", "--batch"], redirectInput: true);
        using var process = Process.Start(start)!;
        var writer = Task.Run(() =>
        {
            foreach (var id in ids)
                process.StandardInput.Write(id + "\n");
            process.StandardInput.Close();
        });

        var output = process.StandardOutput.BaseStream;
        var contents = new List<byte[]>(ids.Count);
        foreach (var id in ids)
        {
            var header = ReadLine(output).Split(' ');
            if (header.Length != 3 || header[1] != "blob")
                throw new InvalidOperationException($"git cat-file returned '{string.Join(' ', header)}' for {id}");
            var content = new byte[int.Parse(header[2])];
            output.ReadExactly(content);
            output.ReadByte(); // the LF after each object
            contents.Add(content);
        }

        writer.Wait();
        process.WaitForExit();
        return contents;
    }

    private static string ReadLine(Stream stream)
    {
        var bytes = new List<byte>();
        int next;
        while ((next = stream.ReadByte()) is not -1 and not '\n')
            bytes.Add((byte)next);
        return Encoding.UTF8.GetString(bytes.ToArray());
    }

    private static ProcessStartInfo Start(string directory, IEnumerable<string> arguments, bool redirectInput)
    {
        var start = new ProcessStartInfo("git")
        {
            WorkingDirectory = directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = redirectInput,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        return start;
    }
}

internal static class Hashing
{
    public static string Of(byte[] content)
    {
        var isBinary = content.AsSpan(0, Math.Min(content.Length, 8000)).Contains((byte)0);
        if (!isBinary && content.AsSpan().IndexOf("\r\n"u8) >= 0)
        {
            var normalised = new MemoryStream(content.Length);
            for (var i = 0; i < content.Length; i++)
            {
                if (content[i] == (byte)'\r' && i + 1 < content.Length && content[i + 1] == (byte)'\n')
                    continue;
                normalised.WriteByte(content[i]);
            }

            content = normalised.ToArray();
        }

        return Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();
    }
}
