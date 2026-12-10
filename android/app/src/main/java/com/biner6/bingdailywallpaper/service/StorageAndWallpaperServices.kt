package com.biner6.bingdailywallpaper.service

import android.app.WallpaperManager
import android.content.ContentValues
import android.content.Context
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.os.Build
import android.os.Environment
import android.provider.MediaStore
import android.util.DisplayMetrics
import android.view.WindowManager
import com.biner6.bingdailywallpaper.model.AppInfo
import com.biner6.bingdailywallpaper.model.AppSettings
import com.biner6.bingdailywallpaper.model.AppThemeMode
import com.biner6.bingdailywallpaper.model.DeviceScreenMode
import com.biner6.bingdailywallpaper.model.DownloadResolutionMode
import com.biner6.bingdailywallpaper.model.WallpaperApplyTarget
import com.biner6.bingdailywallpaper.model.WallpaperMetadata
import org.json.JSONArray
import org.json.JSONObject
import java.io.File
import java.io.FileNotFoundException
import java.net.HttpURLConnection
import java.net.URL
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import java.time.format.DateTimeFormatter
import java.util.Locale
import java.util.UUID
import kotlin.math.max
import kotlin.math.min
import kotlin.math.roundToInt

object AppFolders {
    const val SUB_PORTRAIT = "Portrait"
    const val SUB_1080P = "1080P"
    const val SUB_4K = "4K"

    fun rootWallpaperDir(context: Context): File {
        val base = context.getExternalFilesDir(Environment.DIRECTORY_PICTURES) ?: File(context.filesDir, "Pictures")
        val dir = File(base, "BingDailyWallpaper")
        if (!dir.exists()) dir.mkdirs()
        return dir
    }

    fun subDir(context: Context, subName: String): File {
        val dir = File(rootWallpaperDir(context), subName)
        if (!dir.exists()) dir.mkdirs()
        return dir
    }
}

class SettingsStore(private val context: Context) {
    private val settingsFile: File
        get() = File(context.filesDir, "settings.json")

    fun load(): AppSettings {
        if (settingsFile.exists()) {
            runCatching {
                val obj = JSONObject(settingsFile.readText(Charsets.UTF_8))
                return AppSettings(
                    deviceMode = DeviceScreenMode.fromWire(obj.optString("deviceMode", "PortraitPhone")),
                    deviceModeInitialized = obj.optBoolean("deviceModeInitialized", false),
                    downloadMode = DownloadResolutionMode.fromWire(obj.optString("downloadMode", "Both")),
                    region = obj.optString("region", "zh-CN"),
                    language = obj.optString("language", AppSettings.detectSystemLanguage()),
                    theme = AppThemeMode.fromWire(obj.optString("theme", "Light")),
                    autoCleanupEnabled = obj.optBoolean("autoCleanupEnabled", true),
                    retentionDays = obj.optInt("retentionDays", 30),
                    currentHomeWallpaperPath = obj.optString("currentHomeWallpaperPath", ""),
                    currentLockWallpaperPath = obj.optString("currentLockWallpaperPath", "")
                ).normalized()
            }
        }
        val def = AppSettings().normalized()
        save(def)
        return def
    }

    fun save(settings: AppSettings) {
        val clean = settings.normalized()
        val obj = JSONObject().apply {
            put("deviceMode", clean.deviceMode.wireValue)
            put("deviceModeInitialized", clean.deviceModeInitialized)
            put("downloadMode", clean.downloadMode.wireValue)
            put("region", clean.region)
            put("language", clean.language)
            put("theme", clean.theme.wireValue)
            put("autoCleanupEnabled", clean.autoCleanupEnabled)
            put("retentionDays", clean.retentionDays)
            put("currentHomeWallpaperPath", clean.currentHomeWallpaperPath)
            put("currentLockWallpaperPath", clean.currentLockWallpaperPath)
        }
        val tmp = File(context.filesDir, "settings.json.tmp")
        tmp.writeText(obj.toString(2), Charsets.UTF_8)
        tmp.renameTo(settingsFile)
    }
}

