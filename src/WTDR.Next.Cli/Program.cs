using System.Security.Principal;
using WTDR.Next.Models;
using WTDR.Next.Services;

return await Cli.RunAsync(args);

internal static class Cli
{
    public static async Task<int> RunAsync(string[] args)
    {
        try
        {
            if (args.Length == 0 || IsHelp(args[0])) { PrintHelp(); return 0; }
            return args[0].ToLowerInvariant() switch
            {
                "info" => Info(),
                "apply-config" => await ApplyConfigAsync(args[1..]),
                "apply-pack" => await ApplyPackAsync(args[1..]),
                "optimize" => await OptimizeAsync(args[1..]),
                "image" => await ImageAsync(args[1..]),
                _ => Fail($"未知命令：{args[0]}")
            };
        }
        catch (UnauthorizedAccessException ex) { return Fail($"权限不足：{ex.Message}", 3); }
        catch (ArgumentException ex) { return Fail($"参数错误：{ex.Message}", 1); }
        catch (Exception ex) { Console.Error.WriteLine($"错误：{ex.Message}"); return 4; }
    }

    private static int Info()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var admin = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        Console.WriteLine($"WTDR.Next CLI");
        Console.WriteLine($"系统：{Environment.OSVersion}");
        Console.WriteLine($"架构：{(Environment.Is64BitOperatingSystem ? "X64" : "X86")}");
        Console.WriteLine($"身份：{identity.Name}");
        Console.WriteLine($"管理员：{admin}");
        Console.WriteLine($"系统盘：{Path.GetPathRoot(Environment.SystemDirectory)}");
        return 0;
    }

    private static async Task<int> ApplyConfigAsync(string[] args)
    {
        var config = RequiredOption(args, "--config", Path.Combine(AppContext.BaseDirectory, "WTDR_Config.ini"));
        var mode = RequiredOption(args, "--mode", "deploy");
        if (!ConfirmRunningSystemOperation(args, $"执行配置并修改当前运行系统（模式：{mode}）")) return 6;
        var loaded = new WtdrConfigurationLoader().Load(config);
        var progress = ConsoleProgress();
        var engine = new TaskEngine();
        var stages = mode.ToLowerInvariant() switch
        {
            "deploy" => new[] { "ReadyDeploy", "Deploying", "DeployOK" },
            "desktop" => new[] { "FirstLogon", "FirstDesktop" },
            "update" => new[] { "OSUpdate", "OSUpdateDesktop" },
            _ => throw new ArgumentException($"不支持的模式：{mode}")
        };
        foreach (var stage in stages) await engine.RunStageAsync(loaded, stage, progress, CancellationToken.None);
        Console.WriteLine("配置执行完成。");
        return 0;
    }

    private static async Task<int> ApplyPackAsync(string[] args)
    {
        var pack = RequiredOption(args, "--pack");
        var mode = NormalizeMode(RequiredOption(args, "--mode", "deploy"));
        if (!ConfirmRunningSystemOperation(args, $"应用软件包并修改当前运行系统（模式：{mode}）")) return 6;
        var info = new PackInfo(Path.GetFileName(pack), pack, Path.GetExtension(pack).Equals(".7z", StringComparison.OrdinalIgnoreCase));
        await new PackService().ApplyAsync(info, mode, ConsoleProgress(), CancellationToken.None);
        Console.WriteLine("软件包应用完成。");
        return 0;
    }

    private static async Task<int> OptimizeAsync(string[] args)
    {
        var profilePath = RequiredOption(args, "--profile");
        var dryRun = args.Contains("--dry-run", StringComparer.OrdinalIgnoreCase);
        if (!dryRun && !ConfirmRunningSystemOperation(args, "应用优化 Profile 并修改当前运行系统")) return 6;
        var profile = new OptimizationProfileLoader().Load(profilePath);
        await new OptimizationService().ApplyAsync(profile, dryRun, ConsoleProgress(), CancellationToken.None);
        return 0;
    }

    private static async Task<int> ImageAsync(string[] args)
    {
        if (args.Length == 0) return Fail("image 需要 info 或 apply");
        var service = new ImageService();
        if (args[0].Equals("info", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine(await service.GetImageInfoAsync(RequiredOption(args[1..], "--image"), CancellationToken.None));
            return 0;
        }
        if (args[0].Equals("apply", StringComparison.OrdinalIgnoreCase))
        {
            var image = RequiredOption(args[1..], "--image");
            var target = RequiredOption(args[1..], "--target");
            var index = int.Parse(RequiredOption(args[1..], "--index", "1"));
            await service.ApplyImageAsync(image, index, target, ConsoleProgress(), CancellationToken.None);
            return 0;
        }
        return Fail($"未知 image 命令：{args[0]}");
    }

    private static Progress<string> ConsoleProgress() => new(message => Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {message}"));
    private static bool IsHelp(string value) => value is "-h" or "--help" or "help";
    private static int Fail(string message, int code = 1) { Console.Error.WriteLine(message); return code; }
    private static string NormalizeMode(string mode) => mode.ToLowerInvariant() switch
    {
        "deploy" => "Deploy",
        "desktop" => "Desktop",
        "update" => "Update",
        _ => throw new ArgumentException($"不支持的模式：{mode}")
    };
    private static bool ConfirmRunningSystemOperation(string[] args, string description)
    {
        if (args.Contains("--yes", StringComparer.OrdinalIgnoreCase)) return true;

        Console.WriteLine($"警告：此操作将{description}。");
        Console.Write("继续吗？输入 yes 确认：");
        var answer = Console.ReadLine();
        if (answer?.Trim().Equals("yes", StringComparison.OrdinalIgnoreCase) == true) return true;

        Console.Error.WriteLine("操作已取消。");
        return false;
    }
    private static string RequiredOption(string[] args, string name, string? fallback = null)
    {
        var index = Array.FindIndex(args, x => x.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (index >= 0 && index + 1 < args.Length) return args[index + 1];
        if (fallback is not null) return fallback;
        throw new ArgumentException($"缺少参数：{name}");
    }

    private static void PrintHelp() => Console.WriteLine("""
WTDR.Next CLI
  info
  apply-config [--config WTDR_Config.ini] [--mode deploy|desktop|update] [--yes]
  apply-pack --pack file.Pack [--mode deploy|desktop] [--yes]
  optimize --profile Profiles\Balanced.json [--dry-run] [--yes]
  image info --image Windows.esd
  image apply --image Windows.esd --index 1 --target D:\Mount
""");
}
