package com.biner6.bingdailywallpaper.viewmodel

import android.app.Application
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import com.biner6.bingdailywallpaper.i18n.Localization
import com.biner6.bingdailywallpaper.model.AppInfo
import com.biner6.bingdailywallpaper.model.AppSettings
import com.biner6.bingdailywallpaper.model.AppThemeMode
import com.biner6.bingdailywallpaper.model.DeviceScreenMode
import com.biner6.bingdailywallpaper.model.DownloadResolutionMode
import com.biner6.bingdailywallpaper.model.WallpaperApplyTarget
import com.biner6.bingdailywallpaper.model.WallpaperMetadata
import com.biner6.bingdailywallpaper.model.WallpaperOrientationVariant
import com.biner6.bingdailywallpaper.service.AndroidWallpaperApplier
import com.biner6.bingdailywallpaper.service.BingApiService
import com.biner6.bingdailywallpaper.service.CleanupService
import com.biner6.bingdailywallpaper.service.HistoryStore
import com.biner6.bingdailywallpaper.service.SettingsStore
import com.biner6.bingdailywallpaper.service.UpdateChecker
import com.biner6.bingdailywallpaper.service.WallpaperDownloadManager
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

class WallpaperViewModel(app: Application) : AndroidViewModel(app) {
    private val settingsStore = SettingsStore(app)
    private val historyStore = HistoryStore(app)
    private val bingApi = BingApiService()
    private val downloader = WallpaperDownloadManager(app, bingApi)

    private val _settings = MutableStateFlow(settingsStore.load())
    val settings: StateFlow<AppSettings> = _settings.asStateFlow()

    private val _currentHero = MutableStateFlow<WallpaperMetadata?>(null)
    val currentHero: StateFlow<WallpaperMetadata?> = _currentHero.asStateFlow()

    private val _historyItems = MutableStateFlow<List<WallpaperMetadata>>(emptyList())
    val historyItems: StateFlow<List<WallpaperMetadata>> = _historyItems.asStateFlow()

    private val _isBusy = MutableStateFlow(false)
    val isBusy: StateFlow<Boolean> = _isBusy.asStateFlow()

    private val _pastProgressLabel = MutableStateFlow<String?>(null)
    val pastProgressLabel: StateFlow<String?> = _pastProgressLabel.asStateFlow()

    private val _statusMessage = MutableStateFlow("")
    val statusMessage: StateFlow<String> = _statusMessage.asStateFlow()

    private val _toastEvent = MutableStateFlow<String?>(null)
    val toastEvent: StateFlow<String?> = _toastEvent.asStateFlow()

    private val _isCheckingUpdate = MutableStateFlow(false)
    val isCheckingUpdate: StateFlow<Boolean> = _isCheckingUpdate.asStateFlow()

    private val _updateStatusText = MutableStateFlow("")
    val updateStatusText: StateFlow<String> = _updateStatusText.asStateFlow()

    init {
        _statusMessage.value = Localization.t(_settings.value.language, "StatusReady")
        refreshLocalHistory()
    }

    fun ensureInitialDeviceMode(smallestWidthDp: Int, widthDp: Int, heightDp: Int) {
        val s = _settings.value
        if (!s.deviceModeInitialized) {
            val detected = DeviceScreenMode.detectDefaultMode(smallestWidthDp, widthDp, heightDp)
            val defaultRes = if (detected == DeviceScreenMode.FOLD_HORIZONTAL) {
                DownloadResolutionMode.ONLY_4K
            } else {
                DownloadResolutionMode.BOTH
            }
            saveSettings(
                s.copy(
                    deviceMode = detected,
                    deviceModeInitialized = true,
                    downloadMode = defaultRes
                )
            )
        }
    }

    fun consumeToast() {
        _toastEvent.value = null
    }

    private fun saveSettings(updated: AppSettings) {
        val clean = updated.normalized()
        _settings.value = clean
        settingsStore.save(clean)
    }

    fun updateDeviceMode(mode: DeviceScreenMode) {
        saveSettings(_settings.value.copy(deviceMode = mode, deviceModeInitialized = true))
    }