class WallpaperDownloadManager(
    private val context: Context,
    private val api: BingApiService
) {
    fun downloadForSettings(metadata: WallpaperMetadata, settings: AppSettings): WallpaperMetadata {
        val mode = settings.deviceMode
        var portraitPath = metadata.localPathPortrait
        var path1080 = metadata.localPath1080P
        var path4K = metadata.localPath4K

        if (mode.needsPortraitDownload) {
            val fileName = BingApiService.buildFileName(metadata, "Portrait")
            val dest = File(AppFolders.subDir(context, AppFolders.SUB_PORTRAIT), fileName)
            if (!isExistingValidImage(dest)) {
                val bytes = api.downloadImageWithFailover(
                    listOf(
                        metadata.urlPortrait,
                        BingApiService.swapHost(metadata.urlPortrait)
                    )
                )
                dest.writeBytes(bytes)
                exportToSystemGallery(bytes, fileName, AppFolders.SUB_PORTRAIT)
            }
            portraitPath = dest.absolutePath
        }

        if (mode.needsLandscapeDownload) {
            val want1080 = settings.downloadMode == DownloadResolutionMode.BOTH ||
                settings.downloadMode == DownloadResolutionMode.ONLY_1080P
            val want4K = settings.downloadMode == DownloadResolutionMode.BOTH ||
                settings.downloadMode == DownloadResolutionMode.ONLY_4K

            if (want1080) {
                val fileName = BingApiService.buildFileName(metadata, "1080P")
                val dest = File(AppFolders.subDir(context, AppFolders.SUB_1080P), fileName)
                if (!isExistingValidImage(dest)) {
                    val bytes = api.downloadImageWithFailover(
                        listOf(
                            metadata.url1080P,
                            BingApiService.swapHost(metadata.url1080P)
                        )
                    )
                    dest.writeBytes(bytes)
                    exportToSystemGallery(bytes, fileName, AppFolders.SUB_1080P)
                }
                path1080 = dest.absolutePath
            }

            if (want4K) {
                val fileName = BingApiService.buildFileName(metadata, "4K")
                val dest = File(AppFolders.subDir(context, AppFolders.SUB_4K), fileName)
                if (!isExistingValidImage(dest)) {
                    val bytes = api.downloadImageWithFailover(
                        listOf(
                            metadata.url4K,
                            BingApiService.swapHost(metadata.url4K),
                            metadata.url1080P
                        )
                    )
                    dest.writeBytes(bytes)
                    exportToSystemGallery(bytes, fileName, AppFolders.SUB_4K)
                }
                path4K = dest.absolutePath
            }
        }

        return metadata.copy(
            localPathPortrait = portraitPath,
            localPath1080P = path1080,
            localPath4K = path4K,
            fetchedAtMillis = System.currentTimeMillis()
        )
    }

    private fun isExistingValidImage(file: File): Boolean {
        if (!file.exists() || file.length() < 4096L) return false
        return runCatching {
            val head = ByteArray(16)
            file.inputStream().use { it.read(head) }
            val b0 = head[0].toInt() and 0xFF
            val b1 = head[1].toInt() and 0xFF
            val b2 = head[2].toInt() and 0xFF
            val b3 = head[3].toInt() and 0xFF
            (b0 == 0xFF && b1 == 0xD8 && b2 == 0xFF) ||
                (b0 == 0x89 && b1 == 0x50 && b2 == 0x4E && b3 == 0x47)
        }.getOrDefault(false)
    }

    private fun exportToSystemGallery(bytes: ByteArray, fileName: String, subFolder: String) {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.Q) return
        runCatching {
            val resolver = context.contentResolver
            val relPath = "${Environment.DIRECTORY_PICTURES}/BingDailyWallpaper/$subFolder"
            // Avoid duplicate MediaStore rows for the same filename
            resolver.delete(
                MediaStore.Images.Media.EXTERNAL_CONTENT_URI,
                "${MediaStore.MediaColumns.DISPLAY_NAME} = ? AND ${MediaStore.MediaColumns.RELATIVE_PATH} LIKE ?",
                arrayOf(fileName, "$relPath%")
            )

            val values = ContentValues().apply {
                put(MediaStore.MediaColumns.DISPLAY_NAME, fileName)
                put(MediaStore.MediaColumns.MIME_TYPE, "image/jpeg")
                put(MediaStore.MediaColumns.RELATIVE_PATH, relPath)
                put(MediaStore.MediaColumns.IS_PENDING, 1)
            }

            val uri = resolver.insert(MediaStore.Images.Media.EXTERNAL_CONTENT_URI, values) ?: return
            resolver.openOutputStream(uri)?.use { out ->
                out.write(bytes)
            }
            val done = ContentValues().apply {
                put(MediaStore.MediaColumns.IS_PENDING, 0)
            }
            resolver.update(uri, done, null, null)
        }
    }
}

