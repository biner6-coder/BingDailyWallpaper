package com.biner6.bingdailywallpaper.service

import com.biner6.bingdailywallpaper.model.ChineseConverter
import com.biner6.bingdailywallpaper.model.WallpaperMetadata
import org.json.JSONObject
import java.io.ByteArrayOutputStream
import java.io.IOException
import java.net.HttpURLConnection
import java.net.URL
import java.net.URLEncoder
import java.time.LocalDate
import java.time.format.DateTimeFormatter
import java.util.Locale

class BingApiService {

    fun fetchTodayMetadata(region: String, uiLanguage: String): WallpaperMetadata {
        val list = fetchRecentMetadataList(region = region, count = 1, includeToday = true, uiLanguage = uiLanguage)
        return list.firstOrNull() ?: throw IOException("Empty Bing archive response.")
    }

    fun fetchRecentMetadataList(
        region: String,
        count: Int,
        includeToday: Boolean,
        uiLanguage: String?
    ): List<WallpaperMetadata> {
        val cleanRegion = region.trim().ifEmpty { "zh-CN" }
        val desiredTotal = (count + if (includeToday) 0 else 1).coerceIn(1, 16)

        val firstN = desiredTotal.coerceAtMost(8)
        val collected = fetchArchiveBatch(cleanRegion, idx = 0, n = firstN).toMutableList()

        if (desiredTotal > 8) {
            val second = runCatching { fetchArchiveBatch(cleanRegion, idx = 7, n = 8) }.getOrDefault(emptyList())
            for (item in second) {
                if (collected.none { it.date == item.date }) {
                    collected.add(item)
                }
            }
        }

        val sliced = if (!includeToday && collected.size > 1) {
            collected.drop(1).take(count.coerceAtLeast(1))
        } else {
            collected.take(count.coerceAtLeast(1))
        }

        return if (!uiLanguage.isNullOrBlank() && sliced.isNotEmpty()) {
            localizeCaptions(sliced, uiLanguage)
        } else {
            sliced
        }
    }

    fun localizeCaptions(items: List<WallpaperMetadata>, uiLanguage: String): List<WallpaperMetadata> {
        if (items.isEmpty()) return items
        var current = items.toMutableList()

        when {
            uiLanguage.equals("zh-TW", ignoreCase = true) -> {
                if (current.any { !ChineseConverter.containsChinese(it.title) && !ChineseConverter.containsChinese(it.copyright) }) {
                    matchCaptions(current, listOf("zh-CN"))
                }
                current = current.map {
                    it.copy(
                        title = ChineseConverter.toTraditional(it.title),
                        copyright = ChineseConverter.toTraditional(it.copyright)
                    )
                }.toMutableList()
            }

            uiLanguage.equals("zh-CN", ignoreCase = true) -> {
                if (current.any { !ChineseConverter.containsChinese(it.title) }) {
                    matchCaptions(current, listOf("zh-CN"))
                }
            }

            uiLanguage.equals("en-US", ignoreCase = true) -> {
                if (current.any { ChineseConverter.containsCjkOrKanaOrHangul(it.title) || ChineseConverter.containsCjkOrKanaOrHangul(it.copyright) }) {
                    matchCaptions(current, listOf("en-US", "en-GB", "en-CA", "en-WW"))
                }
                current = current.map { item ->
                    if (ChineseConverter.containsCjkOrKanaOrHangul(item.title) || ChineseConverter.containsCjkOrKanaOrHangul(item.copyright)) {
                        applyAsciiFallback(item)
                    } else item
                }.toMutableList()
            }

            uiLanguage.equals("ja-JP", ignoreCase = true) -> {
                if (current.any { !it.region.equals("ja-JP", ignoreCase = true) }) {
                    matchCaptions(current, listOf("ja-JP", "en-US", "en-GB"))
                }
            }

            uiLanguage.equals("ko-KR", ignoreCase = true) -> {
                if (current.any { ChineseConverter.containsChinese(it.title) || ChineseConverter.containsChinese(it.copyright) }) {
                    matchCaptions(current, listOf("ko-KR", "en-US", "en-GB"))
                    current = current.map { item ->
                        if (ChineseConverter.containsChinese(item.title) || ChineseConverter.containsChinese(item.copyright)) {
                            applyAsciiFallback(item)
                        } else item
                    }.toMutableList()
                }
            }
        }
        return current
    }

