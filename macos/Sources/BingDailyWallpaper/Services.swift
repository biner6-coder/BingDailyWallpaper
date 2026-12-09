import AppKit
import Foundation

enum AppStoragePaths {
    static var appSupportDir: URL {
        let base = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask).first
            ?? URL(fileURLWithPath: (NSHomeDirectory() as NSString).appendingPathComponent("Library/Application Support"))
        let dir = base.appendingPathComponent("BingDailyWallpaper", isDirectory: true)
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        return dir
    }

    static var settingsURL: URL { appSupportDir.appendingPathComponent("settings.json") }
    static var historyURL: URL { appSupportDir.appendingPathComponent("history.json") }
    static var logURL: URL { appSupportDir.appendingPathComponent("app.log") }
}

enum AppLogger {
    static func info(_ msg: String) { write("INFO", msg) }
    static func warn(_ msg: String) { write("WARN", msg) }
    static func error(_ msg: String) { write("ERROR", msg) }

    private static func write(_ level: String, _ msg: String) {
        let formatter = ISO8601DateFormatter()
        let line = "[\(formatter.string(from: Date()))] [\(level)] \(msg)\n"
        let url = AppStoragePaths.logURL
        if let data = line.data(using: .utf8) {
            if FileManager.default.fileExists(atPath: url.path),
               let handle = try? FileHandle(forWritingTo: url) {
                defer { try? handle.close() }
                _ = try? handle.seekToEnd()
                try? handle.write(contentsOf: data)
            } else {
                try? data.write(to: url)
            }
        }
    }
}

final class SettingsStore {
    static let shared = SettingsStore()
    private let encoder: JSONEncoder = {
        let e = JSONEncoder()
        e.outputFormatting = [.prettyPrinted, .sortedKeys]
        return e
    }()
    private let decoder = JSONDecoder()

    func load() -> AppSettings {
        let url = AppStoragePaths.settingsURL
        if let data = try? Data(contentsOf: url),
           var loaded = try? decoder.decode(AppSettings.self, from: data) {
            loaded.normalize()
            return loaded
        }
        var defaults = AppSettings()
        defaults.normalize()
        save(defaults)
        return defaults
    }

    func save(_ settings: AppSettings) {
        var copy = settings
        copy.normalize()
        guard let data = try? encoder.encode(copy) else { return }
        let tmp = AppStoragePaths.settingsURL.appendingPathExtension("tmp")
        do {
            try data.write(to: tmp, options: .atomic)
            if FileManager.default.fileExists(atPath: AppStoragePaths.settingsURL.path) {
                try FileManager.default.removeItem(at: AppStoragePaths.settingsURL)
            }
            try FileManager.default.moveItem(at: tmp, to: AppStoragePaths.settingsURL)
        } catch {
            AppLogger.warn("Failed to save settings: \(error.localizedDescription)")
        }
    }
}

/// Manages user-selected folder bookmarks so custom folders remain writable across restarts on macOS.
final class FolderAccessManager {
    static let shared = FolderAccessManager()
    private var activeSecurityURLs: [URL] = []

    func activateSavedBookmarks(settings: inout AppSettings) {
        stopAll()
        if let bm1080 = settings.folder1080PBookmark,
           let resolved1080 = resolveBookmark(bm1080, updatedBookmark: &settings.folder1080PBookmark) {
            settings.folder1080P = resolved1080.path
        }
        if let bm4K = settings.folder4KBookmark,
           let resolved4K = resolveBookmark(bm4K, updatedBookmark: &settings.folder4KBookmark) {
            settings.folder4K = resolved4K.path
        }
    }

    func createBookmark(for url: URL) -> Data? {
        if let securityBm = try? url.bookmarkData(options: [.withSecurityScope], includingResourceValuesForKeys: nil, relativeTo: nil) {
            return securityBm
        }
        return try? url.bookmarkData(options: [], includingResourceValuesForKeys: nil, relativeTo: nil)
    }

    private func resolveBookmark(_ data: Data, updatedBookmark: inout Data?) -> URL? {
        var isStale = false
        if let url = try? URL(resolvingBookmarkData: data, options: [.withSecurityScope], relativeTo: nil, bookmarkDataIsStale: &isStale) {
            if url.startAccessingSecurityScopedResource() {
                activeSecurityURLs.append(url)
            }
            if isStale, let refreshed = createBookmark(for: url) {
                updatedBookmark = refreshed
            }
            return url
        }
        if let url = try? URL(resolvingBookmarkData: data, options: [], relativeTo: nil, bookmarkDataIsStale: &isStale) {
            return url
        }
        return nil
    }

