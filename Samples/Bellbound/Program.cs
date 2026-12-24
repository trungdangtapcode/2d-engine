using Engine2D.Runtime;

try
{
    var workspace = Engine2DWorkspace.Load(AppContext.BaseDirectory);
    if (args is ["--validate-content"])
    {
        var result = Engine2DGame.ValidateContent(workspace);
        foreach (string error in result.Errors) Console.Error.WriteLine(error);
        return result.IsValid ? 0 : 1;
    }

    if (args is ["--verify-gameplay"]) return GameplayCheck.Run(workspace);
    if (args.Length > 0 && Engine2DGame.LaunchSceneId() is null)
        throw new ArgumentException("Expected --scene <id>, --validate-content or --verify-gameplay.");
    return Engine2DGame.Run(workspace);
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
