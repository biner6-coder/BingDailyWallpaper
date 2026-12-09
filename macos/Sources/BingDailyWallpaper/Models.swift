import Foundation

enum DownloadResolutionMode: String, Codable, CaseIterable {
    case both = "Both"
    case only1080P = "Only1080P"
    case only4K = "Only4K"
}

enum AppThemeMode: String, Codable, CaseIterable {
    case light = "Light"
    case dark = "Dark"
}

enum AppInfo {
    static let appName = "BingDailyWallpaper"
    static let version = "0.3"
    static let githubRepoUrl = "https://github.com/biner6-coder/BingDailyWallpaper"
    static let githubReleasesUrl = "https://github.com/biner6-coder/BingDailyWallpaper/releases"
    static let githubLatestApi = "https://api.github.com/repos/biner6-coder/BingDailyWallpaper/releases/latest"

    static var architecture: String {
        #if arch(arm64)
        return "macos-arm64"
        #elseif arch(x86_64)
        return "macos-x86_64"
        #else
        return "macos"
        #endif
    }
}

struct AppSettings: Codable, Equatable {
    var downloadMode: DownloadResolutionMode = .both
    var folder1080P: String = AppSettings.defaultFolder1080P()
    var folder4K: String = AppSettings.defaultFolder4K()

    // Bookmarks for sandboxed / persistent user-selected directory access on macOS
    var folder1080PBookmark: Data? = nil
    var folder4KBookmark: Data? = nil

    var startupDelayFetchEnabled: Bool = true
    var startupDelayMinutes: Int = 1

    var dailyScheduleEnabled: Bool = true
    var updateHour: Int = 8
    var updateMinute: Int = 0

    var region: String = "zh-CN"

    var autoCleanupEnabled: Bool = true
    var retentionDays: Int = 30

    var autoStartAtLogin: Bool = true
    var minimizeToMenuBarOnClose: Bool = true

    var language: String = AppSettings.detectDefaultLanguage()
    var theme: AppThemeMode = .light

    var lastAutoUpdateDate: String = ""
    var lastScheduledTriggerKey: String = ""
    var currentWallpaperPath: String = ""

    var formattedScheduleTime: String {
        String(format: "%02d:%02d", min(max(updateHour, 0), 23), min(max(updateMinute, 0), 59))
    }

    static func defaultPicturesRoot() -> String {
        if let picUrl = FileManager.default.urls(for: .picturesDirectory, in: .userDomainMask).first {
            return picUrl.appendingPathComponent("BingDailyWallpaper", isDirectory: true).path
        }
        return (NSHomeDirectory() as NSString).appendingPathComponent("Pictures/BingDailyWallpaper")
    }

    static func defaultFolder1080P() -> String {
        (defaultPicturesRoot() as NSString).appendingPathComponent("1080P")
    }

    static func defaultFolder4K() -> String {
        (defaultPicturesRoot() as NSString).appendingPathComponent("4K")
    }

    static func detectDefaultLanguage() -> String {
        let preferred = Locale.preferredLanguages.first ?? "zh-CN"
        let lower = preferred.lowercased()
        if lower.contains("zh-hant") || lower.hasPrefix("zh-tw") || lower.hasPrefix("zh-hk") || lower.hasPrefix("zh-mo") {
            return "zh-TW"
        }
        if lower.hasPrefix("zh") { return "zh-CN" }
        if lower.hasPrefix("ja") { return "ja-JP" }
        if lower.hasPrefix("ko") { return "ko-KR" }
        if lower.hasPrefix("en") { return "en-US" }
        return "zh-CN"
    }

    mutating func normalize() {
        if folder1080P.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
            folder1080P = AppSettings.defaultFolder1080P()
        }
        if folder4K.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
            folder4K = AppSettings.defaultFolder4K()
        }
        startupDelayMinutes = min(max(startupDelayMinutes, 1), 1440)
        updateHour = min(max(updateHour, 0), 23)
        updateMinute = min(max(updateMinute, 0), 59)
        if region.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
            region = "zh-CN"
        }
        let validLangs = ["zh-CN", "zh-TW", "en-US", "ja-JP", "ko-KR"]
        if !validLangs.contains(language) {
            language = AppSettings.detectDefaultLanguage()
        }
        retentionDays = min(max(retentionDays, 1), 3650)
    }
}

struct WallpaperMetadata: Codable, Identifiable, Equatable {
    var id: String
    var date: String
    var title: String
    var copyright: String
    var copyrightLink: String
    var region: String
    var urlBase: String
    var url1080P: String
    var url4K: String
    var localPath1080P: String?
    var localPath4K: String?
    var fetchedAt: Date = Date()

    var has4KFile: Bool {
        guard let p = localPath4K, !p.isEmpty else { return false }
        return FileManager.default.fileExists(atPath: p)
    }

    var has1080PFile: Bool {
        guard let p = localPath1080P, !p.isEmpty else { return false }
        return FileManager.default.fileExists(atPath: p)
    }

    var preferredLocalPath: String? {
        if has4KFile { return localPath4K }
        if has1080PFile { return localPath1080P }
        return nil
    }

