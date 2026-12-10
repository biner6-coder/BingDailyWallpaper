package com.biner6.bingdailywallpaper.model

import java.io.File
import java.util.Locale
import kotlin.math.max
import kotlin.math.min

object AppInfo {
    const val APP_NAME = "BingDailyWallpaper"
    const val VERSION = "0.3"
    const val PLATFORM_ARCH = "android"
    const val GITHUB_REPO_URL = "https://github.com/biner6-coder/BingDailyWallpaper"
    const val GITHUB_RELEASES_URL = "https://github.com/biner6-coder/BingDailyWallpaper/releases"
    const val GITHUB_LATEST_API = "https://api.github.com/repos/biner6-coder/BingDailyWallpaper/releases/latest"
}

enum class DeviceScreenMode(val wireValue: String) {
    PORTRAIT_PHONE("PortraitPhone"),
    FOLD_HORIZONTAL("FoldHorizontal"),
    FOLD_VERTICAL("FoldVertical"),
    TABLET_PAD("TabletPad");

    val needsPortraitDownload: Boolean
        get() = this == PORTRAIT_PHONE || this == FOLD_VERTICAL || this == FOLD_HORIZONTAL

    val needsLandscapeDownload: Boolean
        get() = this == FOLD_HORIZONTAL || this == TABLET_PAD

    val supportsResolutionChoice: Boolean
        get() = needsLandscapeDownload

    companion object {
        fun fromWire(value: String?): DeviceScreenMode {
            return entries.firstOrNull { it.wireValue.equals(value, ignoreCase = true) } ?: PORTRAIT_PHONE
        }

        fun detectDefaultMode(smallestWidthDp: Int, widthDp: Int, heightDp: Int): DeviceScreenMode {
            val minDim = max(1, min(widthDp, heightDp))
            val maxDim = max(widthDp, heightDp)
            val aspect = maxDim.toFloat() / minDim.toFloat()
            return when {
                smallestWidthDp >= 580 && aspect < 1.36f -> FOLD_HORIZONTAL
                smallestWidthDp >= 600 -> TABLET_PAD
                aspect >= 2.22f -> FOLD_VERTICAL
                else -> PORTRAIT_PHONE
            }
        }
    }
}

enum class DownloadResolutionMode(val wireValue: String) {
    BOTH("Both"),
    ONLY_1080P("Only1080P"),
    ONLY_4K("Only4K");

    companion object {
        fun fromWire(value: String?): DownloadResolutionMode {
            return entries.firstOrNull { it.wireValue.equals(value, ignoreCase = true) } ?: BOTH
        }
    }
}

enum class AppThemeMode(val wireValue: String) {
    LIGHT("Light"),
    DARK("Dark");

    companion object {
        fun fromWire(value: String?): AppThemeMode {
            return entries.firstOrNull { it.wireValue.equals(value, ignoreCase = true) } ?: LIGHT
        }
    }
}

enum class WallpaperApplyTarget {
    HOME_ONLY,
    LOCK_ONLY,
    HOME_AND_LOCK
}

enum class WallpaperOrientationVariant {
    PORTRAIT,
    LANDSCAPE
}

data class AppSettings(
    val deviceMode: DeviceScreenMode = DeviceScreenMode.PORTRAIT_PHONE,
    val deviceModeInitialized: Boolean = false,
    val downloadMode: DownloadResolutionMode = DownloadResolutionMode.BOTH,
    val region: String = "zh-CN",
    val language: String = detectSystemLanguage(),
    val theme: AppThemeMode = AppThemeMode.LIGHT,
    val autoCleanupEnabled: Boolean = true,
    val retentionDays: Int = 30,
    val currentHomeWallpaperPath: String = "",
    val currentLockWallpaperPath: String = ""
) {
    fun normalized(): AppSettings {
        val validLangs = setOf("zh-CN", "zh-TW", "en-US", "ja-JP", "ko-KR")
        val cleanRegion = region.trim().ifEmpty { "zh-CN" }
        val cleanLang = if (language in validLangs) language else detectSystemLanguage()
        val cleanDays = retentionDays.coerceIn(1, 3650)
        return copy(
            region = cleanRegion,
            language = cleanLang,
            retentionDays = cleanDays
        )
    }

    companion object {
        fun detectSystemLanguage(locale: Locale = Locale.getDefault()): String {
            val lang = locale.language.lowercase(Locale.ROOT)
            val country = locale.country.lowercase(Locale.ROOT)
            val script = locale.script.lowercase(Locale.ROOT)
            return when {
                lang == "zh" && (script == "hant" || country in setOf("tw", "hk", "mo")) -> "zh-TW"
                lang == "zh" -> "zh-CN"
                lang == "ja" -> "ja-JP"
                lang == "ko" -> "ko-KR"
                lang == "en" -> "en-US"
                else -> "zh-CN"
            }
        }
    }
}