object AndroidWallpaperApplier {

    fun applyWallpaper(
        context: Context,
        imagePath: String,
        target: WallpaperApplyTarget,
        deviceMode: DeviceScreenMode
    ) {
        val file = File(imagePath)
        if (!file.exists()) {
            throw FileNotFoundException("Wallpaper file not found: $imagePath")
        }

        val wm = WallpaperManager.getInstance(context)
        val flags = when (target) {
            WallpaperApplyTarget.HOME_ONLY -> WallpaperManager.FLAG_SYSTEM
            WallpaperApplyTarget.LOCK_ONLY -> WallpaperManager.FLAG_LOCK
            WallpaperApplyTarget.HOME_AND_LOCK -> WallpaperManager.FLAG_SYSTEM or WallpaperManager.FLAG_LOCK
        }

        val (screenW, screenH) = readPhysicalScreenPixels(context)
        val rawBitmap = decodeSampledBitmap(file, maxDimension = 3840)
            ?: throw IllegalStateException("Unable to decode wallpaper image.")

        val isPortraitImage = rawBitmap.height >= rawBitmap.width
        val fittedBitmap = if (isPortraitImage || deviceMode == DeviceScreenMode.PORTRAIT_PHONE || deviceMode == DeviceScreenMode.FOLD_VERTICAL) {
            // Fit cleanly to portrait display ratio (including tall 21:9 ~ 22:9 Flip screens)
            val targetW = min(screenW, screenH).coerceAtLeast(1080)
            val targetH = max(screenW, screenH).coerceAtLeast(1920)
            centerCropToAspect(rawBitmap, targetW, targetH)
        } else {
            // Landscape image for Pad or unfolded Horizontal Foldable: keep wide crispness
            rawBitmap
        }

        try {
            wm.setBitmap(fittedBitmap, null, true, flags)
        } finally {
            if (fittedBitmap !== rawBitmap && !rawBitmap.isRecycled) {
                rawBitmap.recycle()
            }
        }
    }

    fun centerCropToAspect(source: Bitmap, targetWidth: Int, targetHeight: Int): Bitmap {
        if (targetWidth <= 0 || targetHeight <= 0) return source
        val srcW = source.width
        val srcH = source.height
        if (srcW <= 0 || srcH <= 0) return source

        val targetRatio = targetWidth.toFloat() / targetHeight.toFloat()
        val srcRatio = srcW.toFloat() / srcH.toFloat()

        val cropW: Int
        val cropH: Int
        if (srcRatio > targetRatio) {
            cropH = srcH
            cropW = (srcH * targetRatio).roundToInt().coerceIn(1, srcW)
        } else {
            cropW = srcW
            cropH = (srcW / targetRatio).roundToInt().coerceIn(1, srcH)
        }

        val x = ((srcW - cropW) / 2).coerceAtLeast(0)
        val y = ((srcH - cropH) / 2).coerceAtLeast(0)
        if (x == 0 && y == 0 && cropW == srcW && cropH == srcH) {
            return source
        }
        return Bitmap.createBitmap(source, x, y, cropW, cropH)
    }

    fun decodeSampledBitmap(file: File, maxDimension: Int): Bitmap? {
        if (!file.exists()) return null
        val bounds = BitmapFactory.Options().apply { inJustDecodeBounds = true }
        BitmapFactory.decodeFile(file.absolutePath, bounds)
        val w = bounds.outWidth
        val h = bounds.outHeight
        if (w <= 0 || h <= 0) return null

        var sample = 1
        while (max(w / sample, h / sample) > maxDimension) {
            sample *= 2
        }
        val opts = BitmapFactory.Options().apply {
            inSampleSize = sample
            inPreferredConfig = Bitmap.Config.ARGB_8888
        }
        return BitmapFactory.decodeFile(file.absolutePath, opts)
    }

