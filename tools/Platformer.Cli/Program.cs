using Platformer.Cli;

try
{
    return args switch
    {
        ["init", var root] => Commands.Init(root),
        ["init", var root, var template] => Commands.Init(root, template),
        ["validate", var root] => Commands.Validate(root),
        ["build", var root] => Commands.Build(root, null),
        ["build", var root, var output] => Commands.Build(root, output),
        ["run", var root] => Commands.Run(root),
        [] or ["help"] or ["--help"] or ["-h"] => Help(0),
        _ => Help(2)
    };
}
catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or
    System.Text.Json.JsonException or ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or
    System.Runtime.InteropServices.ExternalException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

static int Help(int result)
{
    Console.WriteLine("""
        IT008 game workspace tools
          init <workspace>                 Create the legacy Bridge Run tutorial workspace
          init <workspace> bridge          Create the generic Engine2D Bridge sample
          init <workspace> topdown         Create the generic Engine2D Top Down sample
          init <workspace> empty           Create an empty generic Engine2D workspace
          validate <workspace>             Build and check content without opening a window
          run <workspace>                  Build and launch the standalone game
          build <workspace> [output]       Publish a Windows x64 game folder
        """);
    return result;
}