data class WallpaperMetadata(
    val id: String,
    val date: String,
    val title: String,
    val copyright: String,
    val copyrightLink: String,
    val region: String,
    val urlBase: String,
    val urlPortrait: String,
    val url1080P: String,
    val url4K: String,
    val localPathPortrait: String? = null,
    val localPath1080P: String? = null,
    val localPath4K: String? = null,
    val fetchedAtMillis: Long = System.currentTimeMillis()
) {
    val hasPortraitFile: Boolean
        get() = !localPathPortrait.isNullOrBlank() && File(localPathPortrait).exists()

    val has1080PFile: Boolean
        get() = !localPath1080P.isNullOrBlank() && File(localPath1080P).exists()

    val has4KFile: Boolean
        get() = !localPath4K.isNullOrBlank() && File(localPath4K).exists()

    val hasLandscapeFile: Boolean
        get() = has4KFile || has1080PFile

    val hasAnyLocalFile: Boolean
        get() = hasPortraitFile || has4KFile || has1080PFile

    val preferredLandscapePath: String?
        get() = when {
            has4KFile -> localPath4K
            has1080PFile -> localPath1080P
            else -> null
        }

    fun preferredPathForMode(mode: DeviceScreenMode, isWideScreenNow: Boolean): String? {
        return when (mode) {
            DeviceScreenMode.PORTRAIT_PHONE,
            DeviceScreenMode.FOLD_VERTICAL -> {
                if (hasPortraitFile) localPathPortrait else preferredLandscapePath
            }
            DeviceScreenMode.TABLET_PAD -> {
                preferredLandscapePath ?: if (hasPortraitFile) localPathPortrait else null
            }
            DeviceScreenMode.FOLD_HORIZONTAL -> {
                if (isWideScreenNow) {
                    preferredLandscapePath ?: if (hasPortraitFile) localPathPortrait else null
                } else {
                    if (hasPortraitFile) localPathPortrait else preferredLandscapePath
                }
            }
        }
    }

    fun pathForVariant(variant: WallpaperOrientationVariant): String? {
        return when (variant) {
            WallpaperOrientationVariant.PORTRAIT -> if (hasPortraitFile) localPathPortrait else preferredLandscapePath
            WallpaperOrientationVariant.LANDSCAPE -> preferredLandscapePath ?: if (hasPortraitFile) localPathPortrait else null
        }
    }

    fun resolutionBadge(portraitTag: String, onlineTag: String): String {
        val parts = mutableListOf<String>()
        if (hasPortraitFile) parts.add(portraitTag)
        if (has4KFile && has1080PFile) {
            parts.add("4K + 1080P")
        } else if (has4KFile) {
            parts.add("4K UHD")
        } else if (has1080PFile) {
            parts.add("1080P")
        }
        return if (parts.isEmpty()) onlineTag else parts.joinToString(" · ")
    }

    fun displayTitle(language: String, fallbackLabel: String): String {
        if (title.isNotBlank()) {
            return if (language == "zh-TW") ChineseConverter.toTraditional(title) else title
        }
        return if (date.isBlank()) fallbackLabel else "$fallbackLabel ($date)"
    }

    fun displayCopyright(language: String): String {
        if (copyright.isBlank()) return ""
        return if (language == "zh-TW") ChineseConverter.toTraditional(copyright) else copyright
    }

    fun extractAssetKey(): String? {
        if (urlBase.isBlank()) return null
        val idx = urlBase.indexOf("OHR.", ignoreCase = true)
        if (idx < 0) return null
        val tail = urlBase.substring(idx)
        val uIdx = tail.indexOf('_')
        if (uIdx > 0) return tail.substring(0, uIdx)
        val aIdx = tail.indexOf('&')
        if (aIdx > 0) return tail.substring(0, aIdx)
        return tail
    }
}

