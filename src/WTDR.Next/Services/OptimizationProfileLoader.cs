using System.Text.Json;
using WTDR.Next.Models;

namespace WTDR.Next.Services;

public sealed class OptimizationProfileLoader
{
    public OptimizationProfile Load(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("找不到优化配置", path);
        return JsonSerializer.Deserialize<OptimizationProfile>(File.ReadAllText(path), new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("优化配置为空或格式无效");
    }
}
