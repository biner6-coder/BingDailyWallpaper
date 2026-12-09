import AppKit
import Combine
import Foundation

@MainActor
final class WallpaperViewModel: ObservableObject {
    @Published var settings: AppSettings
    @Published var currentHero: WallpaperMetadata?
    @Published var historyItems: [WallpaperMetadata] = []
    @Published var isBusy: Bool = false
    @Published var statusText: String = ""
    @Published var pastDownloadButtonLabel: String? = nil

    private let bingApi = BingApiService()
    private var schedulerTimer: Timer?
    private var startupTask: Task<Void, Never>?
    private var nextAutoRetryDate: Date = .distantPast
    private var lastStatusKey: String = "StatusReady"
    private var lastStatusArgs: [String] = []
    private var wakeObserver: NSObjectProtocol?

    var loc: LocalizationManager { LocalizationManager.shared }

    init() {
        var loaded = SettingsStore.shared.load()
        FolderAccessManager.shared.activateSavedBookmarks(settings: &loaded)
        self.settings = loaded

        LocalizationManager.shared.apply(language: loaded.language)
        Self.applyAppAppearance(theme: loaded.theme)
        LaunchAtLoginService.sync(enabled: loaded.autoStartAtLogin)

        self.statusText = LocalizationManager.shared.t("StatusReady")
        refreshHistoryAndHero()
        armStartupDelayTimer()
        startDailyScheduler()
        observeSystemWake()
    }

    static func applyAppAppearance(theme: AppThemeMode) {
        NSApp?.appearance = NSAppearance(named: theme == .dark ? .darkAqua : .aqua)
    }

    func switchLanguage(_ code: String) {
        guard settings.language != code else { return }
        settings.language = code
        SettingsStore.shared.save(settings)
        LocalizationManager.shared.apply(language: code)
        reEmitLocalizedStatus()

        if let hero = currentHero {
            Task {
                let localized = await bingApi.localizeCaptions(items: [hero], uiLanguage: code)
                if let updated = localized.first {
                    HistoryStore.shared.upsert(updated)
                    self.currentHero = updated
                    if self.lastStatusKey == "StatusUpdatedFmt", self.lastStatusArgs.count >= 2 {
                        let title = updated.displayTitle(language: code, fallbackLabel: loc.t("DefaultWallpaperTitle"))
                        self.setStatus("StatusUpdatedFmt", [title, self.lastStatusArgs[1]])
                    }
                    self.refreshHistoryAndHero()
                }
            }
        }
    }

    func switchTheme(_ mode: AppThemeMode) {
        guard settings.theme != mode else { return }
        settings.theme = mode
        SettingsStore.shared.save(settings)
        Self.applyAppAppearance(theme: mode)
    }

    func updateAllSettings(_ updated: AppSettings) {
        let startupChanged = updated.startupDelayFetchEnabled != settings.startupDelayFetchEnabled ||
                             updated.startupDelayMinutes != settings.startupDelayMinutes

        var copy = updated
        copy.normalize()
        settings = copy
        SettingsStore.shared.save(copy)
        LaunchAtLoginService.sync(enabled: copy.autoStartAtLogin)
        LocalizationManager.shared.apply(language: copy.language)
        Self.applyAppAppearance(theme: copy.theme)

        if startupChanged {
            armStartupDelayTimer()
        }

        nextAutoRetryDate = .distantPast
        refreshHistoryAndHero()
        Task { await checkAndRunScheduledUpdate() }
    }

    func refreshHistoryAndHero() {
        historyItems = HistoryStore.shared.availableHistory(settings: settings)
        if currentHero == nil, let first = historyItems.first {
            if !settings.currentWallpaperPath.isEmpty,
               let active = historyItems.first(where: { $0.localPath4K == settings.currentWallpaperPath || $0.localPath1080P == settings.currentWallpaperPath }) {
                currentHero = active
            } else {
                currentHero = first
            }
        }
    }

