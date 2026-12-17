namespace Biblioteca.Api.Common;

/// <summary>Onde os dados ficam: fora da pasta do programa, para atualizar sem perder nada.</summary>
public sealed class AppPaths(string dataDir)
{
    public string DataDir { get; } = dataDir;
    public string DatabaseFile => Path.Combine(DataDir, "biblioteca.db");
    public string SettingsFile => Path.Combine(DataDir, "settings.json");

    public static string DefaultDataDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Biblioteca");
}