data class RegionOption(
    val code: String,
    val zhCN: String,
    val zhTW: String,
    val enUS: String,
    val jaJP: String,
    val koKR: String
) {
    fun displayName(language: String): String {
        val label = when (language) {
            "zh-TW" -> zhTW
            "en-US" -> enUS
            "ja-JP" -> jaJP
            "ko-KR" -> koKR
            else -> zhCN
        }
        return "$label ($code)"
    }

    companion object {
        val supported: List<RegionOption> = listOf(
            RegionOption("zh-CN", "中国大陆", "中國大陸", "China Mainland", "中国本土", "중국 본토"),
            RegionOption("zh-HK", "中国香港", "中國香港", "Hong Kong", "香港", "홍콩"),
            RegionOption("zh-TW", "中国台湾", "中國台灣", "Taiwan", "台湾", "대만"),
            RegionOption("en-US", "美国", "美國", "United States", "アメリカ", "미국"),
            RegionOption("ja-JP", "日本", "日本", "Japan", "日本", "일본"),
            RegionOption("ko-KR", "韩国", "韓國", "South Korea", "韓国", "대한민국"),
            RegionOption("en-GB", "英国", "英國", "United Kingdom", "イギリス", "영국"),
            RegionOption("de-DE", "德国", "德國", "Germany", "ドイツ", "독일"),
            RegionOption("fr-FR", "法国", "法國", "France", "フランス", "프랑스"),
            RegionOption("en-CA", "加拿大", "加拿大", "Canada", "カナダ", "캐나다"),
            RegionOption("en-AU", "澳大利亚", "澳洲", "Australia", "オーストラリア", "호주"),
            RegionOption("es-ES", "西班牙", "西班牙", "Spain", "スペイン", "스페인"),
            RegionOption("it-IT", "意大利", "義大利", "Italy", "イタリア", "이탈리아"),
            RegionOption("pt-BR", "巴西", "巴西", "Brazil", "ブラジル", "브라질"),
            RegionOption("en-IN", "印度", "印度", "India", "インド", "인도"),
            RegionOption("en-WW", "全球/国际", "全球/國際", "Global / International", "グローバル", "글로벌")
        )
    }
}

