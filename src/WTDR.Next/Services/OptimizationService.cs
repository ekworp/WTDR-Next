using Microsoft.Win32;
using System.Diagnostics;
using System.Text.Json;
using WTDR.Next.Models;

namespace WTDR.Next.Services;

public sealed class OptimizationService
{
    private readonly FileLogger _logger = new();
    private readonly string _backupDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "WTDR.Next", "Backups");

    public async Task ApplyAsync(OptimizationProfile profile, bool dryRun, IProgress<string>? progress, CancellationToken token)
    {
        Directory.CreateDirectory(_backupDirectory);
        var backupPath = Path.Combine(_backupDirectory, $"{DateTime.Now:yyyyMMdd-HHmmss}-{Sanitize(profile.Name)}.json");
        var backup = new List<object>();
        foreach (var operation in profile.Operations)
        {
            token.ThrowIfCancellationRequested();
            progress?.Report($"{(dryRun ? "预览" : "应用")}优化：{operation.Target}");
            _logger.Info($"{(dryRun ? "DRY-RUN " : "")}优化 {operation.Type}: {operation.Target}");
            if (dryRun) continue;
            switch (operation.Type.ToLowerInvariant())
            {
                case "registry":
                    backup.Add(ApplyRegistry(operation));
                    break;
                case "service":
                    backup.Add(await ApplyServiceAsync(operation, token));
                    break;
                case "scheduledtask":
                    backup.Add(await ApplyScheduledTaskAsync(operation, token));
                    break;
                default:
                    throw new NotSupportedException($"不支持的优化类型：{operation.Type}");
            }
        }
        if (!dryRun) File.WriteAllText(backupPath, JsonSerializer.Serialize(backup, new JsonSerializerOptions { WriteIndented = true }));
        progress?.Report(dryRun ? "优化预览完成" : $"优化完成，备份：{backupPath}");
    }

    private static object ApplyRegistry(OptimizationOperation operation)
    {
        using var key = OpenHive(operation.Scope, operation.Path, writable: true);
        var previous = key.GetValue(operation.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        var value = ToRegistryValue(operation.Value, operation.ValueType);
        if (value is null) key.DeleteValue(operation.Name, throwOnMissingValue: false);
        else key.SetValue(operation.Name, value, ParseValueKind(operation.ValueType));
        return new { type = "registry", scope = operation.Scope, path = operation.Path, name = operation.Name, previous };
    }

    private static async Task<object> ApplyServiceAsync(OptimizationOperation operation, CancellationToken token)
    {
        await RunAsync("sc.exe", $"config \"{operation.Target}\" start= {operation.Value?.ToString()?.Trim('"') ?? "disabled"}", token);
        if (operation.Value?.ToString()?.Contains("disabled", StringComparison.OrdinalIgnoreCase) == true)
            await RunAsync("sc.exe", $"stop \"{operation.Target}\"", token, allowFailure: true);
        return new { type = "service", target = operation.Target };
    }

    private static async Task<object> ApplyScheduledTaskAsync(OptimizationOperation operation, CancellationToken token)
    {
        var action = operation.Value?.ToString()?.Trim('"') ?? "disable";
        await RunAsync("schtasks.exe", $"/Change /TN \"{operation.Target}\" /{action}", token);
        return new { type = "scheduledtask", target = operation.Target, action };
    }

    private static RegistryKey OpenHive(string scope, string path, bool writable)
    {
        var separator = path.IndexOf('\\');
        var hiveName = separator < 0 ? path : path[..separator];
        var subKey = separator < 0 ? "" : path[(separator + 1)..];
        var hive = hiveName.ToUpperInvariant() switch
        {
            "HKLM" or "HKEY_LOCAL_MACHINE" => Registry.LocalMachine,
            "HKCU" or "HKEY_CURRENT_USER" => Registry.CurrentUser,
            "HKU" or "HKEY_USERS" => Registry.Users,
            _ => throw new ArgumentException($"不支持的注册表 Hive：{hiveName}")
        };
        return hive.CreateSubKey(subKey, writable) ?? throw new InvalidOperationException($"无法打开注册表项：{path}");
    }

    private static object? ToRegistryValue(JsonElement? value, string type)
    {
        if (value is null) return null;
        return type.ToLowerInvariant() switch
        {
            "dword" => value.Value.GetInt32(),
            "qword" => value.Value.GetInt64(),
            "multistring" => value.Value.EnumerateArray().Select(x => x.GetString() ?? "").ToArray(),
            "binary" => Convert.FromBase64String(value.Value.GetString() ?? ""),
            _ => value.Value.GetString() ?? value.Value.ToString()
        };
    }

    private static RegistryValueKind ParseValueKind(string type) => type.ToLowerInvariant() switch
    {
        "dword" => RegistryValueKind.DWord,
        "qword" => RegistryValueKind.QWord,
        "multistring" => RegistryValueKind.MultiString,
        "expandstring" => RegistryValueKind.ExpandString,
        "binary" => RegistryValueKind.Binary,
        _ => RegistryValueKind.String
    };

    private static async Task RunAsync(string fileName, string arguments, CancellationToken token, bool allowFailure = false)
    {
        using var process = Process.Start(new ProcessStartInfo(fileName, arguments) { UseShellExecute = false, CreateNoWindow = true }) ?? throw new InvalidOperationException($"无法启动：{fileName}");
        await process.WaitForExitAsync(token);
        if (process.ExitCode != 0 && !allowFailure) throw new InvalidOperationException($"{fileName} 执行失败，返回码：{process.ExitCode}");
    }

    private static string Sanitize(string value) => string.Concat(value.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_'));
}
