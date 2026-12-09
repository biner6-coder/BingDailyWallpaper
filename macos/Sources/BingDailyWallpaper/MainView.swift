import AppKit
import SwiftUI

enum MainTab: String, CaseIterable {
    case today
    case history
    case settings
}

struct ThemePalette {
    let isDark: Bool

    var appBg: Color { isDark ? Color(red: 0.059, green: 0.090, blue: 0.165) : Color(red: 0.957, green: 0.969, blue: 0.976) }
    var sidebarBg: Color { isDark ? Color(red: 0.082, green: 0.122, blue: 0.196) : Color.white }
    var cardBg: Color { isDark ? Color(red: 0.118, green: 0.161, blue: 0.231) : Color.white }
    var subtleCardBg: Color { isDark ? Color(red: 0.086, green: 0.125, blue: 0.200) : Color(red: 0.973, green: 0.980, blue: 0.988) }
    var cardBorder: Color { isDark ? Color(red: 0.200, green: 0.255, blue: 0.333) : Color(red: 0.890, green: 0.910, blue: 0.933) }
    var primary: Color { isDark ? Color(red: 0.063, green: 0.725, blue: 0.506) : Color(red: 0.051, green: 0.624, blue: 0.431) }
    var primaryLight: Color { isDark ? Color(red: 0.075, green: 0.231, blue: 0.204) : Color(red: 0.925, green: 0.992, blue: 0.961) }
    var primaryText: Color { isDark ? Color(red: 0.204, green: 0.827, blue: 0.600) : Color(red: 0.024, green: 0.373, blue: 0.275) }
    var textPrimary: Color { isDark ? Color(red: 0.973, green: 0.980, blue: 0.988) : Color(red: 0.067, green: 0.094, blue: 0.153) }
    var textSecondary: Color { isDark ? Color(red: 0.796, green: 0.835, blue: 0.882) : Color(red: 0.216, green: 0.255, blue: 0.318) }
    var textMuted: Color { isDark ? Color(red: 0.580, green: 0.639, blue: 0.722) : Color(red: 0.420, green: 0.447, blue: 0.502) }
}

struct MainView: View {
    @ObservedObject var vm: WallpaperViewModel
    @ObservedObject var loc = LocalizationManager.shared
    let onQuit: () -> Void

    @State private var selectedTab: MainTab = .today

    // Draft form state for Settings
    @State private var draftMode: DownloadResolutionMode = .both
    @State private var draftFolder1080: String = ""
    @State private var draftFolder4K: String = ""
    @State private var draftBookmark1080: Data? = nil
    @State private var draftBookmark4K: Data? = nil
    @State private var draftRegion: String = "zh-CN"
    @State private var draftStartupEnabled: Bool = true
    @State private var draftStartupMinutes: String = "1"
    @State private var draftScheduleEnabled: Bool = true
    @State private var draftScheduleHour: String = "08"
    @State private var draftScheduleMinute: String = "00"
    @State private var draftCleanupEnabled: Bool = true
    @State private var draftRetentionDays: String = "30"
    @State private var draftAutoStart: Bool = true
    @State private var draftMinToMenuBar: Bool = true
    @State private var pastDaysSelection: Int = 7
    @State private var saveHintText: String = ""
    @State private var updateCheckStatus: String = ""
    @State private var isCheckingUpdate: Bool = false

    private var palette: ThemePalette {
        ThemePalette(isDark: vm.settings.theme == .dark)
    }

    var body: some View {
        HStack(spacing: 0) {
            sidebarView
                .frame(width: 248)

            Divider()

            ZStack {
                palette.appBg.ignoresSafeArea()

                switch selectedTab {
                case .today:
                    todayPageView
                case .history:
                    historyPageView
                case .settings:
                    settingsPageView
                }
            }
        }
        .frame(minWidth: 940, minHeight: 640)
        .preferredColorScheme(vm.settings.theme == .dark ? .dark : .light)
        .onAppear {
            loadDraftFromSettings()
        }
    }

    // MARK: - Sidebar

