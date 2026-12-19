#:package NuGet.Versioning@8.0.1
#:package ProcessX@2.0.0
#:property PublishAot=false
#nullable enable

using System.Formats.Tar;
using System.Globalization;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using NuGet.Versioning;
using ProcessX;
using static ProcessX.Zx;

const string PackageId = "com.unity.template.urp-blank";
const string MainRef = "refs/heads/main";
const long LfsThresholdBytes = 100L * 1024 * 1024;

var repository = Environment.GetEnvironmentVariable("GITHUB_REPOSITORY")
    ?? throw new InvalidOperationException("GITHUB_REPOSITORY is required.");
using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
var metadata = await client.GetFromJsonAsync($"https://packages.unity.com/{PackageId}", MirrorJsonContext.Default.RegistryMetadata);
if (metadata?.Name != PackageId || metadata.Versions is not { Count: > 0 } entries)
{
    throw new InvalidDataException("Invalid Unity registry metadata.");
}

var versions = entries
    .Select(static entry => (Tag: entry.Key, Version: ParseVersion(entry.Key), Entry: entry.Value))
    .OrderBy(static item => item.Version, VersionComparer.VersionRelease)
    .ThenBy(static item => item.Tag, StringComparer.Ordinal)
    .ToArray();

await RunAsync("git", ["lfs", "install", "--local", "--skip-smudge"]);

const string RemoteMainRef = "refs/remotes/origin/main";
// A workflow rerun can check out the original event SHA after an earlier attempt advanced main.
await RunAsync("git", ["fetch", "--tags", "origin", $"+{MainRef}:{RemoteMainRef}"]);
var tags = (await RunAsync("git", ["tag", "--list"], capture: true)).Split('\n').ToHashSet(StringComparer.Ordinal);
var releases = (await RunAsync("gh", ["api", "--paginate", $"repos/{repository}/releases?per_page=100", "--jq", ".[].tag_name"], capture: true))
    .Split('\n').ToHashSet(StringComparer.Ordinal);
var mainCommit = await RunAsync("git", ["rev-parse", RemoteMainRef], capture: true);
var previousRevision = await RunAsync("git", ["rev-list", "--max-parents=0", mainCommit], capture: true);
NuGetVersion? latestStableRelease = versions.LastOrDefault(item => !item.Version.IsPrerelease && releases.Contains(item.Tag)).Version;
var mainManifest = await RunAsync("git", ["show", $"{mainCommit}:package.json"], capture: true, allowFailure: true);
NuGetVersion? mainVersion = null;
if (mainManifest.Length > 0)
{
    var manifest = JsonSerializer.Deserialize(mainManifest, MirrorJsonContext.Default.PackageManifest);
    if (manifest?.Name != PackageId || manifest.Version is not { } version)
    {
        throw new InvalidDataException("Invalid URP Blank package manifest on main.");
    }
    mainVersion = ParseVersion(version);
}
else if (mainCommit != previousRevision)
{
    throw new InvalidDataException("The package manifest is missing from main.");
}