    fun updateLanguage(langCode: String) {
        if (_settings.value.language == langCode) return
        saveSettings(_settings.value.copy(language = langCode))
        _statusMessage.value = Localization.t(langCode, "StatusReady")

        val hero = _currentHero.value
        if (hero != null && hero.urlBase.isNotBlank()) {
            viewModelScope.launch {
                val localized = withContext(Dispatchers.IO) {
                    bingApi.localizeCaptions(listOf(hero), langCode).firstOrNull()
                }
                if (localized != null) {
                    withContext(Dispatchers.IO) { historyStore.upsert(localized) }
                    _currentHero.value = localized
                    refreshLocalHistory()
                }
            }
        }
    }

    fun updateTheme(theme: AppThemeMode) {
        saveSettings(_settings.value.copy(theme = theme))
    }

    fun updateRegion(region: String) {
        saveSettings(_settings.value.copy(region = region))
    }

    fun updateDownloadResolution(resMode: DownloadResolutionMode) {
        saveSettings(_settings.value.copy(downloadMode = resMode))
    }

    fun updateAutoCleanup(enabled: Boolean, days: Int) {
        saveSettings(
            _settings.value.copy(
                autoCleanupEnabled = enabled,
                retentionDays = days.coerceIn(1, 3650)
            )
        )
    }

    fun refreshLocalHistory() {
        viewModelScope.launch {
            val items = withContext(Dispatchers.IO) {
                historyStore.availableHistory()
            }
            _historyItems.value = items
            if (_currentHero.value == null && items.isNotEmpty()) {
                val home = _settings.value.currentHomeWallpaperPath
                val active = items.firstOrNull {
                    home.isNotBlank() && (it.localPathPortrait == home || it.localPath4K == home || it.localPath1080P == home)
                }
                _currentHero.value = active ?: items.first()
            } else if (_currentHero.value != null) {
                val refreshed = items.firstOrNull { it.id == _currentHero.value?.id || (it.date == _currentHero.value?.date && it.region == _currentHero.value?.region) }
                if (refreshed != null) {
                    _currentHero.value = refreshed
                }
            }
        }
    }

    fun fetchTodayWallpaper() {
        if (_isBusy.value) return
        _isBusy.value = true
        val active = _settings.value
        val lang = active.language
        _statusMessage.value = Localization.f(lang, "StatusFetchingFmt", active.region)

        viewModelScope.launch {
            try {
                val meta = withContext(Dispatchers.IO) {
                    bingApi.fetchTodayMetadata(active.region, lang)
                }
                val title = meta.displayTitle(lang, Localization.t(lang, "DefaultWallpaperTitle"))
                _statusMessage.value = Localization.f(lang, "StatusDownloadingFmt", title)

                val saved = withContext(Dispatchers.IO) {
                    val dl = downloader.downloadForSettings(meta, active)
                    historyStore.upsert(dl)
                    if (active.autoCleanupEnabled) {
                        CleanupService.runCleanup(getApplication(), active)
                    }
                    dl
                }

                _currentHero.value = saved
                refreshLocalHistory()
                val doneMsg = Localization.f(lang, "StatusDownloadedFmt", title)
                _statusMessage.value = doneMsg
                _toastEvent.value = doneMsg
            } catch (e: Throwable) {
                val err = e.message ?: "Network error"
                val failMsg = Localization.f(lang, "StatusFailedFmt", err)
                _statusMessage.value = failMsg
                _toastEvent.value = failMsg
            } finally {
                _isBusy.value = false
            }
        }
    }

    fun downloadPastWallpapers(days: Int) {
        if (_isBusy.value) return
        _isBusy.value = true
        val active = _settings.value
        val lang = active.language

        viewModelScope.launch {
            try {
                val list = withContext(Dispatchers.IO) {
                    bingApi.fetchRecentMetadataList(
                        region = active.region,
                        count = days,
                        includeToday = false,
                        uiLanguage = lang
                    )
                }
                var imported = 0
                val total = list.size
                for ((idx, item) in list.withIndex()) {
                    val prog = Localization.f(lang, "DownloadingPastFmt", idx + 1, total)
                    _pastProgressLabel.value = prog
                    _statusMessage.value = prog
                    withContext(Dispatchers.IO) {
                        val saved = downloader.downloadForSettings(item, active)
                        historyStore.upsert(saved)
                    }
                    imported += 1
                }
                refreshLocalHistory()
                val done = Localization.f(lang, "DownloadPastDoneFmt", imported)
                _statusMessage.value = done
                _toastEvent.value = done
            } catch (e: Throwable) {
                val failMsg = Localization.f(lang, "StatusFailedFmt", e.message ?: "Error")
                _statusMessage.value = failMsg
                _toastEvent.value = failMsg
            } finally {
                _pastProgressLabel.value = null
                _isBusy.value = false
            }
        }
    }