object ChineseConverter {
    private val fallbackMap: Map<Char, Char> by lazy {
        val simp = "万与专业丛东丝丢两严丧个丰临为丽举么义乌乐乔习乡书买乱争于亏云亚产亩亲亿仅从仑仓仪们价众优伙会伞伟传伤伦伪伯估伴伸似但位低住体何余佛作你佩佳使例供依侠侣侦侧侨侮侯侵便促俄俊俗保信俩俭修俯俱俺倍倒候倚借倡倦倩倪债值倾假偎偏做停健偶偷偿傅储催傲傻像僧儒儿允元兄充兆先光克免兑兔入兰关兴兹养兽内冈册再冒写军农冠冬冰冲决况冻净凄准凉凌减凑凝几凡凤凭凯凶凸出击函凿刀分切刊刑划列刘则刚创初判利删别刮到制刷券刹刺刻剂剃削前剑剔剖剥剧剩剪副割力劝办功加务劣动助努劫励劲劳势勃勇勉勋勒动勘募勤勾勿包匆化北匙匠匪汇匹区医华协单卖卢卤卧卫却卷厂厅历厉压厌厕厘厚原厢去县参又叉及友双反发叔取受变叙叛口古另只叫召叮可台史右叶号司叹叼叽吁吃各合吉同名后吏吐向吓吕吗君吝吞吟吠否吧吨吩含听吭吮启吱吴吵吸吹吻吼呀呆呈告呐呕员呛呜呢周味呵呸呼命咀呻咄咆和咏咐咒咔咕咖咙咛咝咣咤咦咧咨咩咪咬咯咱咳咸咽哀品哄哆哇哈哉响哎哑哗哟哥哦哩哪哭哮哲哺哼唁唆唇唉唏唐唔唠唤唧唬售唯唱唾啃啄商啊啡啤啥啦啪啬啮啰啸啼喂善喇喉喊喋喘喜喝喟喧喳喷喻喽嗅"
        val trad = "萬與專業叢東絲丟兩嚴喪個豐臨為麗舉麼義烏樂喬習鄉書買亂爭於虧雲亞產畝親億僅從侖倉儀們價眾優夥會傘偉傳傷倫偽伯估伴伸似但位低住體何餘佛作你佩佳使例供依俠侶偵側僑侮侯侵便促俄俊俗保信倆儉修俯俱俺倍倒候倚借倡倦倩倪債值傾假偎偏做停健偶偷償傅儲催傲傻像僧儒兒允元兄充兆先光克免兌兔入蘭關興茲養獸內岡冊再冒寫軍農冠冬冰衝決況凍淨淒準涼凌減湊凝幾凡鳳憑凱凶凸出擊函鑿刀分切刊刑劃列劉則剛創初判利刪別刮到制刷券剎刺刻劑剃削前劍剔剖剝劇剩剪副割力勸辦功加務劣動助努劫勵勁勞勢勃勇勉勳勒動勘募勤勾勿包匆化北匙匠匪匯匹區醫華協單賣盧鹵臥衛卻卷廠廳歷厲壓厭廁釐厚原廂去縣參又叉及友雙反發叔取受變敘叛口古另隻叫召叮可台史右葉號司嘆叼嘰籲吃各合吉同名後吏吐向嚇呂嗎君吝吞吟吠否吧噸吩含聽吭吮啟吱吳吵吸吹吻吼呀呆呈告吶嘔員嗆嗚呢周味呵呸呼命咀呻咄咆和詠咐咒咔咕咖嚨嚀噝咣咤咦咧諮咩咪咬咯咱咳鹹咽哀品哄哆哇哈哉響哎啞嘩喲哥哦哩哪哭哮哲哺哼唁唆唇唉唏唐唔嘮喚唧唬售唯唱唾啃啄商啊啡啤啥啦啪嗇嚙囉嘯啼喂善喇喉喊喋喘喜喝喟喧喳噴喻嘍嗅"
        val extraPairs = mapOf(
            '北' to '北', '极' to '極', '覆' to '覆', '盖' to '蓋', '国' to '國', '图' to '圖',
            '风' to '風', '景' to '景', '湾' to '灣', '岛' to '島', '海' to '海', '峡' to '峽',
            '山' to '山', '脉' to '脈', '护' to '護', '区' to '區', '公' to '公', '园' to '園',
            '摄' to '攝', '影' to '影', '师' to '師', '版' to '版', '权' to '權', '必' to '必',
            '应' to '應', '壁' to '壁', '纸' to '紙', '兰' to '蘭', '鸟' to '鳥', '鱼' to '魚',
            '龙' to '龍', '马' to '馬', '门' to '門', '间' to '間', '阳' to '陽', '阴' to '陰',
            '雪' to '雪', '雾' to '霧', '霞' to '霞', '露' to '露', '青' to '青', '静' to '靜',
            '顶' to '頂', '顺' to '順', '须' to '須', '顿' to '頓', '预' to '預', '领' to '領',
            '馆' to '館', '香' to '香', '高' to '高', '鲜' to '鮮', '鹿' to '鹿', '黄' to '黃',
            '黑' to '黑', '齐' to '齊', '树' to '樹', '林' to '林', '桥' to '橋', '湖' to '湖',
            '滩' to '灘', '瀑' to '瀑', '湾' to '灣', '港' to '港', '城' to '城', '堡' to '堡',
            '塔' to '塔', '宫' to '宮', '寺' to '寺', '庙' to '廟', '庄' to '莊', '镇' to '鎮',
            '村' to '村', '秋' to '秋', '春' to '春', '夏' to '夏', '冬' to '冬', '昼' to '晝',
            '夜' to '夜', '晨' to '晨', '晚' to '晚', '星' to '星', '月' to '月', '日' to '日',
            '爱' to '愛', '恋' to '戀', '梦' to '夢', '幻' to '幻', '蓝' to '藍', '绿' to '綠',
            '红' to '紅', '银' to '銀', '金' to '金', '铁' to '鐵', '铜' to '銅', '锦' to '錦',
            '长' to '長', '阔' to '闊', '远' to '遠', '近' to '近', '边' to '邊', '达' to '達',
            '过' to '過', '迈' to '邁', '连' to '連', '迹' to '跡', '选' to '選', '遗' to '遺'
        )
        val map = HashMap<Char, Char>(simp.length + extraPairs.size)
        val len = min(simp.length, trad.length)
        for (i in 0 until len) {
            map[simp[i]] = trad[i]
        }
        map.putAll(extraPairs)
        map
    }

    fun toTraditional(text: String): String {
        if (text.isEmpty()) return text
        // Prefer Android's full ICU Hans-Hant transliterator on API 29+ when running on device
        try {
            val clazz = Class.forName("android.icu.text.Transliterator")
            val getInstance = clazz.getMethod("getInstance", String::class.java)
            val transliterator = getInstance.invoke(null, "Hans-Hant")
            val transliterate = clazz.getMethod("transliterate", String::class.java)
            val converted = transliterate.invoke(transliterator, text) as? String
            if (!converted.isNullOrEmpty()) {
                return converted
            }
        } catch (_: Throwable) {
            // Fall through to lightweight dictionary mapping on API 26-28 or JVM unit tests
        }

        val sb = StringBuilder(text.length)
        for (ch in text) {
            sb.append(fallbackMap[ch] ?: ch)
        }
        return sb.toString()
    }

    fun containsChinese(text: String): Boolean {
        return text.any { it.code in 0x4E00..0x9FFF }
    }

    fun containsCjkOrKanaOrHangul(text: String): Boolean {
        return text.any { ch ->
            val v = ch.code
            (v in 0x3000..0x9FFF) || (v in 0xAC00..0xD7AF) || (v in 0xFF01..0xFF60)
        }
    }
}
