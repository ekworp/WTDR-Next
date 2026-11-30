using System.Text.Json;

namespace WTDR.Next.Models;

public sealed class OptimizationProfile
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public List<OptimizationOperation> Operations { get; set; } = [];
}

public sealed class OptimizationOperation
{
    public string Type { get; set; } = "";
    public string Target { get; set; } = "";
    public string Scope { get; set; } = "Machine";
    public string Path { get; set; } = "";
    public string Name { get; set; } = "";
    public string ValueType { get; set; } = "String";
    public JsonElement? Value { get; set; }
}