    @Suppress("DEPRECATION")
    private fun readPhysicalScreenPixels(context: Context): Pair<Int, Int> {
        val windowManager = context.getSystemService(Context.WINDOW_SERVICE) as? WindowManager
            ?: return 1080 to 2400

        return if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
            val b = windowManager.currentWindowMetrics.bounds
            b.width().coerceAtLeast(720) to b.height().coerceAtLeast(1280)
        } else {
            val dm = DisplayMetrics()
            windowManager.defaultDisplay.getRealMetrics(dm)
            dm.widthPixels.coerceAtLeast(720) to dm.heightPixels.coerceAtLeast(1280)
        }
    }
}

data class CleanupResult(
    val deletedCount: Int,
    val freedBytes: Long
)

object CleanupService {
    private val VALID_EXTS = setOf("jpg", "jpeg", "png")
    private val DATE_FMT = DateTimeFormatter.ofPattern("yyyy-MM-dd", Locale.US)

    fun runCleanup(
        context: Context,
        settings: AppSettings,
        today: LocalDate = LocalDate.now()
    ): CleanupResult {
        if (!settings.autoCleanupEnabled) return CleanupResult(0, 0L)
        val folders = listOf(
            AppFolders.subDir(context, AppFolders.SUB_PORTRAIT),
            AppFolders.subDir(context, AppFolders.SUB_1080P),
            AppFolders.subDir(context, AppFolders.SUB_4K)
        )
        return executeCleanupOnFolders(
            folders = folders,
            retentionDays = settings.retentionDays,
            protectedPaths = setOf(settings.currentHomeWallpaperPath, settings.currentLockWallpaperPath),
            today = today,
            onDeletedFileName = { fileName ->
                removeFromMediaStoreIfPresent(context, fileName)
            }
        )
    }

    fun executeCleanupOnFolders(
        folders: List<File>,
        retentionDays: Int,
        protectedPaths: Set<String>,
        today: LocalDate = LocalDate.now(),
        onDeletedFileName: ((String) -> Unit)? = null
    ): CleanupResult {
        val days = retentionDays.coerceAtLeast(1)
        val cutoff = today.minusDays((days - 1).toLong())
        val normalizedProtected = protectedPaths
            .filter { it.isNotBlank() }
            .map { runCatching { File(it).canonicalPath }.getOrDefault(it) }
            .toSet()

        var deleted = 0
        var freed = 0L

        for (folder in folders.distinct()) {
            val files = folder.listFiles() ?: continue
            for (file in files) {
                if (!file.isFile) continue
                val ext = file.extension.lowercase(Locale.ROOT)
                if (ext !in VALID_EXTS) continue

                val canonical = runCatching { file.canonicalPath }.getOrDefault(file.absolutePath)
                if (canonical in normalizedProtected) continue

                val fileDate = parseFileDate(file, today)
                if (fileDate.isBefore(cutoff)) {
                    val size = file.length()
                    val name = file.name
                    if (file.delete()) {
                        deleted += 1
                        freed += size
                        onDeletedFileName?.invoke(name)
                    }
                }
            }
        }
        return CleanupResult(deleted, freed)
    }

    private fun parseFileDate(file: File, fallback: LocalDate): LocalDate {
        val stem = file.nameWithoutExtension
        if (stem.length >= 10) {
            val prefix = stem.substring(0, 10)
            runCatching { return LocalDate.parse(prefix, DATE_FMT) }
        }
        return runCatching {
            Instant.ofEpochMilli(file.lastModified()).atZone(ZoneId.systemDefault()).toLocalDate()
        }.getOrDefault(fallback)
    }

    private fun removeFromMediaStoreIfPresent(context: Context, fileName: String) {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.Q) return
        runCatching {
            context.contentResolver.delete(
                MediaStore.Images.Media.EXTERNAL_CONTENT_URI,
                "${MediaStore.MediaColumns.DISPLAY_NAME} = ? AND ${MediaStore.MediaColumns.RELATIVE_PATH} LIKE ?",
                arrayOf(fileName, "%BingDailyWallpaper%")
            )
        }
    }
}

class HistoryStore(private val context: Context) {
    private val historyFile: File
        get() = File(context.filesDir, "history.json")

