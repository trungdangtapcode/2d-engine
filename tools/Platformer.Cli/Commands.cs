using System.Diagnostics;
using System.Text.Json;
using System.Xml.Linq;
using Platformer.Runtime;

namespace Platformer.Cli;

internal static class Commands
{
    private const string ProjectName = "MyGame.csproj";
    private const string Marker = ".platformer-build.json";
    private const string Engine2DMarker = ".engine2d-build.json";
    private const string TemplatePrefix = "Platformer.Template.";
    private const string Engine2DTemplatePrefix = "Platformer.Engine2D.Template.";
    private const string Engine2DManifestName = "project.engine2d.json";
    private const string PlatformerManifestName = "project.platformer.json";
    private const string NoticePrefix = "Platformer.Notice.";

    public static int Init(string workspace)
        => InitPlatformer(workspace);

    public static int Init(string workspace, string template)
    {
        string normalized = template.Trim().ToLowerInvariant();
        if (normalized is not ("bridge" or "topdown" or "empty"))
            throw new ArgumentException("Template must be bridge, topdown, or empty.", nameof(template));
        return InitEngine2D(workspace, normalized);
    }

    private static int InitPlatformer(string workspace)
    {
        string root = Path.GetFullPath(workspace);
        if (File.Exists(root) || Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any())
            throw new InvalidDataException("Choose an empty directory for the game workspace.");
        RejectLinks(root);

        using Stream template = OpenResource(TemplatePrefix + "MyGame.csproj.txt");
        var project = XDocument.Load(template);
        project.Root!.Add(new XElement("ItemGroup",
            new XElement("ProjectReference", new XAttribute("Include", FindRuntimeProject()))));
        Directory.CreateDirectory(root);
        using (var stream = File.Open(Path.Combine(root, ProjectName), FileMode.CreateNew))
            project.Save(stream);
        Copy("project.platformer.json", Workspace.ManifestName);
        Copy("Program.cs.txt", "Program.cs");
        Copy("PlayerController.cs.txt", "Scripts/PlayerController.cs");
        Copy("Bridge.level.json", "Scenes/Bridge.level.json");
        Copy("player.png", "Assets/Textures/player.png");
        Copy("gitignore.txt", ".gitignore");
        Console.WriteLine($"Created Bridge Run: {root}");
        return 0;

        void Copy(string resource, string destination) =>
            Extract(TemplatePrefix + resource, Path.Combine(root, destination));
    }

    private static int InitEngine2D(string workspace, string template)
    {
        string root = Path.GetFullPath(workspace);
        if (File.Exists(root) || Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any())
            throw new InvalidDataException("Choose an empty directory for the game workspace.");
        RejectLinks(root);
        Directory.CreateDirectory(root);

        string prefix = Engine2DTemplatePrefix + char.ToUpperInvariant(template[0]) + template[1..] + ".";
        int copied = 0;
        foreach (string resource in typeof(Commands).Assembly.GetManifestResourceNames()
                     .Where(name => name.StartsWith(prefix, StringComparison.Ordinal)))
        {
            string relative = resource[prefix.Length..].Replace('\\', '/');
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
        if (copied == 0 || !File.Exists(Path.Combine(root, Engine2DManifestName)) ||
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
                    new XElement("DefaultItemExcludes", "$(DefaultItemExcludes);Build/**;**/.git/**;**/*.platformer-staging-*/**;**/*.platformer-backup-*/**")),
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

    public static int Validate(string workspace)
    {
        string root = Path.GetFullPath(workspace);
        WorkspaceKind kind = GetWorkspaceKind(root);
        RejectLinks(root);
        if (kind == WorkspaceKind.Engine2D) RejectWorkspaceContentLinks(root);
        Workspace? settings = kind == WorkspaceKind.Platformer ? Workspace.Load(root) : null;
        int result = Execute("dotnet", root, "build", ResolveProject(root), "-c", "Release", "-m:1");
        if (result != 0) return result;
        if (kind == WorkspaceKind.Engine2D)
        {
            string assembly = Path.Combine(root, "bin", "Release", "net10.0-windows", "MyGame.dll");
            result = Execute("dotnet", root, assembly, "--validate-content");
            if (result == 0) Console.WriteLine("Validated Engine2D project, scenes, assets, and script bindings.");
        }
        else
        {
            Console.WriteLine($"Validated {settings!.Title}: level '{settings.Level.Name}', {settings.Backend}.");
        }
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
        WorkspaceKind kind = GetWorkspaceKind(root);
        RejectLinks(root);
        if (kind == WorkspaceKind.Engine2D) RejectWorkspaceContentLinks(root);
        _ = kind == WorkspaceKind.Platformer ? Workspace.Load(root) : null;
        string marker = kind == WorkspaceKind.Platformer ? Marker : Engine2DMarker;
        string project = ResolveProject(root);
        string output = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination ?? "Build", root));
        EnsureOutput(root, output);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        using var outputLock = new FileStream(output + ".platformer-lock", FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
        ConfirmOwnership(output, root, marker);

        string staging = output + ".platformer-staging-" + Guid.NewGuid().ToString("N");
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

            File.WriteAllText(Path.Combine(staging, marker), JsonSerializer.Serialize(root));
            ConfirmOwnership(output, root, marker);
            if (Directory.Exists(output))
            {
                string previous = output + ".platformer-backup-" + Guid.NewGuid().ToString("N");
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

    private static void ConfirmOwnership(string output, string root, string markerName)
    {
        if (File.Exists(output))
            throw new IOException($"Output is already a file: {output}");
        if (!Directory.Exists(output)) return;
        RejectLinks(output);
        string marker = Path.Combine(output, markerName);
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
        string manifest = Path.Combine(root, Engine2DManifestName);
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

    private static WorkspaceKind GetWorkspaceKind(string root)
    {
        bool engine2D = File.Exists(Path.Combine(root, Engine2DManifestName));
        bool platformer = File.Exists(Path.Combine(root, PlatformerManifestName));
        if (engine2D && platformer)
            throw new InvalidDataException("A workspace cannot combine Engine2D and legacy Platformer manifests.");
        if (engine2D) return WorkspaceKind.Engine2D;
        if (platformer) return WorkspaceKind.Platformer;
        throw new FileNotFoundException($"Missing {Engine2DManifestName} or {PlatformerManifestName}.", root);
    }

    private static string FindEngine2DRuntimeProject()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            string path = Path.Combine(directory.FullName, "core", "Engine2D.Runtime", "Engine2D.Runtime.csproj");
            if (File.Exists(path)) return path;
        }
        throw new InvalidOperationException("Build the CLI from the IT008 project folder with Engine2D.Runtime available.");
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

    private static string FindRuntimeProject()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            string path = Path.Combine(directory.FullName, "core", "Platformer.Runtime", "Platformer.Runtime.csproj");
            if (File.Exists(path)) return path;
        }
        throw new InvalidOperationException("Build the CLI from the IT008 project folder.");
    }

    private enum WorkspaceKind { Platformer, Engine2D }
}