    private fun matchCaptions(items: MutableList<WallpaperMetadata>, candidateMarkets: List<String>) {
        for (market in candidateMarkets) {
            val feed = runCatching { fetchArchiveBatch(market, idx = 0, n = 8) }.getOrNull() ?: continue
            for (i in items.indices) {
                val key = items[i].extractAssetKey() ?: continue
                val matched = feed.firstOrNull { it.extractAssetKey()?.equals(key, ignoreCase = true) == true }
                if (matched != null) {
                    items[i] = items[i].copy(
                        title = matched.title,
                        copyright = matched.copyright,
                        copyrightLink = matched.copyrightLink.ifEmpty { items[i].copyrightLink }
                    )
                }
            }
            if (market.lowercase(Locale.ROOT).startsWith("en")) {
                val allClean = items.all {
                    !ChineseConverter.containsCjkOrKanaOrHangul(it.title) &&
                        !ChineseConverter.containsCjkOrKanaOrHangul(it.copyright)
                }
                if (allClean) break
            } else {
                break
            }
        }
    }

    private fun applyAsciiFallback(item: WallpaperMetadata): WallpaperMetadata {
        var readable = "Bing Daily Wallpaper"
        val key = item.extractAssetKey()
        if (!key.isNullOrBlank() && key.startsWith("OHR.", ignoreCase = true)) {
            val raw = key.substring(4)
            val sb = StringBuilder()
            var prevUpper = false
            raw.forEachIndexed { idx, ch ->
                if (idx > 0 && ch.isUpperCase() && !prevUpper) {
                    sb.append(' ')
                }
                sb.append(ch)
                prevUpper = ch.isUpperCase()
            }
            if (sb.isNotEmpty()) readable = sb.toString()
        }

        val copyIdx = item.copyright.indexOf('©')
        val newCopy = if (copyIdx >= 0) {
            val credit = item.copyright.substring(copyIdx).trim(' ', ')', '）')
            "$readable ($credit)"
        } else {
            "$readable (© Microsoft Bing)"
        }
        return item.copy(title = readable, copyright = newCopy)
    }

    private fun fetchArchiveBatch(region: String, idx: Int, n: Int): List<WallpaperMetadata> {
        val endpoints = candidateEndpoints(region, idx, n)
        var lastError: Throwable? = null

        for ((host, urlStr) in endpoints) {
            try {
                val acceptLang = if (region.equals("en-WW", ignoreCase = true)) "en-US,en;q=0.9" else "$region,en;q=0.8"
                val headers = mapOf(
                    "Accept-Language" to acceptLang,
                    "Cookie" to "_EDGE_S=mkt=$region&ui=$region; _EDGE_V=1"
                )
                val bytes = httpGetBytes(urlStr, headers)
                val parsed = parseArchiveJson(String(bytes, Charsets.UTF_8), host, region)
                if (parsed.isNotEmpty()) return parsed
            } catch (e: Throwable) {
                lastError = e
            }
        }
        throw IOException(lastError?.message ?: "Unable to connect to Microsoft Bing.", lastError)
    }

    fun downloadImageWithFailover(candidates: List<String>): ByteArray {
        val unique = candidates.filter { it.isNotBlank() }.distinct()
        var lastErr: Throwable? = null
        for (urlStr in unique) {
            try {
                val bytes = httpGetBytes(urlStr, emptyMap())
                if (!isValidImageBytes(bytes)) {
                    throw IOException("Invalid image magic bytes from $urlStr")
                }
                return bytes
            } catch (e: Throwable) {
                lastErr = e
            }
        }
        throw IOException(lastErr?.message ?: "Failed to download wallpaper image.", lastErr)
    }