    fun upsert(item: WallpaperMetadata) {
        val list = loadRaw().toMutableList()
        val idx = list.indexOfFirst { it.id == item.id || (it.date == item.date && it.region == item.region) }
        if (idx >= 0) {
            val existing = list[idx]
            val merged = item.copy(
                localPathPortrait = item.localPathPortrait?.takeIf { File(it).exists() } ?: existing.localPathPortrait?.takeIf { File(it).exists() },
                localPath1080P = item.localPath1080P?.takeIf { File(it).exists() } ?: existing.localPath1080P?.takeIf { File(it).exists() },
                localPath4K = item.localPath4K?.takeIf { File(it).exists() } ?: existing.localPath4K?.takeIf { File(it).exists() }
            )
            list[idx] = merged
        } else {
            list.add(item)
        }
        saveRaw(list)
    }

    fun availableHistory(): List<WallpaperMetadata> {
        val list = loadRaw().toMutableList()
        scanSubFolder(AppFolders.subDir(context, AppFolders.SUB_PORTRAIT), kind = "Portrait", catalog = list)
        scanSubFolder(AppFolders.subDir(context, AppFolders.SUB_4K), kind = "4K", catalog = list)
        scanSubFolder(AppFolders.subDir(context, AppFolders.SUB_1080P), kind = "1080P", catalog = list)

        val valid = list
            .filter { it.hasAnyLocalFile }
            .sortedWith(compareByDescending<WallpaperMetadata> { it.date }.thenByDescending { it.fetchedAtMillis })
        saveRaw(valid)
        return valid
    }

    private fun scanSubFolder(folder: File, kind: String, catalog: MutableList<WallpaperMetadata>) {
        val files = folder.listFiles() ?: return
        val validExts = setOf("jpg", "jpeg", "png")
        val dateFmt = DateTimeFormatter.ofPattern("yyyy-MM-dd", Locale.US)

        for (file in files) {
            if (!file.isFile || file.extension.lowercase(Locale.ROOT) !in validExts) continue
            val path = file.absolutePath
            if (catalog.any { it.localPathPortrait == path || it.localPath4K == path || it.localPath1080P == path }) {
                continue
            }

            val fallbackDate = runCatching {
                Instant.ofEpochMilli(file.lastModified()).atZone(ZoneId.systemDefault()).toLocalDate().format(dateFmt)
            }.getOrDefault(LocalDate.now().format(dateFmt))

            val (dateStr, parsedTitle, region) = parseFileName(file.nameWithoutExtension, fallbackDate)
            val existingIdx = catalog.indexOfFirst { it.date == dateStr && it.region == region }

            if (existingIdx >= 0) {
                val old = catalog[existingIdx]
                catalog[existingIdx] = when (kind) {
                    "Portrait" -> old.copy(localPathPortrait = old.localPathPortrait ?: path)
                    "4K" -> old.copy(localPath4K = old.localPath4K ?: path)
                    else -> old.copy(localPath1080P = old.localPath1080P ?: path)
                }
            } else {
                catalog.add(
                    WallpaperMetadata(
                        id = "${dateStr}_${region}_${UUID.randomUUID().toString().take(6)}",
                        date = dateStr,
                        title = parsedTitle,
                        copyright = "",
                        copyrightLink = "",
                        region = region,
                        urlBase = "",
                        urlPortrait = "",
                        url1080P = "",
                        url4K = "",
                        localPathPortrait = if (kind == "Portrait") path else null,
                        localPath1080P = if (kind == "1080P") path else null,
                        localPath4K = if (kind == "4K") path else null,
                        fetchedAtMillis = file.lastModified()
                    )
                )
            }
        }
    }

    private fun parseFileName(stem: String, fallbackDate: String): Triple<String, String, String> {
        val parts = stem.split("_").filter { it.isNotEmpty() }
        var dateStr = fallbackDate
        var idx = 0
        if (parts.isNotEmpty() && parts[0].matches(Regex("\\d{4}-\\d{2}-\\d{2}"))) {
            dateStr = parts[0]
            idx = 1
        }
        var end = parts.size
        if (end > idx && parts[end - 1].uppercase(Locale.ROOT) in setOf("PORTRAIT", "4K", "1080P")) {
            end -= 1
        }
        var region = "zh-CN"
        if (end > idx && parts[end - 1].contains("-")) {
            region = parts[end - 1]
            end -= 1
        }
        val title = if (end > idx) parts.subList(idx, end).joinToString(" ") else stem
        return Triple(dateStr, title, region)
    }

