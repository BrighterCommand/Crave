#nullable enable
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

// Crave's installer. It copies Crave's tooling into a target repository, where the files are
// committed, and records what it installed in the target's .crave.lock: the Crave commit, the
// agents, and a sha256 per file. A re-install never overwrites a file edited since the last install;
// it reports the drift and writes nothing. See specs/PLAN.md, Architecture 5.
//
//   dotnet run crave.cs -- install --target <repo> [--source <crave>] [--agents claude] [--force]
//   dotnet run crave.cs -- check --target <repo>
//
// install  plans every change first and applies it only when no file conflicts (or --force).
//          It installs the content of the source's HEAD commit, never uncommitted edits.
// check    compares the target's managed files with .crave.lock; for CI.
//
// released.txt, in Crave's root, lists paths Crave once shipped and has handed to the projects
// (one per line, # for comments; a trailing / or a bare directory covers everything under it).
// When Crave stops shipping such a file, install keeps it in the target and drops it from the lock,
// even if the project edited it: it is the project's file now.
//
// contract/agent_instructions/, in Crave's root, holds a stub for each file of the
// .agent_instructions contract (see contract/README.md). install creates any contract file the
// target lacks from its stub and never touches one that exists, even with --force. Contract files
// are the project's, so they are never in the lock and check ignores them.
//
// Exit codes: 0 ok, 1 drift or conflict, 2 usage error.

const int Ok = 0;
const int Drift = 1;
const int Usage = 2;
const string LockFileName = ".crave.lock";
const string ContractStubs = "contract/agent_instructions";
const string ContractTarget = ".agent_instructions";

string[] managedDirectories = [".claude/commands", ".claude/flows", ".claude/test-fixtures"];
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

int Install(Options options)
{
    var source = Git.TopLevel(options.Source ?? Directory.GetCurrentDirectory());
    var commit = Git.Run(source, "rev-parse", "HEAD").Trim();
    var wanted = Git.ReadTree(source, "HEAD", managedDirectories);
    var previous = LockFile.Read(options.Target);
    var released = Git.ReadReleased(source, "HEAD");
    var stubs = Git.ReadTree(source, "HEAD", [ContractStubs])
        .Select(pair => (Path: ContractTarget + pair.Key[ContractStubs.Length..], Content: pair.Value))
        .Where(stub => !File.Exists(Path.Combine(options.Target, stub.Path)))
        .ToList();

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
    if (conflicts.Count > 0 && !options.Force)
    {
        foreach (var conflict in conflicts)
            Console.WriteLine($"! {conflict.Path}: {conflict.Reason}");
        Console.WriteLine($"crave: {conflicts.Count} file(s) would lose local edits; nothing written.");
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

    foreach (var stub in stubs)
    {
        WriteFile(options.Target, stub.Path, stub.Content);
        Console.WriteLine($"+ {stub.Path} (contract stub: the project's to fill in; never overwritten)");
    }

    var files = wanted.ToDictionary(pair => pair.Key, pair => ContentHash(pair.Value), StringComparer.Ordinal);
    LockFile.Write(options.Target, new LockFile(commit, options.Agents, files));

    int Count(ChangeKind kind) => plan.Count(change => change.Kind == kind);
    Console.WriteLine(
        $"crave: installed {commit[..12]} into {options.Target}: {Count(ChangeKind.Add)} added, " +
        $"{Count(ChangeKind.Update) + (options.Force ? conflicts.Count(c => c.Content is not null) : 0)} updated, " +
        $"{Count(ChangeKind.Remove) + (options.Force ? conflicts.Count(c => c.Content is null) : 0)} removed, " +
        $"{Count(ChangeKind.Unchanged)} unchanged, {Count(ChangeKind.Release)} released, " +
        $"{stubs.Count} contract stub(s) created.");
    return Ok;
}

int Check(Options options)
{
    if (!File.Exists(Path.Combine(options.Target, LockFileName)))
    {
        Console.WriteLine($"crave: no {LockFileName} in {options.Target}; run crave install first.");
        return Drift;
    }

    var installed = LockFile.Read(options.Target);
    var drift = 0;
    foreach (var (path, lockedHash) in installed.Files)
    {
        var actualHash = HashOf(options.Target, path);
        if (actualHash == lockedHash)
            continue;
        drift++;
        Console.WriteLine(actualHash is null ? $"! {path}: missing" : $"! {path}: edited since the last install");
    }

    if (drift > 0)
    {
        Console.WriteLine($"crave: {drift} installed file(s) differ from {LockFileName}. Make tooling changes in Crave and re-install.");
        return Drift;
    }

    Console.WriteLine($"crave: {installed.Files.Count} installed file(s) match {LockFileName} (Crave {installed.Commit[..Math.Min(12, installed.Commit.Length)]}).");
    return Ok;
}

// The hash in .crave.lock. Text is hashed with CRLF normalised to LF, so a Windows checkout (where
// git writes CRLF under `text=auto`) hashes the same as Linux and macOS. A file is text, as git
// decides, when its first 8000 bytes hold no NUL; binary files are hashed as they are.
static string ContentHash(byte[] content)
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

internal sealed record LockFile(string Commit, IReadOnlyList<string> Agents, IReadOnlyDictionary<string, string> Files)
{
    private const string Name = ".crave.lock";
    private const string HashMethod = "sha256, text normalised to LF";

    public static LockFile Read(string target)
    {
        var path = Path.Combine(target, Name);
        if (!File.Exists(path))
            return new LockFile("", [], new Dictionary<string, string>(StringComparer.Ordinal));
        try
        {
            var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            var method = root["hash"]?.GetValue<string>();
            if (method != HashMethod)
                throw new UsageException($"{path} uses hash method '{method}'; this installer understands '{HashMethod}'");
            var files = root["files"]!.AsObject()
                .ToDictionary(pair => pair.Key, pair => pair.Value!.GetValue<string>(), StringComparer.Ordinal);
            var agents = root["agents"]!.AsArray().Select(agent => agent!.GetValue<string>()).ToList();
            return new LockFile(root["crave"]!["commit"]!.GetValue<string>(), agents, files);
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
            writer.WriteEndObject();
        }

        buffer.WriteByte((byte)'\n');
        File.WriteAllBytes(Path.Combine(target, Name), buffer.ToArray());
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

    public static IReadOnlyList<string> ReadReleased(string repository, string commit)
    {
        string text;
        try
        {
            text = Run(repository, "show", $"{commit}:released.txt");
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