var scratch = Directory.CreateTempSubdirectory("urp-blank-").FullName;
var worktree = Path.Combine(scratch, "mirror");
var worktreeCreated = false;
try
{
    foreach (var (tag, version, entry) in versions)
    {
        var tagRef = $"refs/tags/{tag}";
        string section;
        if (!tags.Contains(tag))
        {
            Console.WriteLine($"Mirroring {PackageId}@{tag}");
            if (entry?.Dist is not { Tarball: { } tarball, ShaSum: { } checksumExpected }
                || !Uri.TryCreate(tarball, UriKind.Absolute, out var url)
                || url.Scheme != Uri.UriSchemeHttps
                || (url.Host != "packages.unity.com" && !url.Host.EndsWith(".packages.unity.com", StringComparison.Ordinal)))
            {
                throw new InvalidDataException($"Unexpected archive URL for {tag}.");
            }

            var archive = Path.Combine(scratch, "package.tgz");
            await using (var source = await client.GetStreamAsync(url))
            await using (var destination = File.Create(archive))
            {
                await source.CopyToAsync(destination);
            }

            await using (var source = File.OpenRead(archive))
            {
                var checksum = Convert.ToHexString(await SHA1.HashDataAsync(source));
                if (!string.Equals(checksum, checksumExpected, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException($"Unity registry checksum did not match for {tag}.");
                }
            }

            var snapshot = Path.Combine(scratch, "package");
            var largeFiles = ExtractPackage(archive, snapshot, PackageId, tag, LfsThresholdBytes);

            var changelogPath = Path.Combine(snapshot, "CHANGELOG.md");
            section = File.Exists(changelogPath)
                ? GetChangelogSection(await File.ReadAllTextAsync(changelogPath), tag)
                : "";

            var heading = section.Split('\n', 2)[0];
            var date = Regex.Match(heading, @"\b[0-9]{4}-[0-9]{2}-[0-9]{2}\b").Value;
            string? commitDate = null;
            if (DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var changelogDay))
            {
                commitDate = changelogDay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T00:00:00Z";
            }
            else if (metadata.Time is { } times && times.TryGetValue(tag, out var timestamp) && timestamp is { } published)
            {
                commitDate = published.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
            }

            var advanceMain = mainVersion is null || VersionComparer.VersionRelease.Compare(version, mainVersion) > 0;
            var parent = advanceMain ? mainCommit : previousRevision;
            if (!worktreeCreated)
            {
                await RunAsync("git", ["worktree", "add", "--detach", worktree, parent]);
                worktreeCreated = true;
            }
            else
            {
                await RunAsync("git", ["reset", "--hard", parent], directory: worktree);
            }

            // Keep the workflow separate from the package even though they share the same branch.
            await RunAsync("git", ["rm", "-rf", "--ignore-unmatch", "--quiet", "--", ".", ":(exclude,top).github"], directory: worktree);
            foreach (var path in Directory.EnumerateFileSystemEntries(snapshot))
            {
                var destination = Path.Combine(worktree, Path.GetFileName(path));
                if (Directory.Exists(path))
                {
                    Directory.Move(path, destination);
                }
                else
                {
                    File.Move(path, destination);
                }
            }
            Directory.Delete(snapshot);

            foreach (var path in largeFiles.Order(StringComparer.Ordinal))
            {
                await RunAsync("git", ["lfs", "track", "--filename", "--", $"/{path}"], directory: worktree);
            }

            await RunAsync("git", ["add", "-f", "--all"], directory: worktree);
            var subject = $"{PackageId}@{tag}";
            string[] commitArgs = [
                "-c", "user.name=github-actions[bot]",
                "-c", "user.email=41898282+github-actions[bot]@users.noreply.github.com",
                "commit", "--allow-empty", "-m", subject
            ];
            if (section.Length > 0)
            {
                commitArgs = [.. commitArgs, "-m", section];
            }
            await RunAsync("git", commitArgs, directory: worktree, commitDate: commitDate);
            var commit = await RunAsync("git", ["rev-parse", "HEAD"], directory: worktree, capture: true);
            var trackedLfsFiles = (await RunAsync("git", ["lfs", "ls-files", "--name-only", commit], directory: worktree, capture: true))
                .Split('\n', StringSplitOptions.RemoveEmptyEntries);
            if (!largeFiles.SetEquals(trackedLfsFiles))
            {
                throw new InvalidDataException($"Git LFS tracking does not match the file sizes in {tag}.");
            }

            var tagRefspec = $"{commit}:{tagRef}";
            if (advanceMain)
            {
                await RunAsync("git", ["push", "--atomic", "origin", $"{commit}:{MainRef}", tagRefspec]);
                mainCommit = commit;
                mainVersion = version;
            }
            else
            {
                await RunAsync("git", ["push", "origin", tagRefspec]);
            }
            previousRevision = commit;
        }
        else
        {
            previousRevision = tagRef;
            if (releases.Contains(tag))
            {
                continue;
            }
            var changelog = await RunAsync("git", ["show", $"{tagRef}:CHANGELOG.md"], capture: true, allowFailure: true);
            section = GetChangelogSection(changelog, tag);
        }

        // A retry can create a missing release without touching its existing tag.
        if (!releases.Contains(tag))
        {
            var notes = Path.Combine(scratch, "release-notes.md");
            await File.WriteAllTextAsync(notes, $"Mirror of Unity Technologies’ {PackageId} {tag} from the Unity package registry.\n\n"
                + section);
            string[] releaseArgs = ["release", "create", tag, "--repo", repository, "--verify-tag", "--title", tag, "--notes-file", notes];
            if (version.IsPrerelease)
            {
                releaseArgs = [.. releaseArgs, "--prerelease"];
            }
            else if (latestStableRelease is not null && VersionComparer.VersionRelease.Compare(version, latestStableRelease) < 0)
            {
                releaseArgs = [.. releaseArgs, "--latest=false"];
            }
            else
            {
                releaseArgs = [.. releaseArgs, "--latest"];
                latestStableRelease = version;
            }
            await RunAsync("gh", releaseArgs);
        }
    }
}
finally
{
    if (worktreeCreated)
    {
        await RunAsync("git", ["worktree", "remove", "--force", worktree], allowFailure: true);
    }
    Directory.Delete(scratch, recursive: true);
}

