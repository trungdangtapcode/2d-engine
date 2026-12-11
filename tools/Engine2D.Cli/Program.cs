using Engine2D.Cli;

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
        Engine2D game workspace tools
          init <workspace> [empty]         Create an empty Engine2D workspace
          init <workspace> bridge          Create the Bridge Run platformer sample
          init <workspace> topdown         Create the Relic Rooms top-down sample
          validate <workspace>             Build and check content without opening a window
          run <workspace>                  Build and launch the standalone game
          build <workspace> [output]       Publish a Windows x64 game folder
        """);
    return result;
}
