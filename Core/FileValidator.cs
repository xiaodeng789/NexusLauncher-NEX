using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace NexusLauncher.Core;

/// <summary>
/// 文件验证工具类，提供SHA1校验、文件签名验证等功能
/// </summary>
public static class FileValidator
{
    /// <summary>
    /// 计算文件的SHA1哈希值
    /// </summary>
    /// <param name="filePath">文件路径</param>
    /// <returns>SHA1哈希值（小写十六进制字符串），失败返回null</returns>
    public static string? CalculateSha1(string? filePath)
    {
        try
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return null;

            using var stream = File.OpenRead(filePath);
            using var sha1 = SHA1.Create();
            var hash = sha1.ComputeHash(stream);
            return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"计算SHA1失败: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// 计算流的SHA1哈希值
    /// </summary>
    /// <param name="stream">数据流</param>
    /// <returns>SHA1哈希值（小写十六进制字符串）</returns>
    public static string CalculateSha1(Stream stream)
    {
        using var sha1 = SHA1.Create();
        var hash = sha1.ComputeHash(stream);
        return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
    }

    /// <summary>
    /// 验证文件是否完整正确
    /// </summary>
    /// <param name="filePath">文件路径</param>
    /// <param name="expectedSha1">预期的SHA1哈希值（可选）</param>
    /// <param name="expectedSize">预期的文件大小（可选）</param>
    /// <returns>验证结果</returns>
    public static bool ValidateFile(string filePath, string? expectedSha1 = null, long expectedSize = 0)
    {
        try
        {
            if (!File.Exists(filePath))
                return false;

            var fileInfo = new FileInfo(filePath);

            // 检查文件大小
            if (expectedSize > 0 && fileInfo.Length != expectedSize)
            {
                System.Diagnostics.Debug.WriteLine($"文件大小不匹配: 预期 {expectedSize}, 实际 {fileInfo.Length}");
                return false;
            }

            // 检查SHA1
            if (!string.IsNullOrEmpty(expectedSha1))
            {
                var actualSha1 = CalculateSha1(filePath);
                if (actualSha1 == null)
                    return false;

                if (!actualSha1.Equals(expectedSha1, StringComparison.OrdinalIgnoreCase))
                {
                    System.Diagnostics.Debug.WriteLine($"SHA1不匹配: 预期 {expectedSha1}, 实际 {actualSha1}");
                    return false;
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"验证文件失败: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// 检查文件是否为有效的ZIP文件（用于验证JAR文件）
    /// </summary>
    /// <param name="filePath">文件路径</param>
    /// <returns>是否为有效的ZIP文件</returns>
    public static bool IsValidZipFile(string? filePath)
    {
        try
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return false;

            using var stream = File.OpenRead(filePath);
            if (stream.Length < 4)
                return false;

            using var reader = new BinaryReader(stream);
            var signature = reader.ReadBytes(4);

            // ZIP文件签名: PK\x03\x04 或 PK\x05\x06 (空ZIP) 或 PK\x07\x08 (分卷)
            return signature.Length >= 4 &&
                   signature[0] == 0x50 && signature[1] == 0x4B &&
                   (signature[2] == 0x03 || signature[2] == 0x05 || signature[2] == 0x07) &&
                   (signature[3] == 0x04 || signature[3] == 0x06 || signature[3] == 0x08);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 检查文件是否为有效的JAR文件
    /// </summary>
    /// <param name="filePath">文件路径</param>
    /// <returns>是否为有效的JAR文件</returns>
    public static bool IsValidJarFile(string? filePath)
    {
        // JAR文件本质上是ZIP文件
        if (!IsValidZipFile(filePath))
            return false;

        try
        {
            if (string.IsNullOrEmpty(filePath))
                return false;

            // 进一步检查是否包含META-INF/MANIFEST.MF
            using var archive = System.IO.Compression.ZipFile.OpenRead(filePath);
            foreach (var entry in archive.Entries)
            {
                if (entry.FullName.Equals("META-INF/MANIFEST.MF", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 检查HTTP内容类型是否表示错误页面
    /// </summary>
    /// <param name="contentType">内容类型</param>
    /// <returns>是否为错误页面</returns>
    public static bool IsErrorContentType(string? contentType)
    {
        if (string.IsNullOrEmpty(contentType))
            return false;

        var lowerContentType = contentType.ToLowerInvariant();
        // 将HTML和包含错误信息的内容类型视为错误页面
        // 不再将所有text/plain视为错误类型，只在特定情况下判断
        return lowerContentType.Contains("text/html") || 
               lowerContentType.Contains("application/json") && lowerContentType.Contains("error") ||
               lowerContentType.Contains("text/xml") && lowerContentType.Contains("error") ||
               lowerContentType.Contains("application/xml") && lowerContentType.Contains("error") ||
               lowerContentType.Contains("text/javascript") && lowerContentType.Contains("error") ||
               lowerContentType.Contains("application/javascript") && lowerContentType.Contains("error");
    }

    /// <summary>
    /// 检查文件是否为有效的图像文件
    /// </summary>
    /// <param name="filePath">文件路径</param>
    /// <returns>是否为有效的图像文件</returns>
    public static bool IsValidImageFile(string? filePath)
    {
        try
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return false;

            using var stream = File.OpenRead(filePath);
            using var image = System.Drawing.Image.FromStream(stream);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 检查文件是否为有效的JSON文件
    /// </summary>
    /// <param name="filePath">文件路径</param>
    /// <returns>是否为有效的JSON文件</returns>
    public static bool IsValidJsonFile(string? filePath)
    {
        try
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return false;

            var content = File.ReadAllText(filePath);
            Newtonsoft.Json.Linq.JToken.Parse(content);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 检查文件是否为有效的文本文件
    /// </summary>
    /// <param name="filePath">文件路径</param>
    /// <returns>是否为有效的文本文件</returns>
    public static bool IsValidTextFile(string? filePath)
    {
        try
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return false;

            using var stream = File.OpenRead(filePath);
            using var reader = new StreamReader(stream, Encoding.UTF8, true);
            while (reader.Peek() >= 0)
            {
                reader.Read();
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 检查文件是否为有效的可执行文件
    /// </summary>
    /// <param name="filePath">文件路径</param>
    /// <returns>是否为有效的可执行文件</returns>
    public static bool IsValidExecutableFile(string? filePath)
    {
        try
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath) || !Path.GetExtension(filePath).Equals(".exe", StringComparison.OrdinalIgnoreCase))
                return false;

            using var stream = File.OpenRead(filePath);
            if (stream.Length < 2)
                return false;

            using var reader = new BinaryReader(stream);
            var signature = reader.ReadUInt16();
            return signature == 0x5A4D; // MZ signature
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 获取文件的详细验证信息
    /// </summary>
    /// <param name="filePath">文件路径</param>
    /// <returns>验证信息</returns>
    public static FileValidationInfo GetValidationInfo(string? filePath)
    {
        var info = new FileValidationInfo();

        try
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                info.Exists = false;
                return info;
            }

            info.Exists = true;
            var fileInfo = new FileInfo(filePath);
            info.Size = fileInfo.Length;
            info.Sha1 = CalculateSha1(filePath);
            info.IsValidZip = IsValidZipFile(filePath);
            info.IsValidJar = info.IsValidZip && Path.GetExtension(filePath).Equals(".jar", StringComparison.OrdinalIgnoreCase) 
                ? IsValidJarFile(filePath) 
                : false;
            info.IsValidJson = Path.GetExtension(filePath).Equals(".json", StringComparison.OrdinalIgnoreCase) 
                ? IsValidJsonFile(filePath) 
                : false;
            info.IsValidText = Path.GetExtension(filePath).Equals(".txt", StringComparison.OrdinalIgnoreCase) 
                ? IsValidTextFile(filePath) 
                : false;
            info.IsValidExecutable = Path.GetExtension(filePath).Equals(".exe", StringComparison.OrdinalIgnoreCase) 
                ? IsValidExecutableFile(filePath) 
                : false;
            info.IsValidImage = IsValidImageFile(filePath);
        }
        catch (Exception ex)
        {
            info.Error = ex.Message;
        }

        return info;
    }

    /// <summary>
    /// 安全删除文件（即使文件被占用也尝试删除）
    /// </summary>
    /// <param name="filePath">文件路径</param>
    /// <returns>是否成功删除</returns>
    public static bool SafeDelete(string? filePath)
    {
        try
        {
            if (string.IsNullOrEmpty(filePath))
                return true;

            if (File.Exists(filePath))
            {
                File.Delete(filePath);
                return true;
            }
            return true;
        }
        catch
        {
            // 尝试重命名后删除
            try
            {
                if (string.IsNullOrEmpty(filePath))
                    return false;

                var tempPath = filePath + ".old" + Guid.NewGuid().ToString("N")[..4];
                File.Move(filePath, tempPath);
                File.Delete(tempPath);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    /// <summary>
    /// 格式化字节数为可读字符串
    /// </summary>
    public static string FormatBytes(long bytes)
    {
        return bytes switch
        {
            >= 1024L * 1024 * 1024 * 1024 => $"{bytes / 1024.0 / 1024 / 1024 / 1024:F2} TB",
            >= 1024L * 1024 * 1024 => $"{bytes / 1024.0 / 1024 / 1024:F2} GB",
            >= 1024L * 1024 => $"{bytes / 1024.0 / 1024:F2} MB",
            >= 1024L => $"{bytes / 1024.0:F2} KB",
            _ => $"{bytes} B"
        };
    }
}

/// <summary>
/// 文件验证信息
/// </summary>
public class FileValidationInfo
{
    public bool Exists { get; set; }
    public long Size { get; set; }
    public string? Sha1 { get; set; }
    public bool IsValidZip { get; set; }
    public bool IsValidJar { get; set; }
    public bool IsValidJson { get; set; }
    public bool IsValidText { get; set; }
    public bool IsValidExecutable { get; set; }
    public bool IsValidImage { get; set; }
    public string? Error { get; set; }

    public override string ToString()
    {
        if (!Exists)
            return "文件不存在";
        if (!string.IsNullOrEmpty(Error))
            return $"错误: {Error}";

        var sb = new StringBuilder();
        sb.AppendLine($"大小: {Size} bytes ({FileValidator.FormatBytes(Size)})");
        sb.AppendLine($"SHA1: {Sha1 ?? "N/A"}");
        sb.AppendLine($"有效ZIP: {IsValidZip}");
        sb.AppendLine($"有效JAR: {IsValidJar}");
        sb.AppendLine($"有效JSON: {IsValidJson}");
        sb.AppendLine($"有效文本: {IsValidText}");
        sb.AppendLine($"有效可执行文件: {IsValidExecutable}");
        sb.AppendLine($"有效图像: {IsValidImage}");
        return sb.ToString();
    }
}