    func triggerUpdateNow(isManual: Bool, markScheduled: Bool = false) async {
        guard !isBusy else { return }
        isBusy = true
        defer { isBusy = false }

        let activeSettings = settings
        setStatus("StatusFetchingFmt", [activeSettings.region])

        do {
            let fetched = try await bingApi.fetchTodayMetadata(region: activeSettings.region, uiLanguage: activeSettings.language)
            let displayName = fetched.displayTitle(language: activeSettings.language, fallbackLabel: loc.t("DefaultWallpaperTitle"))
            setStatus("StatusDownloadingFmt", [displayName])

            let downloaded = try await bingApi.downloadWallpapers(for: fetched, settings: activeSettings)
            guard let targetPath = downloaded.preferredLocalPath else {
                throw NSError(domain: "BingDailyWallpaper", code: 500, userInfo: [NSLocalizedDescriptionKey: "Downloaded image file not found."])
            }

            try MacDesktopWallpaperService.setDesktopWallpaper(at: targetPath)

            let now = Date()
            let dayFmt = DateFormatter()
            dayFmt.locale = Locale(identifier: "en_US_POSIX")
            dayFmt.dateFormat = "yyyy-MM-dd"
            let todayStr = dayFmt.string(from: now)

            settings.currentWallpaperPath = targetPath
            settings.lastAutoUpdateDate = todayStr
            if markScheduled || Self.hasReachedScheduleTime(settings: settings, now: now) {
                settings.lastScheduledTriggerKey = Self.buildScheduleKey(settings: settings, today: todayStr)
            }
            SettingsStore.shared.save(settings)
            HistoryStore.shared.upsert(downloaded)

            if settings.autoCleanupEnabled {
                _ = CleanupService.runCleanup(settings: settings)
            }

            currentHero = downloaded
            refreshHistoryAndHero()

            let badge = (downloaded.has4KFile && targetPath == downloaded.localPath4K) ? "4K UHD" : "1080P"
            setStatus("StatusUpdatedFmt", [displayName, badge])
        } catch {
            AppLogger.error("Update failed: \(error.localizedDescription)")
            setStatus("StatusFailedFmt", [error.localizedDescription])
            nextAutoRetryDate = Date().addingTimeInterval(60)
            if isManual {
                showAlert(title: AppInfo.appName, message: error.localizedDescription)
            }
        }
    }

    func downloadPastWallpapers(days: Int, overrideSettings: AppSettings) async {
        guard !isBusy else { return }
        isBusy = true
        defer {
            isBusy = false
            pastDownloadButtonLabel = nil
        }

        do {
            let list = try await bingApi.fetchRecentMetadataList(
                region: overrideSettings.region,
                count: days,
                includeToday: false,
                uiLanguage: overrideSettings.language
            )
            let total = list.count
            var imported = 0
            for (idx, item) in list.enumerated() {
                let progressStr = loc.f("DownloadingPastFmt", idx + 1, total)
                pastDownloadButtonLabel = progressStr
                statusText = progressStr

                let saved = try await bingApi.downloadWallpapers(for: item, settings: overrideSettings)
                HistoryStore.shared.upsert(saved)
                imported += 1
            }

            refreshHistoryAndHero()
            let doneMsg = loc.f("DownloadPastDoneFmt", imported)
            statusText = doneMsg
            showAlert(title: AppInfo.appName, message: doneMsg)
        } catch {
            showAlert(title: AppInfo.appName, message: error.localizedDescription)
        }
    }

    func applyHistoryWallpaper(_ item: WallpaperMetadata) {
        guard let target = item.preferredLocalPath else { return }
        do {
            try MacDesktopWallpaperService.setDesktopWallpaper(at: target)
            settings.currentWallpaperPath = target
            SettingsStore.shared.save(settings)
            currentHero = item
            refreshHistoryAndHero()
            let title = item.displayTitle(language: settings.language, fallbackLabel: loc.t("DefaultWallpaperTitle"))
            setStatus("StatusSwitchedFmt", [title])
        } catch {
            showAlert(title: AppInfo.appName, message: error.localizedDescription)
        }
    }