    fun applyWallpaper(
        item: WallpaperMetadata,
        target: WallpaperApplyTarget,
        preferredVariant: WallpaperOrientationVariant?,
        isWideScreenNow: Boolean
    ) {
        if (_isBusy.value) return
        val active = _settings.value
        val lang = active.language

        val resolvedPath = if (preferredVariant != null) {
            item.pathForVariant(preferredVariant)
        } else {
            item.preferredPathForMode(active.deviceMode, isWideScreenNow)
        }

        if (resolvedPath.isNullOrBlank()) return
        _isBusy.value = true

        viewModelScope.launch {
            try {
                withContext(Dispatchers.IO) {
                    AndroidWallpaperApplier.applyWallpaper(
                        context = getApplication(),
                        imagePath = resolvedPath,
                        target = target,
                        deviceMode = active.deviceMode
                    )
                }

                val updatedSettings = when (target) {
                    WallpaperApplyTarget.HOME_ONLY -> active.copy(currentHomeWallpaperPath = resolvedPath)
                    WallpaperApplyTarget.LOCK_ONLY -> active.copy(currentLockWallpaperPath = resolvedPath)
                    WallpaperApplyTarget.HOME_AND_LOCK -> active.copy(
                        currentHomeWallpaperPath = resolvedPath,
                        currentLockWallpaperPath = resolvedPath
                    )
                }
                saveSettings(updatedSettings)
                _currentHero.value = item

                val title = item.displayTitle(lang, Localization.t(lang, "DefaultWallpaperTitle"))
                val statusKey = when (target) {
                    WallpaperApplyTarget.HOME_ONLY -> "StatusAppliedHomeFmt"
                    WallpaperApplyTarget.LOCK_ONLY -> "StatusAppliedLockFmt"
                    WallpaperApplyTarget.HOME_AND_LOCK -> "StatusAppliedBothFmt"
                }
                val msg = Localization.f(lang, statusKey, title)
                _statusMessage.value = msg
                _toastEvent.value = msg
            } catch (e: Throwable) {
                val failMsg = Localization.f(lang, "StatusFailedFmt", e.message ?: "Wallpaper error")
                _statusMessage.value = failMsg
                _toastEvent.value = failMsg
            } finally {
                _isBusy.value = false
            }
        }
    }

    fun runManualCleanup(days: Int) {
        val lang = _settings.value.language
        val updated = _settings.value.copy(retentionDays = days.coerceIn(1, 3650))
        saveSettings(updated)

        viewModelScope.launch {
            val res = withContext(Dispatchers.IO) {
                CleanupService.runCleanup(getApplication(), updated.copy(autoCleanupEnabled = true))
            }
            refreshLocalHistory()
            val mb = res.freedBytes.toDouble() / (1024.0 * 1024.0)
            val msg = if (res.deletedCount > 0) {
                Localization.f(lang, "CleanupDoneFmt", res.deletedCount, updated.retentionDays, mb)
            } else {
                Localization.f(lang, "CleanupNoneFmt", updated.retentionDays)
            }
            _toastEvent.value = msg
            _statusMessage.value = msg
        }
    }

    fun checkUpdates() {
        if (_isCheckingUpdate.value) return
        val lang = _settings.value.language
        _isCheckingUpdate.value = true
        _updateStatusText.value = Localization.t(lang, "CheckingUpdate")

        viewModelScope.launch {
            try {
                val info = withContext(Dispatchers.IO) { UpdateChecker.checkLatest() }
                _updateStatusText.value = if (info.hasUpdate) {
                    Localization.f(lang, "UpdateFoundFmt", info.latestTag)
                } else {
                    Localization.f(lang, "UpdateUpToDateFmt", AppInfo.VERSION)
                }
            } catch (e: Throwable) {
                _updateStatusText.value = Localization.f(lang, "UpdateErrorFmt", e.message ?: "Error")
            } finally {
                _isCheckingUpdate.value = false
            }
        }
    }
}
