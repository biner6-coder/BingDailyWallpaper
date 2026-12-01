namespace BingDailyWallpaper.Models;

public sealed record RegionOption(string Code, string DisplayName)
{
    public override string ToString() => $"{DisplayName} ({Code})";

    public static IReadOnlyList<RegionOption> SupportedRegions { get; } =
    [
        new("zh-CN", "中国大陆"),
        new("zh-HK", "中国香港"),
        new("zh-TW", "中国台湾"),
        new("en-US", "美国"),
        new("ja-JP", "日本"),
        new("en-GB", "英国"),
        new("de-DE", "德国"),
        new("fr-FR", "法国"),
        new("en-CA", "加拿大"),
        new("en-AU", "澳大利亚"),
        new("es-ES", "西班牙"),
        new("it-IT", "意大利"),
        new("pt-BR", "巴西"),
        new("en-IN", "印度"),
        new("en-WW", "全球/国际")
    ];
}