    func stopAll() {
        for u in activeSecurityURLs {
            u.stopAccessingSecurityScopedResource()
        }
        activeSecurityURLs.removeAll()
    }
}

enum MacDesktopWallpaperService {
    @MainActor
    static func setDesktopWallpaper(at imagePath: String) throws {
        let url = URL(fileURLWithPath: imagePath)
        guard FileManager.default.fileExists(atPath: url.path) else {
            throw NSError(domain: "BingDailyWallpaper", code: 404, userInfo: [NSLocalizedDescriptionKey: "Wallpaper file not found: \(imagePath)"])
        }

        let screens = NSScreen.screens
        if screens.isEmpty {
            throw NSError(domain: "BingDailyWallpaper", code: 500, userInfo: [NSLocalizedDescriptionKey: "No active display found."])
        }

        var lastError: Error?
        for screen in screens {
            do {
                var opts = NSWorkspace.shared.desktopImageOptions(for: screen) ?? [:]
                opts[.imageScaling] = NSImageScaling.scaleProportionallyUpOrDown.rawValue
                opts[.allowClipping] = true
                try NSWorkspace.shared.setDesktopImageURL(url, for: screen, options: opts)
            } catch {
                lastError = error
            }
        }

        if let err = lastError {
            throw err
        }
        AppLogger.info("Updated macOS desktop wallpaper across \(screens.count) screen(s): \(imagePath)")
    }
}

enum LaunchAtLoginService {
    private static let agentLabel = "com.biner6.bingdailywallpaper"

    private static var plistURL: URL {
        let agentsDir = URL(fileURLWithPath: (NSHomeDirectory() as NSString).appendingPathComponent("Library/LaunchAgents"), isDirectory: true)
        try? FileManager.default.createDirectory(at: agentsDir, withIntermediateDirectories: true)
        return agentsDir.appendingPathComponent("\(agentLabel).plist")
    }

    static func sync(enabled: Bool) {
        if enabled {
            guard let exePath = Bundle.main.executablePath ?? ProcessInfo.processInfo.arguments.first else {
                return
            }
            let plistDict: [String: Any] = [
                "Label": agentLabel,
                "ProgramArguments": [exePath, "--minimized"],
                "RunAtLoad": true,
                "KeepAlive": false,
                "ProcessType": "Interactive"
            ]
            if let data = try? PropertyListSerialization.data(fromPropertyList: plistDict, format: .xml, options: 0) {
                try? data.write(to: plistURL, options: .atomic)
                AppLogger.info("Enabled macOS LaunchAgent at \(plistURL.path)")
            }
        } else {
            if FileManager.default.fileExists(atPath: plistURL.path) {
                try? FileManager.default.removeItem(at: plistURL)
                AppLogger.info("Removed macOS LaunchAgent")
            }
        }
    }
}

struct CleanupResult {
    let deletedCount: Int
    let freedBytes: Int64
}

enum CleanupService {
    private static let validExts: Set<String> = ["jpg", "jpeg", "png"]

    static func runCleanup(settings: AppSettings, referenceToday: Date = Date()) -> CleanupResult {
        guard settings.autoCleanupEnabled else {
            return CleanupResult(deletedCount: 0, freedBytes: 0)
        }
        return executeCleanup(
            folders: [settings.folder1080P, settings.folder4K],
            retentionDays: settings.retentionDays,
            protectedPath: settings.currentWallpaperPath,
            today: referenceToday
        )
    }