    func openFolder(_ path: String) {
        guard !path.isEmpty else { return }
        let url = URL(fileURLWithPath: path, isDirectory: true)
        try? FileManager.default.createDirectory(at: url, withIntermediateDirectories: true)
        NSWorkspace.shared.open(url)
    }

    func revealInFinder(_ item: WallpaperMetadata) {
        guard let path = item.preferredLocalPath else { return }
        let url = URL(fileURLWithPath: path)
        NSWorkspace.shared.activateFileViewerSelecting([url])
    }

    private func armStartupDelayTimer() {
        startupTask?.cancel()
        startupTask = nil
        guard settings.startupDelayFetchEnabled else { return }

        let minutes = min(max(settings.startupDelayMinutes, 1), 1440)
        startupTask = Task { [weak self] in
            try? await Task.sleep(nanoseconds: UInt64(minutes) * 60 * 1_000_000_000)
            guard !Task.isCancelled, let self = self, self.settings.startupDelayFetchEnabled else { return }
            await self.triggerUpdateNow(isManual: false, markScheduled: false)
        }
    }

    private func startDailyScheduler() {
        schedulerTimer?.invalidate()
        schedulerTimer = Timer.scheduledTimer(withTimeInterval: 20, repeats: true) { [weak self] _ in
            guard let self = self else { return }
            Task { @MainActor in
                await self.checkAndRunScheduledUpdate()
            }
        }
    }

    private func observeSystemWake() {
        wakeObserver = NSWorkspace.shared.notificationCenter.addObserver(
            forName: NSWorkspace.didWakeNotification,
            object: nil,
            queue: .main
        ) { [weak self] _ in
            guard let self = self else { return }
            Task { @MainActor in
                self.nextAutoRetryDate = .distantPast
                try? await Task.sleep(nanoseconds: 4 * 1_000_000_000)
                await self.checkAndRunScheduledUpdate()
            }
        }
    }

    func checkAndRunScheduledUpdate() async {
        guard settings.dailyScheduleEnabled else { return }
        let now = Date()
        guard now >= nextAutoRetryDate else { return }
        guard Self.hasReachedScheduleTime(settings: settings, now: now) else { return }

        let dayFmt = DateFormatter()
        dayFmt.locale = Locale(identifier: "en_US_POSIX")
        dayFmt.dateFormat = "yyyy-MM-dd"
        let todayStr = dayFmt.string(from: now)
        let expectedKey = Self.buildScheduleKey(settings: settings, today: todayStr)

        if settings.lastScheduledTriggerKey != expectedKey {
            await triggerUpdateNow(isManual: false, markScheduled: true)
        }
    }

    private static func hasReachedScheduleTime(settings: AppSettings, now: Date) -> Bool {
        let comps = Calendar.current.dateComponents([.hour, .minute], from: now)
        let nowMinutes = (comps.hour ?? 0) * 60 + (comps.minute ?? 0)
        let targetMinutes = settings.updateHour * 60 + settings.updateMinute
        return nowMinutes >= targetMinutes
    }

    private static func buildScheduleKey(settings: AppSettings, today: String) -> String {
        "\(today)_\(settings.formattedScheduleTime)_\(settings.region)"
    }

    private func setStatus(_ key: String, _ args: [String] = []) {
        lastStatusKey = key
        lastStatusArgs = args
        reEmitLocalizedStatus()
    }

    private func reEmitLocalizedStatus() {
        switch lastStatusArgs.count {
        case 0:
            statusText = loc.t(lastStatusKey)
        case 1:
            statusText = loc.f(lastStatusKey, lastStatusArgs[0])
        case 2:
            statusText = loc.f(lastStatusKey, lastStatusArgs[0], lastStatusArgs[1])
        default:
            statusText = loc.t(lastStatusKey)
        }
    }

    func showAlert(title: String, message: String) {
        let alert = NSAlert()
        alert.messageText = title
        alert.informativeText = message
        alert.alertStyle = .informational
        alert.runModal()
    }
}