    private fun loadRaw(): List<WallpaperMetadata> {
        if (!historyFile.exists()) return emptyList()
        return runCatching {
            val arr = JSONArray(historyFile.readText(Charsets.UTF_8))
            val out = ArrayList<WallpaperMetadata>(arr.length())
            for (i in 0 until arr.length()) {
                val o = arr.optJSONObject(i) ?: continue
                out.add(
                    WallpaperMetadata(
                        id = o.optString("id", ""),
                        date = o.optString("date", ""),
                        title = o.optString("title", ""),
                        copyright = o.optString("copyright", ""),
                        copyrightLink = o.optString("copyrightLink", ""),
                        region = o.optString("region", "zh-CN"),
                        urlBase = o.optString("urlBase", ""),
                        urlPortrait = o.optString("urlPortrait", ""),
                        url1080P = o.optString("url1080P", ""),
                        url4K = o.optString("url4K", ""),
                        localPathPortrait = o.optString("localPathPortrait", "").ifBlank { null },
                        localPath1080P = o.optString("localPath1080P", "").ifBlank { null },
                        localPath4K = o.optString("localPath4K", "").ifBlank { null },
                        fetchedAtMillis = o.optLong("fetchedAtMillis", System.currentTimeMillis())
                    )
                )
            }
            out
        }.getOrDefault(emptyList())
    }

    private fun saveRaw(items: List<WallpaperMetadata>) {
        val arr = JSONArray()
        for (item in items) {
            arr.put(
                JSONObject().apply {
                    put("id", item.id)
                    put("date", item.date)
                    put("title", item.title)
                    put("copyright", item.copyright)
                    put("copyrightLink", item.copyrightLink)
                    put("region", item.region)
                    put("urlBase", item.urlBase)
                    put("urlPortrait", item.urlPortrait)
                    put("url1080P", item.url1080P)
                    put("url4K", item.url4K)
                    put("localPathPortrait", item.localPathPortrait ?: "")
                    put("localPath1080P", item.localPath1080P ?: "")
                    put("localPath4K", item.localPath4K ?: "")
                    put("fetchedAtMillis", item.fetchedAtMillis)
                }
            )
        }
        historyFile.writeText(arr.toString(2), Charsets.UTF_8)
    }
}

data class UpdateCheckInfo(
    val hasUpdate: Boolean,
    val latestTag: String,
    val releaseUrl: String
)

object UpdateChecker {
    fun checkLatest(): UpdateCheckInfo {
        val conn = (URL(AppInfo.GITHUB_LATEST_API).openConnection() as HttpURLConnection).apply {
            requestMethod = "GET"
            connectTimeout = 15_000
            readTimeout = 15_000
            setRequestProperty("User-Agent", "${AppInfo.APP_NAME}/${AppInfo.VERSION}")
            setRequestProperty("Accept", "application/vnd.github+json")
        }
        return try {
            val code = conn.responseCode
            if (code !in 200..299) {
                throw IllegalStateException("HTTP $code")
            }
            val text = conn.inputStream.bufferedReader(Charsets.UTF_8).use { it.readText() }
            val obj = JSONObject(text)
            val tag = obj.optString("tag_name", "v${AppInfo.VERSION}")
            val url = obj.optString("html_url", AppInfo.GITHUB_RELEASES_URL)
            UpdateCheckInfo(
                hasUpdate = isNewer(AppInfo.VERSION, tag),
                latestTag = tag,
                releaseUrl = url
            )
        } finally {
            conn.disconnect()
        }
    }

    fun isNewer(current: String, remote: String): Boolean {
        val c = parseVersion(current)
        val r = parseVersion(remote)
        val len = max(c.size, r.size)
        for (i in 0 until len) {
            val cv = c.getOrElse(i) { 0 }
            val rv = r.getOrElse(i) { 0 }
            if (rv > cv) return true
            if (rv < cv) return false
        }
        return false
    }

    private fun parseVersion(raw: String): List<Int> {
        var clean = raw.trim().removePrefix("v").removePrefix("V")
        val dash = clean.indexOf('-')
        if (dash >= 0) clean = clean.substring(0, dash)
        return clean.split('.').map { it.toIntOrNull() ?: 0 }
    }
}
