using WindowsGSH.Core.Modules;

namespace WindowsGSH.Modules.SevenDaysToDie;

internal static class ExistingInstallImport
{
    public static bool CanImport(IGameServerModule module, string path) =>
        !string.IsNullOrWhiteSpace(path) && Directory.Exists(path) &&
        File.Exists(Path.Combine(Resolve(module, path), module.Runtime.StartPath));

    public static Task<ModuleExistingServerImportProbe> PreviewAsync(
        IGameServerModule module,
        string path,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var source = Path.GetFullPath(path);
        var install = Resolve(module, source);
        var settings = SevenDaysToDieModule.ReadSettings(install);
        var warnings = new List<string>();
        if (settings.Count == 0)
            warnings.Add("No supported values were found in serverconfig.xml; review the defaults before importing.");
        var configuredData = ReadUserDataFolder(install);
        if (!string.IsNullOrWhiteSpace(configuredData) && !IsWithin(install, configuredData))
            warnings.Add($"The source configuration stores generated data outside the install folder ({configuredData}). Copy that data explicitly before adopting the WindowsGSHData layout.");
        return Task.FromResult(new ModuleExistingServerImportProbe(module.GetServerName(settings), install, settings, warnings));
    }

    private static string Resolve(IGameServerModule module, string path)
    {
        var source = Path.GetFullPath(path);
        if (File.Exists(Path.Combine(source, module.Runtime.StartPath))) return source;
        var serverFiles = Path.Combine(source, "serverfiles");
        return File.Exists(Path.Combine(serverFiles, module.Runtime.StartPath)) ? serverFiles : source;
    }

    private static string? ReadUserDataFolder(string install)
    {
        var path = Path.Combine(install, "serverconfig.xml");
        if (!File.Exists(path)) return null;
        var document = System.Xml.Linq.XDocument.Load(path);
        var value = document.Descendants().FirstOrDefault(element =>
            element.Name.LocalName.Equals("property", StringComparison.OrdinalIgnoreCase) &&
            element.Attribute("name")?.Value.Equals("UserDataFolder", StringComparison.OrdinalIgnoreCase) == true)?.Attribute("value")?.Value;
        if (string.IsNullOrWhiteSpace(value)) return null;
        return Path.GetFullPath(Path.IsPathRooted(value) ? value : Path.Combine(install, value));
    }

    private static bool IsWithin(string root, string candidate)
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(root), Path.GetFullPath(candidate));
        return relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) && !Path.IsPathRooted(relative);
    }
}
