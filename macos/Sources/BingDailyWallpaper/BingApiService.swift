import Foundation

final class BingApiService {
    private let session: URLSession

    init() {
        let cfg = URLSessionConfiguration.ephemeral
        cfg.httpShouldSetCookies = false
        cfg.httpCookieAcceptPolicy = .never
        cfg.timeoutIntervalForRequest = 25
        cfg.timeoutIntervalForResource = 60
        cfg.httpAdditionalHeaders = [
            "User-Agent": "Mozilla/5.0 (Macintosh; Intel Mac OS X 14_0) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.0 Safari/605.1.15"
        ]
        self.session = URLSession(configuration: cfg)
    }

    func fetchTodayMetadata(region: String, uiLanguage: String) async throws -> WallpaperMetadata {
        let list = try await fetchRecentMetadataList(region: region, count: 1, includeToday: true, uiLanguage: uiLanguage)
        guard let first = list.first else {
            throw NSError(domain: "BingApiService", code: 500, userInfo: [NSLocalizedDescriptionKey: "Empty Bing archive response."])
        }
        return first
    }

    func fetchRecentMetadataList(region: String, count: Int, includeToday: Bool, uiLanguage: String?) async throws -> [WallpaperMetadata] {
        let cleanRegion = region.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty ? "zh-CN" : region.trimmingCharacters(in: .whitespacesAndNewlines)
        let desiredTotal = min(max(count + (includeToday ? 0 : 1), 1), 16)

        let firstN = min(8, desiredTotal)
        var collected = try await fetchArchiveBatch(region: cleanRegion, idx: 0, n: firstN)

        if desiredTotal > 8 {
            if let secondBatch = try? await fetchArchiveBatch(region: cleanRegion, idx: 7, n: 8) {
                for item in secondBatch where !collected.contains(where: { $0.date == item.date }) {
                    collected.append(item)
                }
            }
        }

        let sliced: [WallpaperMetadata]
        if !includeToday && collected.count > 1 {
            sliced = Array(collected.dropFirst().prefix(max(1, count)))
        } else {
            sliced = Array(collected.prefix(max(1, count)))
        }

        if let lang = uiLanguage, !lang.isEmpty, !sliced.isEmpty {
            return await localizeCaptions(items: sliced, uiLanguage: lang)
        }
        return sliced
    }

    func localizeCaptions(items: [WallpaperMetadata], uiLanguage: String) async -> [WallpaperMetadata] {
        var result = items
        guard !result.isEmpty else { return result }

        if uiLanguage.caseInsensitiveCompare("zh-TW") == .orderedSame {
            if result.contains(where: { !ChineseConverter.containsChinese($0.title) && !ChineseConverter.containsChinese($0.copyright) }) {
                await matchCaptions(for: &result, candidateMarkets: ["zh-CN"])
            }
            for i in result.indices {
                result[i].title = ChineseConverter.toTraditional(result[i].title)
                result[i].copyright = ChineseConverter.toTraditional(result[i].copyright)
            }
            return result
        }

        if uiLanguage.caseInsensitiveCompare("zh-CN") == .orderedSame {
            if result.contains(where: { !ChineseConverter.containsChinese($0.title) }) {
                await matchCaptions(for: &result, candidateMarkets: ["zh-CN"])
            }
            return result
        }

        if uiLanguage.caseInsensitiveCompare("en-US") == .orderedSame {
            if result.contains(where: { ChineseConverter.containsCjkOrKanaOrHangul($0.title) || ChineseConverter.containsCjkOrKanaOrHangul($0.copyright) }) {
                await matchCaptions(for: &result, candidateMarkets: ["en-US", "en-GB", "en-CA", "en-WW"])
            }
            for i in result.indices {
                if ChineseConverter.containsCjkOrKanaOrHangul(result[i].title) || ChineseConverter.containsCjkOrKanaOrHangul(result[i].copyright) {
                    applyAsciiFallback(&result[i])
                }
            }
            return result
        }

        if uiLanguage.caseInsensitiveCompare("ja-JP") == .orderedSame {
            if result.contains(where: { $0.region.caseInsensitiveCompare("ja-JP") != .orderedSame }) {
                await matchCaptions(for: &result, candidateMarkets: ["ja-JP", "en-US", "en-GB"])
            }
            return result
        }

        if uiLanguage.caseInsensitiveCompare("ko-KR") == .orderedSame {
            if result.contains(where: { ChineseConverter.containsChinese($0.title) || ChineseConverter.containsChinese($0.copyright) }) {
                await matchCaptions(for: &result, candidateMarkets: ["ko-KR", "en-US", "en-GB"])
                for i in result.indices {
                    if ChineseConverter.containsChinese(result[i].title) || ChineseConverter.containsChinese(result[i].copyright) {
                        applyAsciiFallback(&result[i])
                    }
                }
            }
            return result
        }

        return result
    }