    private fun httpGetBytes(urlStr: String, extraHeaders: Map<String, String>): ByteArray {
        val conn = (URL(urlStr).openConnection() as HttpURLConnection).apply {
            requestMethod = "GET"
            connectTimeout = 20_000
            readTimeout = 40_000
            instanceFollowRedirects = true
            useCaches = false
            setRequestProperty(
                "User-Agent",
                "Mozilla/5.0 (Linux; Android 14; Mobile) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Mobile Safari/537.36"
            )
            for ((k, v) in extraHeaders) {
                setRequestProperty(k, v)
            }
        }
        return try {
            val code = conn.responseCode
            if (code !in 200..299) {
                throw IOException("HTTP $code from $urlStr")
            }
            conn.inputStream.use { input ->
                val buffer = ByteArrayOutputStream()
                val chunk = ByteArray(16 * 1024)
                while (true) {
                    val read = input.read(chunk)
                    if (read < 0) break
                    buffer.write(chunk, 0, read)
                }
                buffer.toByteArray()
            }
        } finally {
            conn.disconnect()
        }
    }

    companion object {
        private val IN_DATE_FMT: DateTimeFormatter = DateTimeFormatter.ofPattern("yyyyMMdd", Locale.US)
        private val OUT_DATE_FMT: DateTimeFormatter = DateTimeFormatter.ofPattern("yyyy-MM-dd", Locale.US)

        fun parseArchiveJson(jsonText: String, baseHost: String, region: String): List<WallpaperMetadata> {
            val root = runCatching { JSONObject(jsonText) }.getOrNull() ?: return emptyList()
            val images = root.optJSONArray("images") ?: return emptyList()
            val cleanHost = baseHost.trimEnd('/')
            val results = mutableListOf<WallpaperMetadata>()

            for (i in 0 until images.length()) {
                val img = images.optJSONObject(i) ?: continue
                val urlBase = img.optString("urlbase", "").trim()
                val rawUrl = img.optString("url", "").trim()
                if (urlBase.isEmpty() && rawUrl.isEmpty()) continue

                val endRaw = img.optString("enddate", "").trim()
                val formattedDate = runCatching {
                    LocalDate.parse(endRaw, IN_DATE_FMT).format(OUT_DATE_FMT)
                }.getOrElse {
                    LocalDate.now().format(OUT_DATE_FMT)
                }

                if (results.any { it.date == formattedDate }) continue

                var title = img.optString("title", "").trim()
                val copyright = img.optString("copyright", "").trim()
                var copyrightLink = img.optString("copyrightlink", "").trim()

                if ((title.isEmpty() || title.equals("Info", ignoreCase = true)) && copyright.isNotEmpty()) {
                    title = extractHeadline(copyright)
                }

                if (copyrightLink.startsWith("/")) {
                    copyrightLink = cleanHost + copyrightLink
                }

                val urlPortrait: String
                val url1080P: String
                val url4K: String

                if (urlBase.isNotEmpty()) {
                    val prefix = if (urlBase.startsWith("http", ignoreCase = true)) {
                        urlBase
                    } else {
                        cleanHost + if (urlBase.startsWith("/")) urlBase else "/$urlBase"
                    }
                    urlPortrait = "${prefix}_1080x1920.jpg"
                    url1080P = "${prefix}_1920x1080.jpg"
                    url4K = "${prefix}_UHD.jpg"
                } else {
                    val full = if (rawUrl.startsWith("http", ignoreCase = true)) {
                        rawUrl
                    } else {
                        cleanHost + if (rawUrl.startsWith("/")) rawUrl else "/$rawUrl"
                    }
                    urlPortrait = full
                    url1080P = full
                    url4K = full
                }

                results.add(
                    WallpaperMetadata(
                        id = "${formattedDate}_$region",
                        date = formattedDate,
                        title = title,
                        copyright = copyright,
                        copyrightLink = copyrightLink,
                        region = region,
                        urlBase = urlBase,
                        urlPortrait = urlPortrait,
                        url1080P = url1080P,
                        url4K = url4K
                    )
                )
            }
            return results
        }

        fun extractHeadline(copyright: String): String {
            val half = copyright.indexOf('(')
            val full = copyright.indexOf('（')
            val cut = when {
                half >= 0 && full >= 0 -> minOf(half, full)
                half >= 0 -> half
                full >= 0 -> full
                else -> -1
            }
            val raw = if (cut >= 0) copyright.substring(0, cut) else copyright
            return raw.trim(' ', ',', '，')
        }

        fun buildFileName(metadata: WallpaperMetadata, tag: String): String {
            val safeTitle = sanitizeSegment(metadata.title, maxLen = 40)
            val safeRegion = sanitizeSegment(metadata.region, maxLen = 12)
            return if (safeTitle.isEmpty()) {
                "${metadata.date}_${safeRegion}_${tag}.jpg"
            } else {
                "${metadata.date}_${safeTitle}_${safeRegion}_${tag}.jpg"
            }
        }

        fun sanitizeSegment(input: String, maxLen: Int): String {
            val forbidden = "/\\:*?\"<>|\u0000\n\r\t"
            val sb = StringBuilder()
            for (ch in input.trim()) {
                if (ch.isISOControl() || forbidden.indexOf(ch) >= 0) continue
                if (ch.isWhitespace()) {
                    sb.append('_')
                } else {
                    sb.append(ch)
                }
            }
            var out = sb.toString()
            while (out.contains("__")) {
                out = out.replace("__", "_")
            }
            out = out.trim('_', '.', ' ')
            if (out.length > maxLen) {
                out = out.take(maxLen).trim('_', '.', ' ')
            }
            return out
        }

        fun isValidImageBytes(bytes: ByteArray): Boolean {
            if (bytes.size < 4096) return false
            val b0 = bytes[0].toInt() and 0xFF
            val b1 = bytes[1].toInt() and 0xFF
            val b2 = bytes[2].toInt() and 0xFF
            val b3 = bytes[3].toInt() and 0xFF
            val isJpeg = b0 == 0xFF && b1 == 0xD8 && b2 == 0xFF
            val isPng = b0 == 0x89 && b1 == 0x50 && b2 == 0x4E && b3 == 0x47
            return isJpeg || isPng
        }

        fun swapHost(url: String): String {
            return when {
                url.startsWith("https://cn.bing.com/") ->
                    "https://www.bing.com/" + url.removePrefix("https://cn.bing.com/")
                url.startsWith("https://www.bing.com/") ->
                    "https://cn.bing.com/" + url.removePrefix("https://www.bing.com/")
                else -> url
            }
        }

        private fun candidateEndpoints(region: String, idx: Int, n: Int): List<Pair<String, String>> {
            val enc = URLEncoder.encode(region, "UTF-8")
            if (region.equals("zh-CN", ignoreCase = true)) {
                return listOf(
                    "https://cn.bing.com" to "https://cn.bing.com/HPImageArchive.aspx?format=js&idx=$idx&n=$n&mkt=$enc&setmkt=$enc&setlang=$enc&uhd=1&uhdwidth=3840&uhdheight=2160",
                    "https://www.bing.com" to "https://www.bing.com/HPImageArchive.aspx?format=js&idx=$idx&n=$n&mkt=$enc&setmkt=$enc&setlang=$enc&uhd=1&uhdwidth=3840&uhdheight=2160"
                )
            }
            val enParam = if (region.lowercase(Locale.ROOT).startsWith("en")) "&ensearch=1" else ""
            return listOf(
                "https://www.bing.com" to "https://www.bing.com/HPImageArchive.aspx?format=js&idx=$idx&n=$n&mkt=$enc&setmkt=$enc&setlang=$enc$enParam&uhd=1&uhdwidth=3840&uhdheight=2160",
                "https://cn.bing.com" to "https://cn.bing.com/HPImageArchive.aspx?format=js&idx=$idx&n=$n&mkt=$enc&setmkt=$enc&setlang=$enc$enParam&uhd=1&uhdwidth=3840&uhdheight=2160",
                "https://global.bing.com" to "https://global.bing.com/HPImageArchive.aspx?format=js&idx=$idx&n=$n&mkt=$enc&setmkt=$enc&setlang=$enc$enParam&uhd=1&uhdwidth=3840&uhdheight=2160"
            )
        }
    }
}
