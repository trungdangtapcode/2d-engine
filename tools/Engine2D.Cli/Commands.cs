using System.Diagnostics;
using System.Text.Json;
using System.Xml.Linq;

namespace Engine2D.Cli;

internal static class Commands
{
    private const string ProjectName = "MyGame.csproj";
    private const string BuildMarker = ".engine2d-build.json";
    private const string TemplatePrefix = "Engine2D.Template.";
    private const string ManifestName = "project.engine2d.json";
    private const string NoticePrefix = "Engine2D.Notice.";
    // These names are excluded by existing Engine2D game project files.
    private const string StagingSuffix = ".platformer-staging-";
    private const string BackupSuffix = ".platformer-backup-";

    public static int Init(string workspace, string template = "empty")
    {
        template = template.Trim().ToLowerInvariant();
        string prefix = template switch
        {
            "empty" => TemplatePrefix + "Empty.",
            "balllab" => "Engine2D.Sample.BallLab/",
            "starrelay" => "Engine2D.Sample.StarRelay/",
            "bridge" or "bridgerun" => "Engine2D.Sample.BridgeRun/",
            "topdown" or "relicrooms" => "Engine2D.Sample.RelicRooms/",
            "bellbound" => "Engine2D.Sample.Bellbound/",
            _ => throw new ArgumentException("Choose empty, balllab, starrelay, bridgerun (bridge), relicrooms (topdown) or bellbound.", nameof(template))
        };

        string root = Path.GetFullPath(workspace);
        if (File.Exists(root) || Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any())
            throw new InvalidDataException("Choose an empty directory for the game workspace.");
        RejectLinks(root);
        Directory.CreateDirectory(root);

        int copied = 0;
        foreach (string resource in typeof(Commands).Assembly.GetManifestResourceNames())
        {
            string path = resource.Replace('\\', '/');
            if (!path.StartsWith(prefix, StringComparison.Ordinal)) continue;
            string relative = path[prefix.Length..];
            string[] segments = relative.Split('/');
            if (segments.Length == 0 || segments.Any(segment => segment is "" or "." or ".." ||
                    segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || segment.EndsWith(' ') || segment.EndsWith('.')))
                throw new InvalidDataException($"Invalid path in embedded {template} template: {relative}");
            string destination = segments.Aggregate(root, Path.Combine);
            if (!Contains(root, Path.GetFullPath(destination)))
                throw new InvalidDataException($"Embedded {template} template path escaped the workspace: {relative}");
            Extract(resource, destination);
            copied++;
        }
        if (copied == 0 || !File.Exists(Path.Combine(root, ManifestName)) ||
            !File.Exists(Path.Combine(root, "Program.cs")))
            throw new InvalidDataException($"The Engine2D {template} template is incomplete.");

        string runtimeProject = FindEngine2DRuntimeProject();
        string relativeRuntimeProject = Path.GetRelativePath(root, runtimeProject).Replace('\\', '/');
        var project = new XDocument(
            new XElement("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk"),
                new XElement("PropertyGroup",
                    new XElement("OutputType", "WinExe"),
                    new XElement("TargetFramework", "net10.0-windows"),
                    new XElement("AssemblyName", "MyGame"),
                    new XElement("ImplicitUsings", "enable"),
                    new XElement("Nullable", "enable"),
                    new XElement("DefaultItemExcludes", $"$(DefaultItemExcludes);Build/**;**/.git/**;**/*{StagingSuffix}*/**;**/*{BackupSuffix}*/**")),
                new XElement("ItemGroup",
                    new XElement("ProjectReference", new XAttribute("Include", relativeRuntimeProject))),
                new XElement("ItemGroup",
                    new XElement("None", new XAttribute("Update", "project.engine2d.json;Scenes/**/*;Assets/**/*"),
                        new XAttribute("CopyToOutputDirectory", "PreserveNewest"),
                        new XAttribute("CopyToPublishDirectory", "PreserveNewest")))));
        using (var stream = File.Open(Path.Combine(root, ProjectName), FileMode.CreateNew))
            project.Save(stream);

