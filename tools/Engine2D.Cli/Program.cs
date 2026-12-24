using Engine2D.Cli;

try
{
    return args switch
    {
        ["init", var root] => Commands.Init(root),
        ["init", var root, var template] => Commands.Init(root, template),
        ["validate", var root] => Commands.Validate(root),
        ["prepare-play", var root] => Commands.Validate(root, preparePlay: true),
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
          init <workspace> balllab         Copy Ball Lab
          init <workspace> starrelay       Copy Star Relay
          init <workspace> bridgerun       Copy Bridge Run (alias: bridge)
          init <workspace> relicrooms      Copy Relic Rooms (alias: topdown)
          init <workspace> bellbound       Copy Bellbound
          validate <workspace>             Build and check content without opening a window
          prepare-play <workspace>         Build and validate Debug for Workshop
          run <workspace>                  Build and launch the standalone game
          build <workspace> [output]       Publish a Windows x64 game folder
        """);
    return result;
}