    func resolutionBadge(onlineLabel: String) -> String {
        if has4KFile && has1080PFile { return "4K + 1080P" }
        if has4KFile { return "4K UHD" }
        if has1080PFile { return "1080P" }
        return onlineLabel
    }

    func displayTitle(language: String, fallbackLabel: String) -> String {
        if !title.isEmpty {
            return language == "zh-TW" ? ChineseConverter.toTraditional(title) : title
        }
        return date.isEmpty ? fallbackLabel : "\(fallbackLabel) (\(date))"
    }

    func displayCopyright(language: String) -> String {
        if copyright.isEmpty { return "" }
        return language == "zh-TW" ? ChineseConverter.toTraditional(copyright) : copyright
    }

    func extractAssetKey() -> String? {
        guard !urlBase.isEmpty, let range = urlBase.range(of: "OHR.", options: .caseInsensitive) else {
            return nil
        }
        let tail = String(urlBase[range.lowerBound...])
        if let uIdx = tail.firstIndex(of: "_") {
            return String(tail[..<uIdx])
        }
        if let aIdx = tail.firstIndex(of: "&") {
            return String(tail[..<aIdx])
        }
        return tail
    }
}

struct RegionOption: Identifiable, Hashable {
    let code: String
    let zhCN: String
    let zhTW: String
    let enUS: String
    let jaJP: String
    let koKR: String

    var id: String { code }

    func displayName(for language: String) -> String {
        let name: String
        switch language {
        case "zh-TW": name = zhTW
        case "en-US": name = enUS
        case "ja-JP": name = jaJP
        case "ko-KR": name = koKR
        default: name = zhCN
        }
        return "\(name) (\(code))"
    }

    static let supported: [RegionOption] = [
        RegionOption(code: "zh-CN", zhCN: "中国大陆", zhTW: "中國大陸", enUS: "China Mainland", jaJP: "中国本土", koKR: "중국 본토"),
        RegionOption(code: "zh-HK", zhCN: "中国香港", zhTW: "中國香港", enUS: "Hong Kong", jaJP: "香港", koKR: "홍콩"),
        RegionOption(code: "zh-TW", zhCN: "中国台湾", zhTW: "中國台灣", enUS: "Taiwan", jaJP: "台湾", koKR: "대만"),
        RegionOption(code: "en-US", zhCN: "美国", zhTW: "美國", enUS: "United States", jaJP: "アメリカ", koKR: "미국"),
        RegionOption(code: "ja-JP", zhCN: "日本", zhTW: "日本", enUS: "Japan", jaJP: "日本", koKR: "일본"),
        RegionOption(code: "ko-KR", zhCN: "韩国", zhTW: "韓國", enUS: "South Korea", jaJP: "韓国", koKR: "대한민국"),
        RegionOption(code: "en-GB", zhCN: "英国", zhTW: "英國", enUS: "United Kingdom", jaJP: "イギリス", koKR: "영국"),
        RegionOption(code: "de-DE", zhCN: "德国", zhTW: "德國", enUS: "Germany", jaJP: "ドイツ", koKR: "독일"),
        RegionOption(code: "fr-FR", zhCN: "法国", zhTW: "法國", enUS: "France", jaJP: "フランス", koKR: "프랑스"),
        RegionOption(code: "en-CA", zhCN: "加拿大", zhTW: "加拿大", enUS: "Canada", jaJP: "カナダ", koKR: "캐나다"),
        RegionOption(code: "en-AU", zhCN: "澳大利亚", zhTW: "澳洲", enUS: "Australia", jaJP: "オーストラリア", koKR: "호주"),
        RegionOption(code: "es-ES", zhCN: "西班牙", zhTW: "西班牙", enUS: "Spain", jaJP: "スペイン", koKR: "스페인"),
        RegionOption(code: "it-IT", zhCN: "意大利", zhTW: "義大利", enUS: "Italy", jaJP: "イタリア", koKR: "이탈리아"),
        RegionOption(code: "pt-BR", zhCN: "巴西", zhTW: "巴西", enUS: "Brazil", jaJP: "ブラジル", koKR: "브라질"),
        RegionOption(code: "en-IN", zhCN: "印度", zhTW: "印度", enUS: "India", jaJP: "インド", koKR: "인도"),
        RegionOption(code: "en-WW", zhCN: "全球/国际", zhTW: "全球/國際", enUS: "Global / International", jaJP: "グローバル", koKR: "글로벌")
    ]
}

enum ChineseConverter {
    static func toTraditional(_ text: String) -> String {
        guard !text.isEmpty else { return text }
        let mutable = NSMutableString(string: text) as CFMutableString
        CFStringTransform(mutable, nil, "Hans-Hant" as CFString, false)
        return mutable as String
    }

    static func containsChinese(_ text: String) -> Bool {
        for scalar in text.unicodeScalars {
            if scalar.value >= 0x4E00 && scalar.value <= 0x9FFF {
                return true
            }
        }
        return false
    }

    static func containsCjkOrKanaOrHangul(_ text: String) -> Bool {
        for scalar in text.unicodeScalars {
            let v = scalar.value
            if (v >= 0x3000 && v <= 0x9FFF) || (v >= 0xAC00 && v <= 0xD7AF) || (v >= 0xFF01 && v <= 0xFF60) {
                return true
            }
        }
        return false
    }
}