        if (!File.Exists(Path.Combine(root, ".gitignore")))
            Extract(TemplatePrefix + "gitignore.txt", Path.Combine(root, ".gitignore"));

        Console.WriteLine($"Created Engine2D {template} workspace: {root}");
        return 0;
    }

    public static int Validate(string workspace, bool preparePlay = false)
    {
        string root = Path.GetFullPath(workspace);
        RejectLinks(root);
        RequireManifest(root);
        RejectWorkspaceContentLinks(root);
        string configuration = preparePlay ? "Debug" : "Release";
        int result = Execute("dotnet", root, "build", ResolveProject(root), "-c", configuration, "-m:1");
        if (result != 0) return result;
        string assembly = Path.Combine(root, "bin", configuration, "net10.0-windows", "MyGame.dll");
        result = Execute("dotnet", root, assembly, "--validate-content");
        if (result == 0) Console.WriteLine("Validated Engine2D project, scenes, assets, and script bindings.");
        return result;
    }

    public static int Run(string workspace)
    {
        int result = Build(workspace, null);
        if (result != 0) return result;
        string directory = Path.Combine(Path.GetFullPath(workspace), "Build");
        return Execute(Path.Combine(directory, "MyGame.exe"), directory);
    }

    public static int Build(string workspace, string? destination)
    {
        string root = Path.GetFullPath(workspace);
        RejectLinks(root);
        RequireManifest(root);
        RejectWorkspaceContentLinks(root);
        string project = ResolveProject(root);
        string output = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination ?? "Build", root));
        EnsureOutput(root, output);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        using var outputLock = new FileStream(output + ".platformer-lock", FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
        ConfirmOwnership(output, root);

        string staging = output + StagingSuffix + Guid.NewGuid().ToString("N");
        string? backup = null;
        try
        {
            int result = Execute("dotnet", root, "publish", project, "-c", "Release", "-r",
                "win-x64", "--self-contained", "false", "-o", staging, "-m:1");
            if (result != 0) return result;
            if (!File.Exists(Path.Combine(staging, "MyGame.exe")))
                throw new InvalidDataException("Publish must produce MyGame.exe.");
            foreach (string resource in typeof(Commands).Assembly.GetManifestResourceNames()
                         .Where(name => name.StartsWith(NoticePrefix, StringComparison.Ordinal)))
                Extract(resource, Path.Combine(staging, "Notices", resource[NoticePrefix.Length..]));
            result = Execute("dotnet", staging, Path.Combine(staging, "MyGame.dll"), "--validate-content");
            if (result != 0) return result;

            File.WriteAllText(Path.Combine(staging, BuildMarker), JsonSerializer.Serialize(root));
            ConfirmOwnership(output, root);
            if (Directory.Exists(output))
            {
                string previous = output + BackupSuffix + Guid.NewGuid().ToString("N");
                Directory.Move(output, previous);
                backup = previous;
            }
            Directory.Move(staging, output);
            if (backup is not null)
                Directory.Delete(backup, recursive: true);
            Console.WriteLine($"Built {Path.Combine(output, "MyGame.exe")}");
            return 0;
        }
        finally
        {
            if (backup is not null && Directory.Exists(backup) && !Directory.Exists(output))
                Directory.Move(backup, output);
            if (Directory.Exists(staging))
                Directory.Delete(staging, recursive: true);
        }
    }

    private static void ConfirmOwnership(string output, string root)
    {
        if (File.Exists(output))
            throw new IOException($"Output is already a file: {output}");
        if (!Directory.Exists(output)) return;
        RejectLinks(output);
        string marker = Path.Combine(output, BuildMarker);
        if (!File.Exists(marker) || (File.GetAttributes(marker) & FileAttributes.ReparsePoint) != 0 ||
            !string.Equals(JsonSerializer.Deserialize<string>(File.ReadAllText(marker)), root,
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Output '{output}' belongs to another project. Choose a new directory.");
    }

    private static void EnsureOutput(string root, string output)
    {
        if (Contains(output, root) || new[] { "Assets", "Scenes", "Scripts", "bin", "obj" }
                .Any(name => Contains(Path.Combine(root, name), output)))
            throw new InvalidDataException("Place Build outside the workspace source and content directories.");
        RejectLinks(output);
    }

    private static bool Contains(string directory, string path)
    {
        string normalized = Path.TrimEndingDirectorySeparator(directory);
        return string.Equals(normalized, path, StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith(Path.EndsInDirectorySeparator(normalized) ? normalized : normalized + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase);
    }

    private static void RejectLinks(string path)
    {
        for (DirectoryInfo? directory = new(path); directory is not null; directory = directory.Parent)
        {
            if (directory.Exists && (directory.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException($"The directory cannot pass through a link: {directory.FullName}");
        }
    }

    private static void RejectWorkspaceContentLinks(string root)
    {
        string manifest = Path.Combine(root, ManifestName);
        if (File.Exists(manifest) && (File.GetAttributes(manifest) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("The Engine2D manifest cannot be a symbolic link.");

        foreach (string directoryName in new[] { "Assets", "Scenes", "Scripts" })
        {
            string directory = Path.Combine(root, directoryName);
            if (!Directory.Exists(directory)) continue;
            var pending = new Stack<string>();
            pending.Push(directory);
            while (pending.TryPop(out string? current))
            {
                foreach (string entry in Directory.EnumerateFileSystemEntries(current))
                {
                    FileAttributes attributes = File.GetAttributes(entry);
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                        throw new InvalidDataException($"Engine2D content cannot use symbolic links: {entry}");
                    if ((attributes & FileAttributes.Directory) != 0)
                        pending.Push(entry);
                }
            }
        }
    }

    private static int Execute(string executable, string root, params string[] arguments)
    {
        var start = new ProcessStartInfo(executable) { WorkingDirectory = root, UseShellExecute = false };
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        using Process child = Process.Start(start)
            ?? throw new InvalidOperationException($"Could not start {executable}.");
        child.WaitForExit();
        return child.ExitCode;
    }

    private static string ResolveProject(string root)
    {
        string path = Path.Combine(root, ProjectName);
        if (!File.Exists(path)) throw new FileNotFoundException($"Missing {ProjectName}.", path);
        return path;
    }

    private static void RequireManifest(string root)
    {
        string path = Path.Combine(root, ManifestName);
        if (File.Exists(Path.Combine(root, "project.platformer.json")))
        {
            if (File.Exists(path))
                throw new InvalidDataException("A workspace cannot combine Engine2D and legacy Platformer manifests.");
            throw new InvalidDataException("This project requires the original Platformer coursework tools. Create an Engine2D workspace with 'init <workspace> empty' or 'init <workspace> bridge'.");
        }
        if (File.Exists(path)) return;
        throw new FileNotFoundException($"Missing {ManifestName}.", path);
    }

    private static string FindEngine2DRuntimeProject()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            string path = Path.Combine(directory.FullName, "core", "Engine2D.Runtime", "Engine2D.Runtime.csproj");
            if (File.Exists(path)) return path;
        }
        throw new InvalidOperationException("Build the CLI from this repository with Engine2D.Runtime available.");
    }

    private static Stream OpenResource(string name) =>
        typeof(Commands).Assembly.GetManifestResourceStream(name)
        ?? throw new InvalidDataException($"Missing resource: {name}");

    private static void Extract(string resource, string destination)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        using Stream source = OpenResource(resource);
        using var output = File.Open(destination, FileMode.CreateNew);
        source.CopyTo(output);
    }
}