    private func matchCaptions(for items: inout [WallpaperMetadata], candidateMarkets: [String]) async {
        for market in candidateMarkets {
            guard let feed = try? await fetchArchiveBatch(region: market, idx: 0, n: 8) else { continue }
            for i in items.indices {
                guard let key = items[i].extractAssetKey() else { continue }
                if let matched = feed.first(where: { $0.extractAssetKey()?.caseInsensitiveCompare(key) == .orderedSame }) {
                    items[i].title = matched.title
                    items[i].copyright = matched.copyright
                    if !matched.copyrightLink.isEmpty {
                        items[i].copyrightLink = matched.copyrightLink
                    }
                }
            }

            if market.lowercased().hasPrefix("en") {
                let allAscii = items.allSatisfy { !ChineseConverter.containsCjkOrKanaOrHangul($0.title) && !ChineseConverter.containsCjkOrKanaOrHangul($0.copyright) }
                if allAscii { break }
            } else {
                break
            }
        }
    }

    private func applyAsciiFallback(_ item: inout WallpaperMetadata) {
        var readable = "Bing Daily Wallpaper"
        if let key = item.extractAssetKey(), key.lowercased().hasPrefix("ohr.") {
            let raw = String(key.dropFirst(4))
            var spaced = ""
            var prevUpper = false
            for (idx, ch) in raw.enumerated() {
                if idx > 0 && ch.isUppercase && !prevUpper {
                    spaced.append(" ")
                }
                spaced.append(ch)
                prevUpper = ch.isUppercase
            }
            if !spaced.isEmpty { readable = spaced }
        }
        item.title = readable
        if let copyIdx = item.copyright.firstIndex(of: "©") {
            let credit = item.copyright[copyIdx...].trimmingCharacters(in: CharacterSet(charactersIn: ")） "))
            item.copyright = "\(readable) (\(credit))"
        } else {
            item.copyright = "\(readable) (© Microsoft Bing)"
        }
    }

    private func fetchArchiveBatch(region: String, idx: Int, n: Int) async throws -> [WallpaperMetadata] {
        let endpoints = Self.candidateEndpoints(region: region, idx: idx, n: n)
        var lastErr: Error?

        for (host, urlStr) in endpoints {
            guard let url = URL(string: urlStr) else { continue }
            var req = URLRequest(url: url)
            let acceptLang = region.caseInsensitiveCompare("en-WW") == .orderedSame ? "en-US,en;q=0.9" : "\(region),en;q=0.8"
            req.setValue(acceptLang, forHTTPHeaderField: "Accept-Language")
            req.setValue("_EDGE_S=mkt=\(region)&ui=\(region); _EDGE_V=1", forHTTPHeaderField: "Cookie")

            do {
                let (data, resp) = try await session.data(for: req)
                if let http = resp as? HTTPURLResponse, !(200...299).contains(http.statusCode) {
                    throw URLError(.badServerResponse)
                }
                let parsed = Self.parseArchiveJSON(data: data, baseHost: host, region: region)
                if !parsed.isEmpty {
                    return parsed
                }
            } catch {
                lastErr = error
                AppLogger.warn("Bing endpoint \(host) failed: \(error.localizedDescription)")
            }
        }

        throw lastErr ?? URLError(.cannotConnectToHost)
    }

