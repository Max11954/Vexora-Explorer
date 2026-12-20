namespace VexoraExplorer.Models;

/// <summary>Zentrale Produkt- und Repository-Informationen.</summary>
public static class AppInfo
{
    public const string ProductName = "Vexora Explorer";
    public const string Version = "1.0.0";
    public const string VersionTag = "v" + Version;
    public const string Owner = "Max11954";
    public const string Repository = "Vexora-Explorer";
    public const string RepositoryUrl = "https://github.com/" + Owner + "/" + Repository;
    public const string ReleasesApiUrl = "https://api.github.com/repos/" + Owner + "/" + Repository + "/releases/latest";
    public const string LatestReleaseUrl = RepositoryUrl + "/releases/latest";
    public const string ReleaseAssetName = "VexoraExplorer-win-x64.zip";
    public const string ChecksumAssetName = "SHA256SUMS.txt";
    public const string InstallerUrl = "https://raw.githubusercontent.com/" + Owner + "/" + Repository + "/main/install.bat";
    public const string UninstallerUrl = "https://raw.githubusercontent.com/" + Owner + "/" + Repository + "/main/uninstall.bat";
    public const string UserAgent = "Vexora-Explorer";
}
