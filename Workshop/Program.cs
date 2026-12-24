namespace Workshop;

static class Program
{
    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    static int Main(string[] args)
    {
        if (args is ["--script-metadata", var path])
            return ScriptMetadataProbe.Run(path);
        if (args is ["--script-validate", var assembly, var typeId, var valuesFile])
            return ScriptMetadataProbe.Validate(assembly, typeId, valuesFile);

        ApplicationConfiguration.Initialize();
        if (!SystemInformation.HighContrast)
            Application.SetColorMode(SystemColorMode.Dark);
        Application.Run(new MainForm());
        return 0;
    }
}