    static func parseArchiveJSON(data: Data, baseHost: String, region: String) -> [WallpaperMetadata] {
        guard let root = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
              let images = root["images"] as? [[String: Any]] else {
            return []
        }

        let cleanHost = baseHost.trimmingCharacters(in: CharacterSet(charactersIn: "/"))
        let inFmt = DateFormatter()
        inFmt.locale = Locale(identifier: "en_US_POSIX")
        inFmt.dateFormat = "yyyyMMdd"

        let outFmt = DateFormatter()
        outFmt.locale = Locale(identifier: "en_US_POSIX")
        outFmt.dateFormat = "yyyy-MM-dd"

        var results: [WallpaperMetadata] = []

        for img in images {
            let urlBase = (img["urlbase"] as? String) ?? ""
            let rawUrl = (img["url"] as? String) ?? ""
            if urlBase.isEmpty && rawUrl.isEmpty { continue }

            let endRaw = (img["enddate"] as? String) ?? ""
            let formattedDate: String
            if let dt = inFmt.date(from: endRaw) {
                formattedDate = outFmt.string(from: dt)
            } else {
                formattedDate = outFmt.string(from: Date())
            }

            if results.contains(where: { $0.date == formattedDate }) { continue }

            var title = ((img["title"] as? String) ?? "").trimmingCharacters(in: .whitespacesAndNewlines)
            let copyright = ((img["copyright"] as? String) ?? "").trimmingCharacters(in: .whitespacesAndNewlines)
            var copyrightLink = ((img["copyrightlink"] as? String) ?? "").trimmingCharacters(in: .whitespacesAndNewlines)

            if (title.isEmpty || title.caseInsensitiveCompare("Info") == .orderedSame) && !copyright.isEmpty {
                title = extractHeadline(from: copyright)
            }

            if copyrightLink.hasPrefix("/") {
                copyrightLink = cleanHost + copyrightLink
            }

            let url1080P: String
            let url4K: String
            if !urlBase.isEmpty {
                let prefix = urlBase.lowercased().hasPrefix("http")
                    ? urlBase
                    : cleanHost + (urlBase.hasPrefix("/") ? urlBase : "/" + urlBase)
                url1080P = "\(prefix)_1920x1080.jpg"
                url4K = "\(prefix)_UHD.jpg"
            } else {
                let full = rawUrl.lowercased().hasPrefix("http")
                    ? rawUrl
                    : cleanHost + (rawUrl.hasPrefix("/") ? rawUrl : "/" + rawUrl)
                url1080P = full
                url4K = full
            }

            results.append(WallpaperMetadata(
                id: "\(formattedDate)_\(region)",
                date: formattedDate,
                title: title,
                copyright: copyright,
                copyrightLink: copyrightLink,
                region: region,
                urlBase: urlBase,
                url1080P: url1080P,
                url4K: url4K,
                localPath1080P: nil,
                localPath4K: nil,
                fetchedAt: Date()
            ))
        }

        return results
    }

    static func extractHeadline(from copyright: String) -> String {
        let halfIdx = copyright.firstIndex(of: "(")
        let fullIdx = copyright.firstIndex(of: "（")
        let cut: String.Index?
        if let h = halfIdx, let f = fullIdx {
            cut = min(h, f)
        } else {
            cut = halfIdx ?? fullIdx
        }
        let raw = cut != nil ? String(copyright[..<cut!]) : copyright
        return raw.trimmingCharacters(in: CharacterSet(charactersIn: " ,，"))
    }

    func downloadWallpapers(for metadata: WallpaperMetadata, settings: AppSettings) async throws -> WallpaperMetadata {
        var updated = metadata
        let need1080 = settings.downloadMode == .both || settings.downloadMode == .only1080P
        let need4K = settings.downloadMode == .both || settings.downloadMode == .only4K

        if need1080 {
            try FileManager.default.createDirectory(atPath: settings.folder1080P, withIntermediateDirectories: true)
            let dest1080 = (settings.folder1080P as NSString).appendingPathComponent(Self.buildFileName(metadata: metadata, tag: "1080P"))
            if !Self.isValidExistingImage(at: dest1080) {
                try await downloadImage(candidates: [metadata.url1080P, Self.swapHost(metadata.url1080P)], to: dest1080)
            }
            updated.localPath1080P = dest1080
        }

        if need4K {
            try FileManager.default.createDirectory(atPath: settings.folder4K, withIntermediateDirectories: true)
            let dest4K = (settings.folder4K as NSString).appendingPathComponent(Self.buildFileName(metadata: metadata, tag: "4K"))
            if !Self.isValidExistingImage(at: dest4K) {
                try await downloadImage(candidates: [metadata.url4K, Self.swapHost(metadata.url4K), metadata.url1080P], to: dest4K)
            }
            updated.localPath4K = dest4K
        }

        return updated
    }

    private func downloadImage(candidates: [String], to destinationPath: String) async throws {
        var lastError: Error?
        let unique = Array(NSOrderedSet(array: candidates.filter { !$0.isEmpty })) as? [String] ?? candidates

        for urlStr in unique {
            guard let url = URL(string: urlStr) else { continue }
            do {
                let (data, resp) = try await session.data(from: url)
                if let http = resp as? HTTPURLResponse, !(200...299).contains(http.statusCode) {
                    throw URLError(.badServerResponse)
                }
                guard Self.isValidImageData(data) else {
                    throw NSError(domain: "BingApiService", code: 422, userInfo: [NSLocalizedDescriptionKey: "Invalid image bytes"])
                }
                let destURL = URL(fileURLWithPath: destinationPath)
                try FileManager.default.createDirectory(at: destURL.deletingLastPathComponent(), withIntermediateDirectories: true)
                try data.write(to: destURL, options: .atomic)
                return
            } catch {
                lastError = error
            }
        }
        throw lastError ?? URLError(.cannotLoadFromNetwork)
    }

