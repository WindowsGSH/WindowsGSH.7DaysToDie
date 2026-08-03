using System.Text;
using System.Xml.Linq;
using WindowsGSH.Core.Modules;

namespace WindowsGSH.Modules.SevenDaysToDie;

public sealed class SevenDaysToDieModule : ManifestBackedGameServerModule, IModuleExistingServerImportCapability
{
    private const string ConfigFile = "serverconfig.xml";

    public bool CanImport(string path) => ExistingInstallImport.CanImport(this, path);

    public Task<ModuleExistingServerImportProbe> PreviewImportAsync(string path, CancellationToken cancellationToken) =>
        ExistingInstallImport.PreviewAsync(this, path, cancellationToken);

    protected override string BuildLaunchArguments(ServerInstance instance)
    {
        var logPath = Path.Combine(instance.InstallPath, "WindowsGSHData", "Logs", "server-output.log");
        var arguments = $"-logfile {Quote(logPath)} -quit -batchmode -nographics -configfile={ConfigFile} -dedicated";
        var additional = GetSetting(instance, "server.additionalArguments", "").Trim();
        return additional.Length == 0 ? arguments : $"{arguments} {additional}";
    }

    protected override async Task OnBeforeStartAsync(ServerInstance instance, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.Combine(instance.InstallPath, "WindowsGSHData", "Logs"));
        await WriteConfigFileSettingsAsync(instance, cancellationToken).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(instance.InstallPath, "steam_appid.txt"), "251570", new UTF8Encoding(false), cancellationToken).ConfigureAwait(false);
    }

    public override Task<IReadOnlyDictionary<string, object?>> ReadConfigFileSettingsAsync(
        ServerInstance instance,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyDictionary<string, object?>>(ReadSettings(instance.InstallPath));
    }

    public override Task WriteConfigFileSettingsAsync(ServerInstance instance, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = Path.Combine(instance.InstallPath, ConfigFile);
        var document = LoadOrCreate(path);
        var dataPath = Path.Combine(instance.InstallPath, "WindowsGSHData");

        Set(document, "ServerName", GetSetting(instance, "server.name", "7 Days to Die Dedicated Server"));
        Set(document, "ServerDescription", GetSetting(instance, "server.description", "A WindowsGSH 7 Days to Die server"));
        Set(document, "ServerPassword", GetSetting(instance, "server.password", ""));
        Set(document, "ServerVisibility", GetSetting(instance, "server.visibility", "2"));
        Set(document, "ServerPort", GetSetting(instance, "network.port", "26900"));
        Set(document, "ServerAllowCrossplay", Boolean(instance, "network.crossplay", true));
        Set(document, "ServerMaxPlayerCount", GetSetting(instance, "server.maxPlayers", "8"));
        Set(document, "GameWorld", GetSetting(instance, "server.world", "Navezgane"));
        Set(document, "GameName", GetSetting(instance, "server.gameName", "WindowsGSH"));
        Set(document, "WorldGenSeed", GetSetting(instance, "server.worldSeed", "WindowsGSH"));
        Set(document, "WorldGenSize", GetSetting(instance, "server.worldSize", "6144"));
        Set(document, "GameDifficulty", GetSetting(instance, "server.difficulty", "1"));
        Set(document, "EACEnabled", Boolean(instance, "security.eac", true));
        Set(document, "TelnetEnabled", Boolean(instance, "telnet.enabled", false));
        Set(document, "TelnetPort", GetSetting(instance, "telnet.port", "8081"));
        Set(document, "TelnetPassword", GetSetting(instance, "telnet.password", ""));
        Set(document, "WebDashboardEnabled", Boolean(instance, "web.enabled", false));
        Set(document, "WebDashboardPort", GetSetting(instance, "web.port", "8080"));
        Set(document, "EnableMapRendering", Boolean(instance, "web.mapRendering", false));
        Set(document, "UserDataFolder", dataPath);

        Directory.CreateDirectory(instance.InstallPath);
        Directory.CreateDirectory(dataPath);
        var temporaryPath = path + ".windowsgsh.tmp";
        try
        {
            using (var writer = new StreamWriter(temporaryPath, false, new UTF8Encoding(false)))
                document.Save(writer, SaveOptions.DisableFormatting);
            File.Move(temporaryPath, path, true);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
        return Task.CompletedTask;
    }

    internal static Dictionary<string, object?> ReadSettings(string installPath)
    {
        var result = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var path = Path.Combine(installPath, ConfigFile);
        if (!File.Exists(path)) return result;
        var document = XDocument.Load(path, LoadOptions.PreserveWhitespace);
        foreach (var property in document.Descendants().Where(element => element.Name.LocalName.Equals("property", StringComparison.OrdinalIgnoreCase)))
        {
            var name = property.Attribute("name")?.Value;
            var value = property.Attribute("value")?.Value ?? "";
            switch (name?.ToLowerInvariant())
            {
                case "servername": result["server.name"] = value; break;
                case "serverdescription": result["server.description"] = value; break;
                case "serverpassword": result["server.password"] = value; break;
                case "servervisibility": result["server.visibility"] = value; break;
                case "serverport": result["network.port"] = value; break;
                case "serverallowcrossplay": result["network.crossplay"] = ParseBoolean(value); break;
                case "servermaxplayercount": result["server.maxPlayers"] = value; break;
                case "gameworld": result["server.world"] = value; break;
                case "gamename": result["server.gameName"] = value; break;
                case "worldgenseed": result["server.worldSeed"] = value; break;
                case "worldgensize": result["server.worldSize"] = value; break;
                case "gamedifficulty": result["server.difficulty"] = value; break;
                case "eacenabled": result["security.eac"] = ParseBoolean(value); break;
                case "telnetenabled": result["telnet.enabled"] = ParseBoolean(value); break;
                case "telnetport": result["telnet.port"] = value; break;
                case "telnetpassword": result["telnet.password"] = value; break;
                case "webdashboardenabled": result["web.enabled"] = ParseBoolean(value); break;
                case "webdashboardport": result["web.port"] = value; break;
                case "enablemaprendering": result["web.mapRendering"] = ParseBoolean(value); break;
            }
        }
        return result;
    }

    private static XDocument LoadOrCreate(string path) => File.Exists(path)
        ? XDocument.Load(path, LoadOptions.PreserveWhitespace)
        : new XDocument(new XDeclaration("1.0", "UTF-8", null), new XElement("ServerSettings"));

    private static void Set(XDocument document, string name, string value)
    {
        var property = document.Descendants().FirstOrDefault(element =>
            element.Name.LocalName.Equals("property", StringComparison.OrdinalIgnoreCase) &&
            element.Attribute("name")?.Value.Equals(name, StringComparison.OrdinalIgnoreCase) == true);
        if (property == null)
        {
            property = new XElement("property", new XAttribute("name", name), new XAttribute("value", value));
            document.Root!.Add(new XText(Environment.NewLine + "  "), property, new XText(Environment.NewLine));
        }
        else
        {
            property.SetAttributeValue("value", value);
        }
    }

    private static string Boolean(ServerInstance instance, string key, bool fallback) =>
        instance.Settings.TryGetValue(key, out var value) && bool.TryParse(value?.ToString(), out var parsed) ? parsed.ToString().ToLowerInvariant() : fallback.ToString().ToLowerInvariant();
    private static bool ParseBoolean(string value) => bool.TryParse(value, out var parsed) && parsed;
    private static string Quote(string value) => $"\"{value.Replace("\"", "\\\"", StringComparison.Ordinal)}\"";
}