    private var sidebarView: some View {
        VStack(alignment: .leading, spacing: 0) {
            HStack(spacing: 11) {
                brandLogoImage
                    .resizable()
                    .interpolation(.high)
                    .frame(width: 38, height: 38)

                VStack(alignment: .leading, spacing: 2) {
                    Text("BingDailyWallpaper")
                        .font(.system(size: 15.5, weight: .bold))
                        .foregroundColor(palette.textPrimary)
                    Text(loc.t("BrandSubtitle"))
                        .font(.system(size: 11.5))
                        .foregroundColor(palette.textMuted)
                        .lineLimit(1)
                }
            }
            .padding(.horizontal, 4)
            .padding(.bottom, 22)

            VStack(spacing: 5) {
                sidebarNavButton(tab: .today, title: loc.t("NavToday"))
                sidebarNavButton(tab: .history, title: loc.t("NavHistory"))
                sidebarNavButton(tab: .settings, title: loc.t("NavSettings"))
            }

            Spacer()

            VStack(alignment: .leading, spacing: 5) {
                Text(scheduleSummaryString)
                    .font(.system(size: 12, weight: .semibold))
                    .foregroundColor(palette.primaryText)
                Text(vm.statusText)
                    .font(.system(size: 11.5))
                    .foregroundColor(palette.textMuted)
                    .lineLimit(3)
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            .padding(11)
            .background(palette.subtleCardBg)
            .overlay(RoundedRectangle(cornerRadius: 10).stroke(palette.cardBorder, lineWidth: 1))
            .cornerRadius(10)
            .padding(.bottom, 10)

            Button(action: onQuit) {
                Text(loc.t("BtnExitApp"))
                    .font(.system(size: 12.5, weight: .medium))
                    .foregroundColor(palette.textPrimary)
                    .frame(maxWidth: .infinity)
                    .padding(.vertical, 7)
                    .background(palette.subtleCardBg)
                    .overlay(RoundedRectangle(cornerRadius: 7).stroke(palette.cardBorder, lineWidth: 1))
                    .cornerRadius(7)
            }
            .buttonStyle(.plain)
        }
        .padding(16)
        .background(palette.sidebarBg)
    }

    private func sidebarNavButton(tab: MainTab, title: String) -> some View {
        let active = selectedTab == tab
        return Button {
            selectedTab = tab
            if tab == .history {
                vm.refreshHistoryAndHero()
            } else if tab == .settings {
                loadDraftFromSettings()
            }
        } label: {
            HStack(spacing: 10) {
                RoundedRectangle(cornerRadius: 2)
                    .fill(active ? palette.primary : Color.clear)
                    .frame(width: 4, height: 18)
                Text(title)
                    .font(.system(size: 14, weight: active ? .semibold : .regular))
                    .foregroundColor(active ? palette.primaryText : palette.textSecondary)
                Spacer()
            }
            .padding(.horizontal, 12)
            .padding(.vertical, 10)
            .background(active ? palette.primaryLight : Color.clear)
            .cornerRadius(8)
        }
        .buttonStyle(.plain)
    }

    private var scheduleSummaryString: String {
        if vm.settings.dailyScheduleEnabled {
            return loc.f("SidebarScheduleFmt", vm.settings.formattedScheduleTime, vm.settings.region)
        }
        return loc.f("SidebarScheduleOffFmt", vm.settings.region)
    }

    private var brandLogoImage: Image {
        if let url = Bundle.main.url(forResource: "logo", withExtension: "png"),
           let nsImg = NSImage(contentsOf: url) {
            return Image(nsImage: nsImg)
        }
        return Image(systemName: "photo.on.rectangle.angled")
    }

    // MARK: - Page 1: Today's Wallpaper

    private var todayPageView: some View {
        VStack(alignment: .leading, spacing: 15) {
            HStack {
                VStack(alignment: .leading, spacing: 3) {
                    Text(loc.t("TodayHeader"))
                        .font(.system(size: 21, weight: .bold))
                        .foregroundColor(palette.textPrimary)
                    Text(loc.t("TodaySubHeader"))
                        .font(.system(size: 12.5))
                        .foregroundColor(palette.textMuted)
                }
                Spacer()
                primaryButton(
                    title: vm.isBusy ? loc.t("BtnUpdating") : loc.t("BtnUpdateNow"),
                    disabled: vm.isBusy
                ) {
                    Task { await vm.triggerUpdateNow(isManual: true) }
                }
            }

            // Hero Preview
            ZStack(alignment: .topLeading) {
                RoundedRectangle(cornerRadius: 12)
                    .fill(Color(red: 0.043, green: 0.075, blue: 0.141))

                if let hero = vm.currentHero,
                   let path = hero.preferredLocalPath,
                   let nsImg = NSImage(contentsOfFile: path) {
                    GeometryReader { geo in
                        Image(nsImage: nsImg)
                            .resizable()
                            .scaledToFill()
                            .frame(width: geo.size.width, height: geo.size.height)
                            .clipped()
                    }
                } else {
                    VStack(spacing: 6) {
                        Text(loc.t("PreviewEmptyLine1"))
                            .font(.system(size: 14))
                            .foregroundColor(.white.opacity(0.85))
                        Text(loc.t("PreviewEmptyLine2"))
                            .font(.system(size: 12))
                            .foregroundColor(.white.opacity(0.6))
                    }
                    .frame(maxWidth: .infinity, maxHeight: .infinity)
                }

                // Floating badges
                HStack(spacing: 8) {
                    pillBadge(text: vm.currentHero?.date ?? "--", bg: Color.black.opacity(0.72), fg: .white)
                    pillBadge(
                        text: vm.currentHero?.resolutionBadge(onlineLabel: loc.t("BadgeOnline")) ?? "4K UHD",
                        bg: Color(red: 0.02, green: 0.59, blue: 0.41).opacity(0.88),
                        fg: .white
                    )
                    pillBadge(text: vm.currentHero?.region ?? vm.settings.region, bg: Color.black.opacity(0.65), fg: .white.opacity(0.9))
                }
                .padding(14)
            }
            .clipShape(RoundedRectangle(cornerRadius: 12))
            .overlay(RoundedRectangle(cornerRadius: 12).stroke(palette.cardBorder, lineWidth: 1))

            // Story & Folder Actions Card
            VStack(alignment: .leading, spacing: 12) {
                VStack(alignment: .leading, spacing: 5) {
                    Text(heroDisplayTitle)
                        .font(.system(size: 16, weight: .bold))
                        .foregroundColor(palette.textPrimary)
                        .lineLimit(1)
                    Text(heroDisplayDescription)
                        .font(.system(size: 12.5))
                        .foregroundColor(palette.textSecondary)
                        .lineLimit(2)
                }

                HStack(spacing: 10) {
                    secondaryButton(title: loc.t("BtnOpen1080")) {
                        vm.openFolder(vm.settings.folder1080P)
                    }
                    secondaryButton(title: loc.t("BtnOpen4K")) {
                        vm.openFolder(vm.settings.folder4K)
                    }
                    if let link = vm.currentHero?.copyrightLink, !link.isEmpty, let url = URL(string: link) {
                        secondaryButton(title: loc.t("BtnViewCopyright")) {
                            NSWorkspace.shared.open(url)
                        }
                    }
                }
            }
            .padding(16)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(palette.cardBg)
            .overlay(RoundedRectangle(cornerRadius: 12).stroke(palette.cardBorder, lineWidth: 1))
            .cornerRadius(12)
        }
        .padding(24)
    }

    private var heroDisplayTitle: String {
        guard let hero = vm.currentHero else { return loc.t("TodayDefaultTitle") }
        return hero.displayTitle(language: loc.currentLanguage, fallbackLabel: loc.t("DefaultWallpaperTitle"))
    }

    private var heroDisplayDescription: String {
        guard let hero = vm.currentHero else { return loc.t("TodayDefaultDesc") }
        let copy = hero.displayCopyright(language: loc.currentLanguage)
        return copy.isEmpty ? (hero.preferredLocalPath ?? "") : copy
    }

    // MARK: - Page 2: Local History Gallery

    private var historyPageView: some View {
        VStack(alignment: .leading, spacing: 16) {
            HStack {
                VStack(alignment: .leading, spacing: 3) {
                    Text(loc.t("HistoryHeader"))
                        .font(.system(size: 21, weight: .bold))
                        .foregroundColor(palette.textPrimary)
                    Text(loc.f("HistorySummaryFmt", vm.historyItems.count))
                        .font(.system(size: 12.5))
                        .foregroundColor(palette.textMuted)
                }
                Spacer()
                secondaryButton(title: loc.t("BtnRefreshList")) {
                    vm.refreshHistoryAndHero()
                }
            }

            if vm.historyItems.isEmpty {
                VStack(spacing: 6) {
                    Text(loc.t("HistoryEmptyTitle"))
                        .font(.system(size: 15, weight: .semibold))
                        .foregroundColor(palette.textSecondary)
                    Text(loc.t("HistoryEmptyDesc"))
                        .font(.system(size: 12.5))
                        .foregroundColor(palette.textMuted)
                }
                .frame(maxWidth: .infinity, maxHeight: .infinity)
                .background(palette.cardBg)
                .overlay(RoundedRectangle(cornerRadius: 12).stroke(palette.cardBorder, lineWidth: 1))
                .cornerRadius(12)
            } else {
                ScrollView {
                    LazyVStack(spacing: 12) {
                        ForEach(vm.historyItems) { item in
                            historyCard(item)
                        }
                    }
                    .padding(.trailing, 4)
                }
            }
        }
        .padding(24)
    }

    private func historyCard(_ item: WallpaperMetadata) -> some View {
        let isCurrent = !vm.settings.currentWallpaperPath.isEmpty &&
            (item.localPath4K == vm.settings.currentWallpaperPath || item.localPath1080P == vm.settings.currentWallpaperPath)
        let thumbPath = item.has1080PFile ? item.localPath1080P : item.preferredLocalPath
        let copy = item.displayCopyright(language: loc.currentLanguage)

        return HStack(spacing: 16) {
            ZStack {
                RoundedRectangle(cornerRadius: 8)
                    .fill(Color(red: 0.06, green: 0.09, blue: 0.16))
                if let p = thumbPath, let nsImg = NSImage(contentsOfFile: p) {
                    Image(nsImage: nsImg)
                        .resizable()
                        .scaledToFill()
                        .frame(width: 210, height: 118)
                        .clipped()
                }
            }
            .frame(width: 210, height: 118)
            .clipShape(RoundedRectangle(cornerRadius: 8))

            VStack(alignment: .leading, spacing: 6) {
                HStack(spacing: 6) {
                    pillBadge(text: item.date, bg: palette.subtleCardBg, fg: palette.textSecondary)
                    pillBadge(text: item.resolutionBadge(onlineLabel: loc.t("BadgeOnline")), bg: palette.primaryLight, fg: palette.primaryText)
                    pillBadge(text: item.region, bg: Color.blue.opacity(0.14), fg: Color.blue)
                    if isCurrent {
                        pillBadge(text: loc.t("BadgeCurrent"), bg: palette.primary, fg: .white)
                    }
                }
                Text(item.displayTitle(language: loc.currentLanguage, fallbackLabel: loc.t("DefaultWallpaperTitle")))
                    .font(.system(size: 15, weight: .bold))
                    .foregroundColor(palette.textPrimary)
                    .lineLimit(1)
                Text(copy.isEmpty ? loc.t("LocalSavedCaption") : copy)
                    .font(.system(size: 12))
                    .foregroundColor(palette.textMuted)
                    .lineLimit(2)
            }

            Spacer()

            VStack(spacing: 8) {
                primaryButton(title: loc.t("BtnSetDesktop"), compact: true) {
                    vm.applyHistoryWallpaper(item)
                }
                secondaryButton(title: loc.t("BtnOpenLocation"), compact: true) {
                    vm.revealInFinder(item)
                }
            }
            .frame(width: 132)
        }
        .padding(13)
        .background(palette.cardBg)
        .overlay(RoundedRectangle(cornerRadius: 11).stroke(palette.cardBorder, lineWidth: 1))
        .cornerRadius(11)
    }

    // MARK: - Page 3: Settings (5 Reorganized Sections)

    private var settingsPageView: some View {
        VStack(alignment: .leading, spacing: 12) {
            VStack(alignment: .leading, spacing: 3) {
                Text(loc.t("SettingsHeader"))
                    .font(.system(size: 21, weight: .bold))
                    .foregroundColor(palette.textPrimary)
                Text(loc.t("SettingsSubHeader"))
                    .font(.system(size: 12.5))
                    .foregroundColor(palette.textMuted)
            }

            ScrollView {
                VStack(alignment: .leading, spacing: 14) {
                    section1GeneralCard
                    section2ScheduleCard
                    section3DownloadCard
                    section4CleanupCard
                    section5AboutCard
                }
                .padding(.trailing, 4)
            }

            // Sticky Save Footer
            HStack {
                Text(saveHintText.isEmpty ? loc.t("SaveHintDefault") : saveHintText)
                    .font(.system(size: 12.5))
                    .foregroundColor(palette.textMuted)
                Spacer()
                primaryButton(title: loc.t("BtnSaveSettings")) {
                    saveSettingsAction()
                }
            }
            .padding(.horizontal, 16)
            .padding(.vertical, 11)
            .background(palette.cardBg)
            .overlay(RoundedRectangle(cornerRadius: 10).stroke(palette.cardBorder, lineWidth: 1))
            .cornerRadius(10)
        }
        .padding(24)
    }

    private var section1GeneralCard: some View {
        settingsCard(title: loc.t("SecGeneralTitle"), subtitle: loc.t("SecGeneralDesc")) {
            HStack(alignment: .top, spacing: 30) {
                VStack(alignment: .leading, spacing: 6) {
                    Text(loc.t("LabelLanguage"))
                        .font(.system(size: 13, weight: .semibold))
                        .foregroundColor(palette.textSecondary)
                    Picker("", selection: Binding(
                        get: { vm.settings.language },
                        set: { vm.switchLanguage($0) }
                    )) {
                        ForEach(LanguageOption.supported) { opt in
                            Text(opt.nativeName).tag(opt.code)
                        }
                    }
                    .labelsHidden()
                    .frame(width: 220)
                }

                VStack(alignment: .leading, spacing: 6) {
                    Text(loc.t("LabelTheme"))
                        .font(.system(size: 13, weight: .semibold))
                        .foregroundColor(palette.textSecondary)
                    Picker("", selection: Binding(
                        get: { vm.settings.theme },
                        set: { vm.switchTheme($0) }
                    )) {
                        Text(loc.t("ThemeLight")).tag(AppThemeMode.light)
                        Text(loc.t("ThemeDark")).tag(AppThemeMode.dark)
                    }
                    .pickerStyle(.segmented)
                    .labelsHidden()
                    .frame(width: 260)
                }
            }
            .padding(.bottom, 8)

            VStack(alignment: .leading, spacing: 8) {
                Toggle(loc.t("ChkAutoStart"), isOn: $draftAutoStart)
                Toggle(loc.t("ChkMinToTray"), isOn: $draftMinToMenuBar)
            }
            .padding(11)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(palette.subtleCardBg)
            .overlay(RoundedRectangle(cornerRadius: 8).stroke(palette.cardBorder, lineWidth: 1))
            .cornerRadius(8)
        }
    }

    private var section2ScheduleCard: some View {
        settingsCard(title: loc.t("SecScheduleTitle"), subtitle: loc.t("SecScheduleDesc")) {
            HStack(spacing: 10) {
                Text(loc.t("LabelRegion"))
                    .font(.system(size: 13, weight: .semibold))
                    .foregroundColor(palette.textSecondary)
                Picker("", selection: $draftRegion) {
                    ForEach(RegionOption.supported) { reg in
                        Text(reg.displayName(for: loc.currentLanguage)).tag(reg.code)
                    }
                }
                .labelsHidden()
                .frame(width: 260)
            }
            .padding(.bottom, 6)

            // Startup X-minute delay fetch
            HStack(spacing: 8) {
                Toggle(loc.t("ChkStartupDelayPrefix"), isOn: $draftStartupEnabled)
                TextField("1", text: $draftStartupMinutes)
                    .textFieldStyle(.roundedBorder)
                    .frame(width: 58)
                    .multilineTextAlignment(.center)
                    .disabled(!draftStartupEnabled)
                Text(loc.t("ChkStartupDelaySuffix"))
                    .font(.system(size: 13))
                    .foregroundColor(palette.textPrimary)
            }
            .padding(11)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(palette.subtleCardBg)
            .overlay(RoundedRectangle(cornerRadius: 8).stroke(palette.cardBorder, lineWidth: 1))
            .cornerRadius(8)
            .padding(.bottom, 6)

            // Manual Daily Wallpaper Change Time
            VStack(alignment: .leading, spacing: 9) {
                Toggle(loc.t("ChkDailySchedule"), isOn: $draftScheduleEnabled)
                HStack(spacing: 6) {
                    Text(loc.t("LabelScheduleTime"))
                        .font(.system(size: 13))
                        .foregroundColor(palette.textSecondary)
                    TextField("08", text: $draftScheduleHour)
                        .textFieldStyle(.roundedBorder)
                        .frame(width: 52)
                        .multilineTextAlignment(.center)
                        .disabled(!draftScheduleEnabled)
                    Text(":")
                        .font(.system(size: 15, weight: .bold))
                    TextField("00", text: $draftScheduleMinute)
                        .textFieldStyle(.roundedBorder)
                        .frame(width: 52)
                        .multilineTextAlignment(.center)
                        .disabled(!draftScheduleEnabled)
                    Text(loc.t("Label24Hour"))
                        .font(.system(size: 12))
                        .foregroundColor(palette.textMuted)
                }
                .padding(.leading, 20)
            }
            .padding(11)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(palette.subtleCardBg)
            .overlay(RoundedRectangle(cornerRadius: 8).stroke(palette.cardBorder, lineWidth: 1))
            .cornerRadius(8)
        }
    }

    private var section3DownloadCard: some View {
        settingsCard(title: loc.t("SecDownloadTitle"), subtitle: loc.t("SecDownloadDesc")) {
            VStack(alignment: .leading, spacing: 8) {
                Text(loc.t("LabelResMode"))
                    .font(.system(size: 13, weight: .semibold))
                    .foregroundColor(palette.textSecondary)
                Picker("", selection: $draftMode) {
                    Text(loc.t("ModeBoth")).tag(DownloadResolutionMode.both)
                    Text(loc.t("Mode1080")).tag(DownloadResolutionMode.only1080P)
                    Text(loc.t("Mode4K")).tag(DownloadResolutionMode.only4K)
                }
                .pickerStyle(.radioGroup)
                .labelsHidden()
            }
            .padding(.bottom, 6)

            folderRow(label: loc.t("LabelFolder1080"), path: $draftFolder1080) { pickedURL in
                draftFolder1080 = pickedURL.path
                draftBookmark1080 = FolderAccessManager.shared.createBookmark(for: pickedURL)
            }

            folderRow(label: loc.t("LabelFolder4K"), path: $draftFolder4K) { pickedURL in
                draftFolder4K = pickedURL.path
                draftBookmark4K = FolderAccessManager.shared.createBookmark(for: pickedURL)
            }

            HStack(spacing: 10) {
                Text(loc.t("LabelPastWallpapers"))
                    .font(.system(size: 13, weight: .semibold))
                    .foregroundColor(palette.textSecondary)
                Picker("", selection: $pastDaysSelection) {
                    Text(loc.t("PastDays3")).tag(3)
                    Text(loc.t("PastDays7")).tag(7)
                    Text(loc.t("PastDays14")).tag(14)
                }
                .labelsHidden()
                .frame(width: 130)

                primaryButton(
                    title: vm.pastDownloadButtonLabel ?? loc.t("BtnDownloadPast"),
                    compact: true,
                    disabled: vm.isBusy
                ) {
                    guard let validated = buildValidatedSettings() else { return }
                    Task {
                        await vm.downloadPastWallpapers(days: pastDaysSelection, overrideSettings: validated)
                    }
                }
            }
            .padding(11)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(palette.subtleCardBg)
            .overlay(RoundedRectangle(cornerRadius: 8).stroke(palette.cardBorder, lineWidth: 1))
            .cornerRadius(8)
        }
    }

    private var section4CleanupCard: some View {
        settingsCard(title: loc.t("SecCleanupTitle"), subtitle: loc.t("SecCleanupDesc")) {
            Toggle(loc.t("ChkAutoCleanup"), isOn: $draftCleanupEnabled)
                .padding(.bottom, 6)

            HStack(spacing: 8) {
                Text(loc.t("LabelKeepRecent"))
                    .font(.system(size: 13))
                    .foregroundColor(palette.textSecondary)
                TextField("30", text: $draftRetentionDays)
                    .textFieldStyle(.roundedBorder)
                    .frame(width: 70)
                    .multilineTextAlignment(.center)
                    .disabled(!draftCleanupEnabled)
                Text(loc.t("LabelKeepDaysSuffix"))
                    .font(.system(size: 13))
                    .foregroundColor(palette.textSecondary)
                Spacer()
                secondaryButton(title: loc.t("BtnCleanNow"), compact: true, disabled: !draftCleanupEnabled) {
                    runManualCleanup()
                }
            }
        }
    }

    private var section5AboutCard: some View {
        settingsCard(title: loc.t("SecAboutTitle"), subtitle: nil) {
            HStack(spacing: 22) {
                HStack(spacing: 6) {
                    Text(loc.t("LabelCurrentVersion"))
                        .font(.system(size: 13, weight: .semibold))
                        .foregroundColor(palette.textSecondary)
                    Text("\(AppInfo.appName) v\(AppInfo.version) (\(AppInfo.architecture))")
                        .font(.system(size: 13))
                        .foregroundColor(palette.textPrimary)
                }

                HStack(spacing: 6) {
                    Text(loc.t("LabelGitHubRepo"))
                        .font(.system(size: 13, weight: .semibold))
                        .foregroundColor(palette.textSecondary)
                    Button {
                        if let u = URL(string: AppInfo.githubRepoUrl) { NSWorkspace.shared.open(u) }
                    } label: {
                        Text(AppInfo.githubRepoUrl)
                            .font(.system(size: 13))
                            .foregroundColor(palette.primaryText)
                            .underline()
                    }
                    .buttonStyle(.plain)
                }
            }
            .padding(.bottom, 6)

            HStack(spacing: 10) {
                secondaryButton(title: loc.t("BtnOpenGitHub"), compact: true) {
                    if let u = URL(string: AppInfo.githubRepoUrl) { NSWorkspace.shared.open(u) }
                }
                primaryButton(
                    title: isCheckingUpdate ? loc.t("CheckingUpdate") : loc.t("BtnCheckUpdate"),
                    compact: true,
                    disabled: isCheckingUpdate
                ) {
                    checkUpdatesAction()
                }
                if !updateCheckStatus.isEmpty {
                    Text(updateCheckStatus)
                        .font(.system(size: 12.5))
                        .foregroundColor(palette.textMuted)
                }
            }
        }
    }

    // MARK: - Helpers & Actions

    private func folderRow(label: String, path: Binding<String>, onPicked: @escaping (URL) -> Void) -> some View {
        VStack(alignment: .leading, spacing: 4) {
            Text(label)
                .font(.system(size: 12.5))
                .foregroundColor(palette.textSecondary)
            HStack(spacing: 8) {
                TextField("", text: path)
                    .textFieldStyle(.roundedBorder)
                secondaryButton(title: loc.t("BtnBrowse"), compact: true) {
                    pickDirectory(initialPath: path.wrappedValue, onPicked: onPicked)
                }
                secondaryButton(title: loc.t("BtnOpenShort"), compact: true) {
                    vm.openFolder(path.wrappedValue)
                }
            }
        }
        .padding(.bottom, 6)
    }

    private func pickDirectory(initialPath: String, onPicked: @escaping (URL) -> Void) {
        let panel = NSOpenPanel()
        panel.canChooseFiles = false
        panel.canChooseDirectories = true
        panel.canCreateDirectories = true
        panel.allowsMultipleSelection = false
        if !initialPath.isEmpty {
            panel.directoryURL = URL(fileURLWithPath: initialPath, isDirectory: true)
        }
        if panel.runModal() == .OK, let url = panel.url {
            onPicked(url)
        }
    }

    private func loadDraftFromSettings() {
        let s = vm.settings
        draftMode = s.downloadMode
        draftFolder1080 = s.folder1080P
        draftFolder4K = s.folder4K
        draftBookmark1080 = s.folder1080PBookmark
        draftBookmark4K = s.folder4KBookmark
        draftRegion = s.region
        draftStartupEnabled = s.startupDelayFetchEnabled
        draftStartupMinutes = "\(s.startupDelayMinutes)"
        draftScheduleEnabled = s.dailyScheduleEnabled
        draftScheduleHour = String(format: "%02d", s.updateHour)
        draftScheduleMinute = String(format: "%02d", s.updateMinute)
        draftCleanupEnabled = s.autoCleanupEnabled
        draftRetentionDays = "\(s.retentionDays)"
        draftAutoStart = s.autoStartAtLogin
        draftMinToMenuBar = s.minimizeToMenuBarOnClose
    }

    private func buildValidatedSettings() -> AppSettings? {
        let f1080 = draftFolder1080.trimmingCharacters(in: .whitespacesAndNewlines)
        let f4K = draftFolder4K.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !f1080.isEmpty && !f4K.isEmpty else {
            vm.showAlert(title: AppInfo.appName, message: loc.t("ValidationEmptyFolder"))
            return nil
        }

        var startupMins = vm.settings.startupDelayMinutes
        if draftStartupEnabled {
            guard let parsed = Int(draftStartupMinutes.trimmingCharacters(in: .whitespaces)), (1...1440).contains(parsed) else {
                vm.showAlert(title: AppInfo.appName, message: loc.t("ValidationStartupMin"))
                return nil
            }
            startupMins = parsed
        }

        var schedH = vm.settings.updateHour
        var schedM = vm.settings.updateMinute
        if draftScheduleEnabled {
            guard let h = Int(draftScheduleHour.trimmingCharacters(in: .whitespaces)), (0...23).contains(h),
                  let m = Int(draftScheduleMinute.trimmingCharacters(in: .whitespaces)), (0...59).contains(m) else {
                vm.showAlert(title: AppInfo.appName, message: loc.t("ValidationScheduleTime"))
                return nil
            }
            schedH = h
            schedM = m
        }

        var retDays = vm.settings.retentionDays
        if draftCleanupEnabled {
            guard let d = Int(draftRetentionDays.trimmingCharacters(in: .whitespaces)), (1...3650).contains(d) else {
                vm.showAlert(title: AppInfo.appName, message: loc.t("ValidationDays"))
                return nil
            }
            retDays = d
        }

        do {
            try FileManager.default.createDirectory(atPath: f1080, withIntermediateDirectories: true)
            try FileManager.default.createDirectory(atPath: f4K, withIntermediateDirectories: true)
        } catch {
            vm.showAlert(title: AppInfo.appName, message: error.localizedDescription)
            return nil
        }

        var updated = vm.settings
        updated.downloadMode = draftMode
        updated.folder1080P = f1080
        updated.folder4K = f4K
        updated.folder1080PBookmark = draftBookmark1080
        updated.folder4KBookmark = draftBookmark4K
        updated.region = draftRegion
        updated.startupDelayFetchEnabled = draftStartupEnabled
        updated.startupDelayMinutes = startupMins
        updated.dailyScheduleEnabled = draftScheduleEnabled
        updated.updateHour = schedH
        updated.updateMinute = schedM
        updated.autoCleanupEnabled = draftCleanupEnabled
        updated.retentionDays = retDays
        updated.autoStartAtLogin = draftAutoStart
        updated.minimizeToMenuBarOnClose = draftMinToMenuBar
        return updated
    }

    private func saveSettingsAction() {
        guard let updated = buildValidatedSettings() else { return }
        vm.updateAllSettings(updated)
        loadDraftFromSettings()
        let tf = DateFormatter()
        tf.dateFormat = "HH:mm:ss"
        saveHintText = loc.f("SaveHintSavedFmt", tf.string(from: Date()))
    }

    private func runManualCleanup() {
        guard let days = Int(draftRetentionDays.trimmingCharacters(in: .whitespaces)), (1...3650).contains(days) else {
            vm.showAlert(title: AppInfo.appName, message: loc.t("ValidationDays"))
            return
        }
        let res = CleanupService.executeCleanup(
            folders: [draftFolder1080, draftFolder4K],
            retentionDays: days,
            protectedPath: vm.settings.currentWallpaperPath
        )
        vm.refreshHistoryAndHero()
        let mb = Double(res.freedBytes) / (1024.0 * 1024.0)
        let msg = res.deletedCount > 0
            ? loc.f("CleanupDoneFmt", res.deletedCount, days, mb)
            : loc.f("CleanupNoneFmt", days)
        vm.showAlert(title: AppInfo.appName, message: msg)
    }

    private func checkUpdatesAction() {
        isCheckingUpdate = true
        updateCheckStatus = loc.t("CheckingUpdate")
        Task {
            defer { isCheckingUpdate = false }
            do {
                let info = try await UpdateChecker.checkLatest()
                if info.hasUpdate {
                    updateCheckStatus = "★ \(info.latestTag)"
                    let alert = NSAlert()
                    alert.messageText = loc.f("UpdateFoundTitleFmt", info.latestTag)
                    alert.informativeText = "\(loc.t("UpdateFoundPrompt"))\n\n\(info.notes)"
                    alert.addButton(withTitle: loc.t("BtnOpenDownload"))
                    alert.addButton(withTitle: loc.t("BtnCancel"))
                    if alert.runModal() == .alertFirstButtonReturn, let url = URL(string: info.releaseURL) {
                        NSWorkspace.shared.open(url)
                    }
                } else {
                    updateCheckStatus = loc.f("UpdateUpToDateFmt", AppInfo.version)
                }
            } catch {
                updateCheckStatus = loc.f("UpdateErrorFmt", error.localizedDescription)
            }
        }
    }

    private func settingsCard<Content: View>(title: String, subtitle: String?, @ViewBuilder content: () -> Content) -> some View {
        VStack(alignment: .leading, spacing: 10) {
            VStack(alignment: .leading, spacing: 3) {
                Text(title)
                    .font(.system(size: 15, weight: .bold))
                    .foregroundColor(palette.textPrimary)
                if let sub = subtitle {
                    Text(sub)
                        .font(.system(size: 12))
                        .foregroundColor(palette.textMuted)
                }
            }
            content()
        }
        .padding(16)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(palette.cardBg)
        .overlay(RoundedRectangle(cornerRadius: 11).stroke(palette.cardBorder, lineWidth: 1))
        .cornerRadius(11)
    }

    private func pillBadge(text: String, bg: Color, fg: Color) -> some View {
        Text(text)
            .font(.system(size: 11.5, weight: .semibold))
            .foregroundColor(fg)
            .padding(.horizontal, 9)
            .padding(.vertical, 3)
            .background(bg)
            .cornerRadius(6)
    }

    private func primaryButton(title: String, compact: Bool = false, disabled: Bool = false, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Text(title)
                .font(.system(size: compact ? 12.5 : 13.5, weight: .semibold))
                .foregroundColor(.white)
                .padding(.horizontal, compact ? 14 : 18)
                .padding(.vertical, compact ? 6 : 9)
                .background(palette.primary.opacity(disabled ? 0.55 : 1.0))
                .cornerRadius(7)
        }
        .buttonStyle(.plain)
        .disabled(disabled)
    }

    private func secondaryButton(title: String, compact: Bool = false, disabled: Bool = false, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            Text(title)
                .font(.system(size: compact ? 12 : 13, weight: .regular))
                .foregroundColor(palette.textPrimary.opacity(disabled ? 0.5 : 1.0))
                .padding(.horizontal, compact ? 12 : 14)
                .padding(.vertical, compact ? 6 : 8)
                .background(palette.subtleCardBg)
                .overlay(RoundedRectangle(cornerRadius: 7).stroke(palette.cardBorder, lineWidth: 1))
                .cornerRadius(7)
        }
        .buttonStyle(.plain)
        .disabled(disabled)
    }
}