    static func buildFileName(metadata: WallpaperMetadata, tag: String) -> String {
        let safeTitle = sanitizeSegment(metadata.title, maxLen: 42)
        let safeRegion = sanitizeSegment(metadata.region, maxLen: 12)
        if safeTitle.isEmpty {
            return "\(metadata.date)_\(safeRegion)_\(tag).jpg"
        }
        return "\(metadata.date)_\(safeTitle)_\(safeRegion)_\(tag).jpg"
    }

    static func sanitizeSegment(_ input: String, maxLen: Int) -> String {
        let forbidden = CharacterSet(charactersIn: "/\\:*?\"<>|\0\n\r\t")
        var out = ""
        for scalar in input.trimmingCharacters(in: .whitespacesAndNewlines).unicodeScalars {
            if forbidden.contains(scalar) || CharacterSet.controlCharacters.contains(scalar) {
                continue
            }
            if CharacterSet.whitespaces.contains(scalar) {
                out.append("_")
            } else {
                out.unicodeScalars.append(scalar)
            }
        }
        while out.contains("__") {
            out = out.replacingOccurrences(of: "__", with: "_")
        }
        out = out.trimmingCharacters(in: CharacterSet(charactersIn: "_. "))
        if out.count > maxLen {
            out = String(out.prefix(maxLen)).trimmingCharacters(in: CharacterSet(charactersIn: "_. "))
        }
        return out
    }

    static func isValidImageData(_ data: Data) -> Bool {
        guard data.count >= 4096 else { return false }
        let b = [UInt8](data.prefix(4))
        let isJpeg = b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF
        let isPng = b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47
        return isJpeg || isPng
    }

    static func isValidExistingImage(at path: String) -> Bool {
        guard let data = try? Data(contentsOf: URL(fileURLWithPath: path), options: .mappedIfSafe) else {
            return false
        }
        return isValidImageData(data)
    }

    private static func candidateEndpoints(region: String, idx: Int, n: Int) -> [(String, String)] {
        let enc = region.addingPercentEncoding(withAllowedCharacters: .urlQueryAllowed) ?? region
        if region.caseInsensitiveCompare("zh-CN") == .orderedSame {
            return [
                ("https://cn.bing.com", "https://cn.bing.com/HPImageArchive.aspx?format=js&idx=\(idx)&n=\(n)&mkt=\(enc)&setmkt=\(enc)&setlang=\(enc)&uhd=1&uhdwidth=3840&uhdheight=2160"),
                ("https://www.bing.com", "https://www.bing.com/HPImageArchive.aspx?format=js&idx=\(idx)&n=\(n)&mkt=\(enc)&setmkt=\(enc)&setlang=\(enc)&uhd=1&uhdwidth=3840&uhdheight=2160")
            ]
        }
        let enParam = region.lowercased().hasPrefix("en") ? "&ensearch=1" : ""
        return [
            ("https://www.bing.com", "https://www.bing.com/HPImageArchive.aspx?format=js&idx=\(idx)&n=\(n)&mkt=\(enc)&setmkt=\(enc)&setlang=\(enc)\(enParam)&uhd=1&uhdwidth=3840&uhdheight=2160"),
            ("https://cn.bing.com", "https://cn.bing.com/HPImageArchive.aspx?format=js&idx=\(idx)&n=\(n)&mkt=\(enc)&setmkt=\(enc)&setlang=\(enc)\(enParam)&uhd=1&uhdwidth=3840&uhdheight=2160"),
            ("https://global.bing.com", "https://global.bing.com/HPImageArchive.aspx?format=js&idx=\(idx)&n=\(n)&mkt=\(enc)&setmkt=\(enc)&setlang=\(enc)\(enParam)&uhd=1&uhdwidth=3840&uhdheight=2160")
        ]
    }

    private static func swapHost(_ url: String) -> String {
        if url.hasPrefix("https://cn.bing.com/") {
            return "https://www.bing.com/" + url.dropFirst("https://cn.bing.com/".count)
        }
        if url.hasPrefix("https://www.bing.com/") {
            return "https://cn.bing.com/" + url.dropFirst("https://www.bing.com/".count)
        }
        return url
    }
}