    static func executeCleanup(folders: [String], retentionDays: Int, protectedPath: String, today: Date = Date()) -> CleanupResult {
        let cal = Calendar.current
        let startOfToday = cal.startOfDay(for: today)
        let days = max(1, retentionDays)
        guard let cutoffDate = cal.date(byAdding: .day, value: -(days - 1), to: startOfToday) else {
            return CleanupResult(deletedCount: 0, freedBytes: 0)
        }

        let protectedStandard = protectedPath.isEmpty ? "" : URL(fileURLWithPath: protectedPath).standardizedFileURL.path
        let uniqueFolders = Array(Set(folders.filter { !$0.isEmpty }.map { URL(fileURLWithPath: $0).standardizedFileURL.path }))

        var deleted = 0
        var freed: Int64 = 0

        let dateFmt = DateFormatter()
        dateFmt.locale = Locale(identifier: "en_US_POSIX")
        dateFmt.dateFormat = "yyyy-MM-dd"

        for folder in uniqueFolders {
            guard let items = try? FileManager.default.contentsOfDirectory(atPath: folder) else { continue }
            for name in items {
                let fullURL = URL(fileURLWithPath: folder).appendingPathComponent(name).standardizedFileURL
                let ext = fullURL.pathExtension.lowercased()
                guard validExts.contains(ext) else { continue }
                if !protectedStandard.isEmpty && fullURL.path == protectedStandard { continue }

                let attrs = try? FileManager.default.attributesOfItem(atPath: fullURL.path)
                let size = (attrs?[.size] as? NSNumber)?.int64Value ?? 0
                let modDate = (attrs?[.modificationDate] as? Date) ?? today

                var fileDay = cal.startOfDay(for: modDate)
                let stem = fullURL.deletingPathExtension().lastPathComponent
                if stem.count >= 10 {
                    let prefix = String(stem.prefix(10))
                    if let parsed = dateFmt.date(from: prefix) {
                        fileDay = cal.startOfDay(for: parsed)
                    }
                }

                if fileDay < cutoffDate {
                    if (try? FileManager.default.removeItem(at: fullURL)) != nil {
                        deleted += 1
                        freed += size
                    }
                }
            }
        }

        return CleanupResult(deletedCount: deleted, freedBytes: freed)
    }
}

final class HistoryStore {
    static let shared = HistoryStore()
    private let encoder: JSONEncoder = {
        let e = JSONEncoder()
        e.outputFormatting = [.prettyPrinted]
        return e
    }()
    private let decoder = JSONDecoder()

    func upsert(_ item: WallpaperMetadata) {
        var list = loadRaw()
        if let idx = list.firstIndex(where: { $0.id == item.id || ($0.date == item.date && $0.region == item.region) }) {
            var merged = item
            if (merged.localPath4K ?? "").isEmpty, let old4k = list[idx].localPath4K, FileManager.default.fileExists(atPath: old4k) {
                merged.localPath4K = old4k
            }
            if (merged.localPath1080P ?? "").isEmpty, let old1080 = list[idx].localPath1080P, FileManager.default.fileExists(atPath: old1080) {
                merged.localPath1080P = old1080
            }
            list[idx] = merged
        } else {
            list.append(item)
        }
        saveRaw(list)
    }

    func availableHistory(settings: AppSettings) -> [WallpaperMetadata] {
        var list = loadRaw()
        scanFolder(settings.folder4K, is4K: true, into: &list)
        scanFolder(settings.folder1080P, is4K: false, into: &list)

        let valid = list
            .filter { $0.has4KFile || $0.has1080PFile }
            .sorted {
                if $0.date != $1.date { return $0.date > $1.date }
                return $0.fetchedAt > $1.fetchedAt
            }
        saveRaw(valid)
        return valid
    }

    private func scanFolder(_ folder: String, is4K: Bool, into catalog: inout [WallpaperMetadata]) {
        guard !folder.isEmpty, let names = try? FileManager.default.contentsOfDirectory(atPath: folder) else { return }
        let validExts: Set<String> = ["jpg", "jpeg", "png"]

        let dateFmt = DateFormatter()
        dateFmt.locale = Locale(identifier: "en_US_POSIX")
        dateFmt.dateFormat = "yyyy-MM-dd"

        for name in names {
            let url = URL(fileURLWithPath: folder).appendingPathComponent(name).standardizedFileURL
            guard validExts.contains(url.pathExtension.lowercased()) else { continue }
            let path = url.path

            if catalog.contains(where: { $0.localPath4K == path || $0.localPath1080P == path }) {
                continue
            }

            let attrs = try? FileManager.default.attributesOfItem(atPath: path)
            let modDate = (attrs?[.modificationDate] as? Date) ?? Date()
            let (dateStr, title, region) = Self.parseFileName(url.deletingPathExtension().lastPathComponent, fallback: modDate, fmt: dateFmt)

            if let idx = catalog.firstIndex(where: { $0.date == dateStr && $0.region == region }) {
                if is4K && (catalog[idx].localPath4K ?? "").isEmpty {
                    catalog[idx].localPath4K = path
                } else if !is4K && (catalog[idx].localPath1080P ?? "").isEmpty {
                    catalog[idx].localPath1080P = path
                }
            } else {
                catalog.append(WallpaperMetadata(
                    id: "\(dateStr)_\(region)_\(UUID().uuidString.prefix(6))",
                    date: dateStr,
                    title: title,
                    copyright: "",
                    copyrightLink: "",
                    region: region,
                    urlBase: "",
                    url1080P: "",
                    url4K: "",
                    localPath1080P: is4K ? nil : path,
                    localPath4K: is4K ? path : nil,
                    fetchedAt: modDate
                ))
            }
        }
    }

