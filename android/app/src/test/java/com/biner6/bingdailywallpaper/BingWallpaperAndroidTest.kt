package com.biner6.bingdailywallpaper

import com.biner6.bingdailywallpaper.i18n.Localization
import com.biner6.bingdailywallpaper.model.ChineseConverter
import com.biner6.bingdailywallpaper.model.DeviceScreenMode
import com.biner6.bingdailywallpaper.model.RegionOption
import com.biner6.bingdailywallpaper.service.BingApiService
import com.biner6.bingdailywallpaper.service.CleanupService
import com.biner6.bingdailywallpaper.service.UpdateChecker
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test
import java.nio.file.Files
import java.time.LocalDate

class BingWallpaperAndroidTest {

    @Test
    fun deviceScreenModesMatchPortraitFoldableAndPadSpecs() {
        // 1. Standard portrait phone: portrait only, no 1080P/4K resolution choice
        assertTrue(DeviceScreenMode.PORTRAIT_PHONE.needsPortraitDownload)
        assertFalse(DeviceScreenMode.PORTRAIT_PHONE.needsLandscapeDownload)
        assertFalse(DeviceScreenMode.PORTRAIT_PHONE.supportsResolutionChoice)

        // 2. Vertical Flip foldable: portrait only, no 1080P/4K resolution choice
        assertTrue(DeviceScreenMode.FOLD_VERTICAL.needsPortraitDownload)
        assertFalse(DeviceScreenMode.FOLD_VERTICAL.needsLandscapeDownload)
        assertFalse(DeviceScreenMode.FOLD_VERTICAL.supportsResolutionChoice)

        // 3. Horizontal book-style Fold: downloads BOTH portrait + landscape HD
        assertTrue(DeviceScreenMode.FOLD_HORIZONTAL.needsPortraitDownload)
        assertTrue(DeviceScreenMode.FOLD_HORIZONTAL.needsLandscapeDownload)
        assertTrue(DeviceScreenMode.FOLD_HORIZONTAL.supportsResolutionChoice)

        // 4. Android Pad: landscape 1080P & 4K
        assertFalse(DeviceScreenMode.TABLET_PAD.needsPortraitDownload)
        assertTrue(DeviceScreenMode.TABLET_PAD.needsLandscapeDownload)
        assertTrue(DeviceScreenMode.TABLET_PAD.supportsResolutionChoice)

        // Auto-detection heuristics
        assertEquals(DeviceScreenMode.PORTRAIT_PHONE, DeviceScreenMode.detectDefaultMode(390, 390, 844))
        assertEquals(DeviceScreenMode.FOLD_VERTICAL, DeviceScreenMode.detectDefaultMode(370, 370, 880))
        assertEquals(DeviceScreenMode.FOLD_HORIZONTAL, DeviceScreenMode.detectDefaultMode(670, 670, 760))
        assertEquals(DeviceScreenMode.TABLET_PAD, DeviceScreenMode.detectDefaultMode(800, 1280, 800))
    }

    @Test
    fun bingArchiveJsonBuildsOfficialPortraitAndLandscapeUrlsAndStripsRowInfo() {
        val sampleJson = """
            {"images":[{"enddate":"20261209","urlbase":"/th?id=OHR.DolomitesWinter_ROW1234","copyright":"Dolomites in Winter, Italy (© Getty Images)","title":"Info"}]}
        """.trimIndent()

        val parsed = BingApiService.parseArchiveJson(sampleJson, "https://www.bing.com", "ko-KR")
        assertEquals(1, parsed.size)
        val meta = parsed[0]
        assertEquals("2026-12-09", meta.date)
        assertEquals("Dolomites in Winter, Italy", meta.title)
        assertEquals("OHR.DolomitesWinter", meta.extractAssetKey())
        assertEquals("https://www.bing.com/th?id=OHR.DolomitesWinter_ROW1234_1080x1920.jpg", meta.urlPortrait)
        assertEquals("https://www.bing.com/th?id=OHR.DolomitesWinter_ROW1234_1920x1080.jpg", meta.url1080P)
        assertEquals("https://www.bing.com/th?id=OHR.DolomitesWinter_ROW1234_UHD.jpg", meta.url4K)
    }

    @Test
    fun allFiveLanguagesResolveScreenModesAndThreeApplyOptions() {
        val requiredKeys = listOf(
            "ModePortraitPhone",
            "ModeFoldHorizontal",
            "ModeFoldVertical",
            "ModeTabletPad",
            "BtnApplyHome",
            "BtnApplyLock",
            "BtnApplyBoth",
            "LabelPastWallpapers",
            "SecCleanupTitle",
            "SecAboutTitle"
        )
        for (lang in listOf("zh-CN", "zh-TW", "en-US", "ja-JP", "ko-KR")) {
            for (key in requiredKeys) {
                val resolved = Localization.t(lang, key)
                assertFalse("Missing key $key in $lang", resolved == key)
            }
            val cleanupFormatted = Localization.f(lang, "CleanupDoneFmt", 4, 30, 15.25)
            assertTrue("CleanupDoneFmt failed in $lang: $cleanupFormatted", cleanupFormatted.contains("30"))
        }

        // Pure English region labels in en-US
        assertTrue(
            RegionOption.supported.all { !ChineseConverter.containsCjkOrKanaOrHangul(it.displayName("en-US")) }
        )

        // Simplified -> Traditional Chinese conversion
        val trad = ChineseConverter.toTraditional("北极光下白雪覆盖的森林公园")
        assertTrue(trad.contains("極") && trad.contains("蓋") && trad.contains("園"))
    }

    @Test
    fun cleanupDeletesExpiredFilesWhileProtectingActiveHomeAndLockWallpapers() {
        val tempDir = Files.createTempDirectory("bing_android_cleanup_test").toFile()
        try {
            val today = LocalDate.of(2026, 12, 10)
            val oldExpired = tempDir.resolve("2026-10-01_Autumn_zh-CN_Portrait.jpg").apply { writeBytes(ByteArray(5000)) }
            val oldProtectedHome = tempDir.resolve("2026-10-02_HomeActive_zh-CN_Portrait.jpg").apply { writeBytes(ByteArray(5000)) }
            val oldProtectedLock = tempDir.resolve("2026-10-03_LockActive_zh-CN_4K.jpg").apply { writeBytes(ByteArray(5000)) }
            val recent = tempDir.resolve("2026-12-08_Recent_zh-CN_Portrait.jpg").apply { writeBytes(ByteArray(5000)) }

            val res = CleanupService.executeCleanupOnFolders(
                folders = listOf(tempDir),
                retentionDays = 30,
                protectedPaths = setOf(oldProtectedHome.absolutePath, oldProtectedLock.absolutePath),
                today = today
            )

            assertEquals(1, res.deletedCount)
            assertFalse(oldExpired.exists())
            assertTrue(oldProtectedHome.exists())
            assertTrue(oldProtectedLock.exists())
            assertTrue(recent.exists())
        } finally {
            tempDir.deleteRecursively()
        }
    }

    @Test
    fun semanticVersionComparisonWorks() {
        assertFalse(UpdateChecker.isNewer("0.3", "v0.3"))
        assertTrue(UpdateChecker.isNewer("0.3", "v0.4"))
        assertTrue(UpdateChecker.isNewer("0.3", "v1.0.0"))
    }
}
