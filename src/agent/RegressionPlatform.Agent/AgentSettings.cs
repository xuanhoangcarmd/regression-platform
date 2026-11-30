using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace RegressionPlatform.Agent;

/// <summary>
/// Remembered connection settings for the current Windows user (%LOCALAPPDATA%\RegressionAgent\settings.json).
/// The token is encrypted with Windows DPAPI (CurrentUser), so the file is useless on another account or machine.
/// Nothing else is stored — plans (URLs, headers with secrets, bodies) never touch the disk.
/// </summary>
public sealed class AgentSettings
{
    public string ServerUrl { get; set; } = string.Empty;

    /// <summary>DPAPI-protected token, base64.</summary>
    public string? ProtectedToken { get; set; }

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "RegressionAgent",
        "settings.json"
    );

    public string Token
    {
        get
        {
            if (string.IsNullOrEmpty(ProtectedToken))
            {
                return string.Empty;
            }
            try
            {
                var bytes = ProtectedData.Unprotect(Convert.FromBase64String(ProtectedToken), null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(bytes);
            }
            catch (Exception)
            {
                return string.Empty; // copied from another user / corrupted — ask again
            }
        }
        set =>
            ProtectedToken = string.IsNullOrEmpty(value)
                ? null
                : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser));
    }

    public static AgentSettings Load()
    {
        try
        {
            return File.Exists(FilePath)
                ? JsonSerializer.Deserialize<AgentSettings>(File.ReadAllText(FilePath)) ?? new AgentSettings()
                : new AgentSettings();
        }
        catch (Exception)
        {
            return new AgentSettings();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
