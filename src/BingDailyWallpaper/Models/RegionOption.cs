using BingDailyWallpaper.Services;

namespace BingDailyWallpaper.Models;

public sealed class RegionOption
{
    public string Code { get; }
    private readonly string _zhCn;
    private readonly string _zhTw;
    private readonly string _enUs;
    private readonly string _jaJp;
    private readonly string _koKr;

    public RegionOption(string code, string zhCn, string zhTw, string enUs, string jaJp, string koKr)
    {
        Code = code;
        _zhCn = zhCn;
        _zhTw = zhTw;
        _enUs = enUs;
        _jaJp = jaJp;
        _koKr = koKr;
    }

    public string GetLocalizedName(string? uiLang = null)
    {
        var lang = uiLang ?? LocalizationService.CurrentLanguage;
        return lang switch
        {
            "zh-TW" => _zhTw,
            "en-US" => _enUs,
            "ja-JP" => _jaJp,
            "ko-KR" => _koKr,
            _ => _zhCn
        };
    }

    public override string ToString() => $"{GetLocalizedName()} ({Code})";

    public static IReadOnlyList<RegionOption> SupportedRegions { get; } =
    [
        new("zh-CN", "中国大陆", "中國大陸", "China Mainland", "中国本土", "중국 본토"),
        new("zh-HK", "中国香港", "中國香港", "Hong Kong", "香港", "홍콩"),
        new("zh-TW", "中国台湾", "中國台灣", "Taiwan", "台湾", "대만"),
        new("en-US", "美国", "美國", "United States", "アメリカ", "미국"),
        new("ja-JP", "日本", "日本", "Japan", "日本", "일본"),
        new("ko-KR", "韩国", "韓國", "South Korea", "韓国", "대한민국"),
        new("en-GB", "英国", "英國", "United Kingdom", "イギリス", "영국"),
        new("de-DE", "德国", "德國", "Germany", "ドイツ", "독일"),
        new("fr-FR", "法国", "法國", "France", "フランス", "프랑스"),
        new("en-CA", "加拿大", "加拿大", "Canada", "カナダ", "캐나다"),
        new("en-AU", "澳大利亚", "澳洲", "Australia", "オーストラリア", "호주"),
        new("es-ES", "西班牙", "西班牙", "Spain", "スペイン", "스페인"),
        new("it-IT", "意大利", "義大利", "Italy", "イタリア", "이탈리아"),
        new("pt-BR", "巴西", "巴西", "Brazil", "ブラジル", "브라질"),
        new("en-IN", "印度", "印度", "India", "インド", "인도"),
        new("en-WW", "全球/国际", "全球/國際", "Global / International", "グローバル", "글로벌")
    ];
}
