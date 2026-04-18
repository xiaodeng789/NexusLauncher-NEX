using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using Newtonsoft.Json;
using NexusLauncher.Core;

namespace NexusLauncher.Modules;

public class MicrosoftAuthResult
{
    public string? AccessToken { get; set; }
    public string? RefreshToken { get; set; }
    public string? PlayerName { get; set; }
    public string? Uuid { get; set; }
    public bool IsSuccess { get; set; }
    public string? Error { get; set; }
}

public class AuthService
{
    private static readonly HttpClient _http = new();

    public static MicrosoftAuthResult CreateOfflineAccount(string playerName)
    {
        return new MicrosoftAuthResult
        {
            AccessToken = "0",
            PlayerName = playerName,
            Uuid = GenerateOfflineUuid(playerName),
            IsSuccess = true
        };
    }

    public static async Task<MicrosoftAuthResult> MicrosoftLoginAsync()
    {
        try
        {
            // TODO: 实现微软登录流程
            return new MicrosoftAuthResult
            {
                IsSuccess = false,
                Error = "微软登录功能尚未实现"
            };
        }
        catch (Exception ex)
        {
            return new MicrosoftAuthResult
            {
                IsSuccess = false,
                Error = ex.Message
            };
        }
    }

    private static string GenerateOfflineUuid(string playerName)
    {
        using var md5 = System.Security.Cryptography.MD5.Create();
        var bytes = Encoding.UTF8.GetBytes("OfflinePlayer:" + playerName);
        var hash = md5.ComputeHash(bytes);
        
        // UUID v3 格式
        hash[6] &= 0x0F;
        hash[6] |= 0x30;
        hash[8] &= 0x3F;
        hash[8] |= 0x80;
        
        return $"{BitConverter.ToString(hash, 0, 4).Replace("-", "").ToLower()}-" +
               $"{BitConverter.ToString(hash, 4, 2).Replace("-", "").ToLower()}-" +
               $"{BitConverter.ToString(hash, 6, 2).Replace("-", "").ToLower()}-" +
               $"{BitConverter.ToString(hash, 8, 2).Replace("-", "").ToLower()}-" +
               $"{BitConverter.ToString(hash, 10, 6).Replace("-", "").ToLower()}";
    }
}