static NuGetVersion ParseVersion(string version)
{
    return NuGetVersion.TryParse(version, out var parsed)
        ? parsed
        : throw new InvalidDataException($"Unexpected Unity package version: {version}");
}

static string GetChangelogSection(string changelog, string version)
{
    var heading = $"## [{version}]";
    var lines = changelog.ReplaceLineEndings("\n").Split('\n');
    var start = Array.FindIndex(lines, line => line.StartsWith(heading, StringComparison.Ordinal)
        || line == $"## {version}" || line.StartsWith($"## {version} - ", StringComparison.Ordinal));
    if (start < 0)
    {
        return "";
    }

    var end = Array.FindIndex(lines, start + 1, static line => line.StartsWith("## ", StringComparison.Ordinal));
    return string.Join("\n", lines, start, (end < 0 ? lines.Length : end) - start).TrimEnd();
}

static HashSet<string> ExtractPackage(string archive, string snapshot, string packageId, string version, long lfsThresholdBytes)
{
    Directory.CreateDirectory(snapshot);
    var largeFiles = new HashSet<string>(StringComparer.Ordinal);
    using var compressed = File.OpenRead(archive);
    using var payload = new GZipStream(compressed, CompressionMode.Decompress);
    using var tar = new TarReader(payload);
    while (tar.GetNextEntry() is { } entry)
    {
        var name = entry.Name.TrimEnd('/');
        if (name == "package" && entry.EntryType == TarEntryType.Directory)
        {
            continue;
        }
        if (!name.StartsWith("package/", StringComparison.Ordinal))
        {
            throw new InvalidDataException($"Unexpected archive entry: {entry.Name}");
        }
        var relative = name["package/".Length..];
        if (relative.IndexOfAny(['\\', '\r', '\n']) >= 0
            || relative.Equals(".lfsconfig", StringComparison.OrdinalIgnoreCase)
            || relative.Split('/').Any(static part =>
            part is "" or "." or ".."
            || part.Equals(".git", StringComparison.OrdinalIgnoreCase)
            || part.Equals(".github", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidDataException($"Unexpected archive path: {entry.Name}");
        }

        var destination = Path.Combine(snapshot, relative);
        switch (entry.EntryType)
        {
            case TarEntryType.Directory:
                Directory.CreateDirectory(destination);
                break;
            case TarEntryType.RegularFile:
            case TarEntryType.V7RegularFile:
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                entry.ExtractToFile(destination, overwrite: false);
                if (entry.Length >= lfsThresholdBytes)
                {
                    largeFiles.Add(relative);
                }
                break;
            default:
                throw new InvalidDataException($"Unsupported tar entry: {entry.Name} ({entry.EntryType})");
        }
    }

    using var manifestStream = File.OpenRead(Path.Combine(snapshot, "package.json"));
    var manifest = JsonSerializer.Deserialize(manifestStream, MirrorJsonContext.Default.PackageManifest);
    if (manifest?.Name != packageId || manifest.Version != version)
    {
        throw new InvalidDataException($"Downloaded package does not match {version}.");
    }

    return largeFiles;
}

static async Task<string> RunAsync(string command, string[] arguments, string? directory = null, bool capture = false, bool allowFailure = false, string? commitDate = null)
{
    var invocation = run($"{command} {arguments}").NoThrow();
    if (directory is not null)
    {
        invocation = invocation.Cwd(directory);
    }
    if (commitDate is not null)
    {
        invocation = invocation.SetEnv("GIT_AUTHOR_DATE", commitDate).SetEnv("GIT_COMMITTER_DATE", commitDate);
    }

    var result = await (capture ? invocation.Quiet() : invocation.Inherit());
    if (result.ExitCode != 0)
    {
        if (allowFailure)
        {
            return "";
        }
        throw new InvalidOperationException($"{command} {arguments[0]} failed ({result.ExitCode}). {result.StdErr}");
    }
    return result.StdOut.TrimEnd();
}

internal sealed record RegistryMetadata(string? Name, Dictionary<string, RegistryVersion?>? Versions, Dictionary<string, DateTimeOffset?>? Time);

internal sealed record RegistryVersion(RegistryDist? Dist);

internal sealed record RegistryDist(string? Tarball, [property: JsonPropertyName("shasum")] string? ShaSum);

internal sealed record PackageManifest(string? Name, string? Version);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(RegistryMetadata))]
[JsonSerializable(typeof(PackageManifest))]
internal sealed partial class MirrorJsonContext : JsonSerializerContext;