    private static func parseFileName(_ stem: String, fallback: Date, fmt: DateFormatter) -> (String, String, String) {
        let parts = stem.split(separator: "_").map(String.init)
        var dateStr = fmt.string(from: fallback)
        var idx = 0
        if let first = parts.first, fmt.date(from: first) != nil {
            dateStr = first
            idx = 1
        }
        var end = parts.count
        if end > idx, parts[end - 1].caseInsensitiveCompare("4K") == .orderedSame || parts[end - 1].caseInsensitiveCompare("1080P") == .orderedSame {
            end -= 1
        }
        var region = "zh-CN"
        if end > idx, parts[end - 1].contains("-") {
            region = parts[end - 1]
            end -= 1
        }
        let title = end > idx ? parts[idx..<end].joined(separator: " ") : stem
        return (dateStr, title, region)
    }

    private func loadRaw() -> [WallpaperMetadata] {
        guard let data = try? Data(contentsOf: AppStoragePaths.historyURL),
              let decoded = try? decoder.decode([WallpaperMetadata].self, from: data) else {
            return []
        }
        return decoded
    }

    private func saveRaw(_ items: [WallpaperMetadata]) {
        guard let data = try? encoder.encode(items) else { return }
        try? data.write(to: AppStoragePaths.historyURL, options: .atomic)
    }
}

struct UpdateCheckInfo {
    let hasUpdate: Bool
    let latestTag: String
    let releaseURL: String
    let notes: String
}

enum UpdateChecker {
    static func checkLatest() async throws -> UpdateCheckInfo {
        guard let url = URL(string: AppInfo.githubLatestApi) else {
            throw URLError(.badURL)
        }
        var req = URLRequest(url: url, timeoutInterval: 15)
        req.setValue("\(AppInfo.appName)/\(AppInfo.version)", forHTTPHeaderField: "User-Agent")
        req.setValue("application/vnd.github+json", forHTTPHeaderField: "Accept")

        let (data, resp) = try await URLSession.shared.data(for: req)
        if let http = resp as? HTTPURLResponse, !(200...299).contains(http.statusCode) {
            throw URLError(.badServerResponse)
        }

        let obj = try JSONSerialization.jsonObject(with: data) as? [String: Any] ?? [:]
        let tagName = (obj["tag_name"] as? String) ?? "v\(AppInfo.version)"
        let htmlUrl = (obj["html_url"] as? String) ?? AppInfo.githubReleasesUrl
        let body = ((obj["body"] as? String) ?? "").trimmingCharacters(in: .whitespacesAndNewlines)
        let shortNotes = body.count > 320 ? String(body.prefix(320)) + "..." : body

        let newer = isNewer(current: AppInfo.version, remote: tagName)
        return UpdateCheckInfo(hasUpdate: newer, latestTag: tagName, releaseURL: htmlUrl, notes: shortNotes)
    }

    static func isNewer(current: String, remote: String) -> Bool {
        let c = parseVersion(current)
        let r = parseVersion(remote)
        for i in 0..<max(c.count, r.count) {
            let cv = i < c.count ? c[i] : 0
            let rv = i < r.count ? r[i] : 0
            if rv > cv { return true }
            if rv < cv { return false }
        }
        return false
    }

    private static func parseVersion(_ raw: String) -> [Int] {
        var clean = raw.trimmingCharacters(in: .whitespacesAndNewlines)
        if clean.hasPrefix("v") || clean.hasPrefix("V") {
            clean.removeFirst()
        }
        if let dash = clean.firstIndex(of: "-") {
            clean = String(clean[..<dash])
        }
        return clean.split(separator: ".").map { Int($0) ?? 0 }
    }
}
