package com.biner6.bingdailywallpaper.ui

import android.content.Intent
import android.net.Uri
import android.util.LruCache
import android.widget.Toast
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawing
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.windowInsetsPadding
import androidx.compose.foundation.lazy.grid.GridCells
import androidx.compose.foundation.lazy.grid.LazyVerticalGrid
import androidx.compose.foundation.lazy.grid.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.List
import androidx.compose.material.icons.filled.Check
import androidx.compose.material.icons.filled.Home
import androidx.compose.material.icons.filled.Refresh
import androidx.compose.material.icons.filled.Settings
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilterChip
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.NavigationBar
import androidx.compose.material3.NavigationBarItem
import androidx.compose.material3.NavigationRail
import androidx.compose.material3.NavigationRailItem
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Surface
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.biner6.bingdailywallpaper.R
import com.biner6.bingdailywallpaper.i18n.LanguageOption
import com.biner6.bingdailywallpaper.i18n.Localization
import com.biner6.bingdailywallpaper.model.AppInfo
import com.biner6.bingdailywallpaper.model.AppSettings
import com.biner6.bingdailywallpaper.model.AppThemeMode
import com.biner6.bingdailywallpaper.model.DeviceScreenMode
import com.biner6.bingdailywallpaper.model.DownloadResolutionMode
import com.biner6.bingdailywallpaper.model.RegionOption
import com.biner6.bingdailywallpaper.model.WallpaperApplyTarget
import com.biner6.bingdailywallpaper.model.WallpaperMetadata
import com.biner6.bingdailywallpaper.model.WallpaperOrientationVariant
import com.biner6.bingdailywallpaper.service.AndroidWallpaperApplier
import com.biner6.bingdailywallpaper.viewmodel.WallpaperViewModel
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.io.File

private enum class NavTab { TODAY, HISTORY, SETTINGS }

private object ThumbnailCache {
    private val cache = object : LruCache<String, ImageBitmap>(24) {}
    fun get(key: String): ImageBitmap? = synchronized(cache) { cache.get(key) }
    fun put(key: String, bmp: ImageBitmap) = synchronized(cache) { cache.put(key, bmp) }
}

@Composable
private fun rememberLocalBitmap(path: String?, maxDim: Int = 1440): ImageBitmap? {
    val state by produceState<ImageBitmap?>(initialValue = null, key1 = path, key2 = maxDim) {
        if (path.isNullOrBlank()) {
            value = null
            return@produceState
        }
        val cacheKey = "$path@$maxDim"
        val cached = ThumbnailCache.get(cacheKey)
        if (cached != null) {
            value = cached
            return@produceState
        }
        val loaded = withContext(Dispatchers.IO) {
            AndroidWallpaperApplier.decodeSampledBitmap(File(path), maxDim)?.asImageBitmap()
        }
        if (loaded != null) {
            ThumbnailCache.put(cacheKey, loaded)
        }
        value = loaded
    }
    return state
}

@Composable
fun BingWallpaperAppRoot(vm: WallpaperViewModel) {
    val context = LocalContext.current
    val config = LocalConfiguration.current
    val settings by vm.settings.collectAsState()
    val hero by vm.currentHero.collectAsState()
    val history by vm.historyItems.collectAsState()
    val isBusy by vm.isBusy.collectAsState()
    val statusMsg by vm.statusMessage.collectAsState()
    val pastProgress by vm.pastProgressLabel.collectAsState()
    val toastEvent by vm.toastEvent.collectAsState()
    val isCheckingUpdate by vm.isCheckingUpdate.collectAsState()
    val updateStatus by vm.updateStatusText.collectAsState()

    LaunchedEffect(toastEvent) {
        val msg = toastEvent
        if (!msg.isNullOrBlank()) {
            Toast.makeText(context, msg, Toast.LENGTH_SHORT).show()
            vm.consumeToast()
        }
    }

    var currentTab by rememberSaveable { mutableStateOf(NavTab.TODAY) }
    var applySheetItem by remember { mutableStateOf<WallpaperMetadata?>(null) }

    val lang = settings.language
    val isWideWindowNow = config.screenWidthDp >= 580
    val useRailLayout = settings.deviceMode == DeviceScreenMode.TABLET_PAD ||
        (settings.deviceMode == DeviceScreenMode.FOLD_HORIZONTAL && isWideWindowNow)

    Surface(
        modifier = Modifier.fillMaxSize(),
        color = MaterialTheme.colorScheme.background
    ) {
        if (useRailLayout) {
            Row(
                modifier = Modifier
                    .fillMaxSize()
                    .windowInsetsPadding(WindowInsets.safeDrawing)
            ) {
                NavigationRail(
                    containerColor = MaterialTheme.colorScheme.surface,
                    header = {
                        Image(
                            painter = painterResource(id = R.drawable.brand_logo),
                            contentDescription = AppInfo.APP_NAME,
                            modifier = Modifier
                                .padding(top = 12.dp, bottom = 8.dp)
                                .size(38.dp)
                        )
                    }
                ) {
                    Spacer(modifier = Modifier.height(8.dp))
                    NavigationRailItem(
                        selected = currentTab == NavTab.TODAY,
                        onClick = { currentTab = NavTab.TODAY },
                        icon = { Icon(Icons.Default.Home, contentDescription = null) },
                        label = { Text(Localization.t(lang, "NavToday")) }
                    )
                    NavigationRailItem(
                        selected = currentTab == NavTab.HISTORY,
                        onClick = {
                            currentTab = NavTab.HISTORY
                            vm.refreshLocalHistory()
                        },
                        icon = { Icon(Icons.AutoMirrored.Filled.List, contentDescription = null) },
                        label = { Text(Localization.t(lang, "NavHistory")) }
                    )
                    NavigationRailItem(
                        selected = currentTab == NavTab.SETTINGS,
                        onClick = { currentTab = NavTab.SETTINGS },
                        icon = { Icon(Icons.Default.Settings, contentDescription = null) },
                        label = { Text(Localization.t(lang, "NavSettings")) }
                    )
                }

                Box(
                    modifier = Modifier
                        .weight(1f)
                        .fillMaxHeight()
                ) {
                    MainTabContent(
                        tab = currentTab,
                        settings = settings,
                        hero = hero,
                        history = history,
                        isBusy = isBusy,
                        statusMsg = statusMsg,
                        pastProgress = pastProgress,
                        isCheckingUpdate = isCheckingUpdate,
                        updateStatus = updateStatus,
                        isWideLayout = true,
                        isWideWindowNow = isWideWindowNow,
                        onFetchToday = { vm.fetchTodayWallpaper() },
                        onOpenApplySheet = { applySheetItem = it },
                        onRefreshHistory = { vm.refreshLocalHistory() },
                        vm = vm
                    )
                }
            }
        } else {
            Scaffold(
                containerColor = MaterialTheme.colorScheme.background,
                bottomBar = {
                    NavigationBar(containerColor = MaterialTheme.colorScheme.surface) {
                        NavigationBarItem(
                            selected = currentTab == NavTab.TODAY,
                            onClick = { currentTab = NavTab.TODAY },
                            icon = { Icon(Icons.Default.Home, contentDescription = null) },
                            label = { Text(Localization.t(lang, "NavToday")) }
                        )
                        NavigationBarItem(
                            selected = currentTab == NavTab.HISTORY,
                            onClick = {
                                currentTab = NavTab.HISTORY
                                vm.refreshLocalHistory()
                            },
                            icon = { Icon(Icons.AutoMirrored.Filled.List, contentDescription = null) },
                            label = { Text(Localization.t(lang, "NavHistory")) }
                        )
                        NavigationBarItem(
                            selected = currentTab == NavTab.SETTINGS,
                            onClick = { currentTab = NavTab.SETTINGS },
                            icon = { Icon(Icons.Default.Settings, contentDescription = null) },
                            label = { Text(Localization.t(lang, "NavSettings")) }
                        )
                    }
                }
            ) { innerPadding ->
                Box(
                    modifier = Modifier
                        .fillMaxSize()
                        .padding(innerPadding)
                ) {
                    MainTabContent(
                        tab = currentTab,
                        settings = settings,
                        hero = hero,
                        history = history,
                        isBusy = isBusy,
                        statusMsg = statusMsg,
                        pastProgress = pastProgress,
                        isCheckingUpdate = isCheckingUpdate,
                        updateStatus = updateStatus,
                        isWideLayout = false,
                        isWideWindowNow = isWideWindowNow,
                        onFetchToday = { vm.fetchTodayWallpaper() },
                        onOpenApplySheet = { applySheetItem = it },
                        onRefreshHistory = { vm.refreshLocalHistory() },
                        vm = vm
                    )
                }
            }
        }
    }

    val sheetTargetItem = applySheetItem
    if (sheetTargetItem != null) {
        ApplyWallpaperBottomSheet(
            item = sheetTargetItem,
            settings = settings,
            isWideWindowNow = isWideWindowNow,
            onDismiss = { applySheetItem = null },
            onSelectTarget = { target, variant ->
                applySheetItem = null
                vm.applyWallpaper(
                    item = sheetTargetItem,
                    target = target,
                    preferredVariant = variant,
                    isWideScreenNow = isWideWindowNow
                )
            }
        )
    }
}

@Composable
private fun MainTabContent(
    tab: NavTab,
    settings: AppSettings,
    hero: WallpaperMetadata?,
    history: List<WallpaperMetadata>,
    isBusy: Boolean,
    statusMsg: String,
    pastProgress: String?,
    isCheckingUpdate: Boolean,
    updateStatus: String,
    isWideLayout: Boolean,
    isWideWindowNow: Boolean,
    onFetchToday: () -> Unit,
    onOpenApplySheet: (WallpaperMetadata) -> Unit,
    onRefreshHistory: () -> Unit,
    vm: WallpaperViewModel
) {
    when (tab) {
        NavTab.TODAY -> TodayTabScreen(
            settings = settings,
            hero = hero,
            isBusy = isBusy,
            statusMsg = statusMsg,
            isWideLayout = isWideLayout,
            isWideWindowNow = isWideWindowNow,
            onFetchToday = onFetchToday,
            onOpenApplySheet = onOpenApplySheet
        )

        NavTab.HISTORY -> HistoryTabScreen(
            settings = settings,
            history = history,
            isWideLayout = isWideLayout,
            isWideWindowNow = isWideWindowNow,
            onRefresh = onRefreshHistory,
            onOpenApplySheet = onOpenApplySheet
        )

        NavTab.SETTINGS -> SettingsTabScreen(
            settings = settings,
            isBusy = isBusy,
            pastProgress = pastProgress,
            isCheckingUpdate = isCheckingUpdate,
            updateStatus = updateStatus,
            vm = vm
        )
    }
}

@Composable
private fun TodayTabScreen(
    settings: AppSettings,
    hero: WallpaperMetadata?,
    isBusy: Boolean,
    statusMsg: String,
    isWideLayout: Boolean,
    isWideWindowNow: Boolean,
    onFetchToday: () -> Unit,
    onOpenApplySheet: (WallpaperMetadata) -> Unit
) {
    val context = LocalContext.current
    val lang = settings.language
    val scroll = rememberScrollState()

    val subKey = when (settings.deviceMode) {
        DeviceScreenMode.PORTRAIT_PHONE -> "TodaySubPortrait"
        DeviceScreenMode.FOLD_HORIZONTAL -> "TodaySubFoldH"
        DeviceScreenMode.FOLD_VERTICAL -> "TodaySubFoldV"
        DeviceScreenMode.TABLET_PAD -> "TodaySubPad"
    }

    val previewAspect = when {
        settings.deviceMode == DeviceScreenMode.TABLET_PAD -> 16f / 9.4f
        settings.deviceMode == DeviceScreenMode.FOLD_HORIZONTAL && isWideWindowNow -> 16f / 10f
        settings.deviceMode == DeviceScreenMode.FOLD_VERTICAL -> 9f / 16.5f
        else -> 9f / 14.5f
    }

    val previewPath = hero?.preferredPathForMode(settings.deviceMode, isWideWindowNow)
    val heroBitmap = rememberLocalBitmap(previewPath, maxDim = 1600)

    Column(
        modifier = Modifier
            .fillMaxSize()
            .verticalScroll(scroll)
            .padding(horizontal = if (isWideLayout) 24.dp else 16.dp, vertical = 14.dp),
        verticalArrangement = Arrangement.spacedBy(14.dp)
    ) {
        // Brand Header
        Row(
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(12.dp)
        ) {
            if (!isWideLayout) {
                Image(
                    painter = painterResource(id = R.drawable.brand_logo),
                    contentDescription = AppInfo.APP_NAME,
                    modifier = Modifier.size(36.dp)
                )
            }
            Column(modifier = Modifier.weight(1f)) {
                Text(
                    text = Localization.t(lang, "TodayHeader"),
                    fontSize = 20.sp,
                    fontWeight = FontWeight.Bold,
                    color = MaterialTheme.colorScheme.onBackground
                )
                Text(
                    text = Localization.t(lang, subKey),
                    fontSize = 12.5.sp,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                    maxLines = 2
                )
            }
        }

        // Hero Preview Card
        Card(
            modifier = Modifier
                .fillMaxWidth()
                .then(
                    if (isWideLayout) Modifier.aspectRatio(previewAspect)
                    else Modifier
                        .fillMaxWidth(if (settings.deviceMode == DeviceScreenMode.FOLD_VERTICAL) 0.86f else 0.92f)
                        .align(Alignment.CenterHorizontally)
                        .aspectRatio(previewAspect)
                ),
            shape = RoundedCornerShape(16.dp),
            border = BorderStroke(1.dp, MaterialTheme.colorScheme.outline),
            colors = CardDefaults.cardColors(containerColor = Color(0xFF0B1324))
        ) {
            Box(modifier = Modifier.fillMaxSize()) {
                if (heroBitmap != null) {
                    Image(
                        bitmap = heroBitmap,
                        contentDescription = hero?.title,
                        contentScale = ContentScale.Crop,
                        modifier = Modifier.fillMaxSize()
                    )
                } else {
                    Column(
                        modifier = Modifier
                            .fillMaxSize()
                            .padding(24.dp),
                        verticalArrangement = Arrangement.Center,
                        horizontalAlignment = Alignment.CenterHorizontally
                    ) {
                        if (isBusy) {
                            CircularProgressIndicator(color = MaterialTheme.colorScheme.primary)
                            Spacer(modifier = Modifier.height(12.dp))
                        }
                        Text(
                            text = Localization.t(lang, "EmptyTodayTitle"),
                            color = Color.White,
                            fontWeight = FontWeight.SemiBold,
                            fontSize = 15.sp
                        )
                        Spacer(modifier = Modifier.height(6.dp))
                        Text(
                            text = Localization.t(lang, "EmptyTodayDesc"),
                            color = Color.White.copy(alpha = 0.72f),
                            fontSize = 12.5.sp
                        )
                    }
                }

                // Floating badges
                Row(
                    modifier = Modifier
                        .align(Alignment.TopStart)
                        .padding(12.dp),
                    horizontalArrangement = Arrangement.spacedBy(6.dp)
                ) {
                    BadgePill(
                        text = hero?.date ?: "--",
                        bg = Color.Black.copy(alpha = 0.72f),
                        fg = Color.White
                    )
                    BadgePill(
                        text = hero?.resolutionBadge(
                            portraitTag = Localization.t(lang, "BadgePortrait"),
                            onlineTag = Localization.t(lang, "BadgeOnline")
                        ) ?: Localization.t(lang, "BadgePortrait"),
                        bg = Color(0xFF059669).copy(alpha = 0.88f),
                        fg = Color.White
                    )
                    BadgePill(
                        text = hero?.region ?: settings.region,
                        bg = Color.Black.copy(alpha = 0.65f),
                        fg = Color.White
                    )
                }
            }
        }

        // Story & Touch Actions Card
        Card(
            modifier = Modifier.fillMaxWidth(),
            shape = RoundedCornerShape(14.dp),
            border = BorderStroke(1.dp, MaterialTheme.colorScheme.outline),
            colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surface)
        ) {
            Column(
                modifier = Modifier.padding(16.dp),
                verticalArrangement = Arrangement.spacedBy(10.dp)
            ) {
                if (hero != null) {
                    Text(
                        text = hero.displayTitle(lang, Localization.t(lang, "DefaultWallpaperTitle")),
                        fontSize = 16.5.sp,
                        fontWeight = FontWeight.Bold,
                        color = MaterialTheme.colorScheme.onSurface
                    )
                    val copy = hero.displayCopyright(lang)
                    if (copy.isNotBlank()) {
                        Text(
                            text = copy,
                            fontSize = 13.sp,
                            color = MaterialTheme.colorScheme.onSurfaceVariant,
                            lineHeight = 18.sp
                        )
                    }
                }

                Text(
                    text = statusMsg,
                    fontSize = 12.sp,
                    color = MaterialTheme.colorScheme.primary,
                    fontWeight = FontWeight.Medium
                )

                // Large thumb-friendly touch buttons (height >= 48dp)
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.spacedBy(10.dp)
                ) {
                    Button(
                        onClick = onFetchToday,
                        enabled = !isBusy,
                        modifier = Modifier
                            .weight(1f)
                            .height(48.dp),
                        shape = RoundedCornerShape(10.dp)
                    ) {
                        if (isBusy) {
                            CircularProgressIndicator(
                                modifier = Modifier.size(18.dp),
                                strokeWidth = 2.dp,
                                color = MaterialTheme.colorScheme.onPrimary
                            )
                            Spacer(modifier = Modifier.width(8.dp))
                        }
                        Text(
                            text = if (isBusy) Localization.t(lang, "BtnFetching") else Localization.t(lang, "BtnFetchToday"),
                            fontWeight = FontWeight.SemiBold
                        )
                    }

                    if (hero != null && hero.hasAnyLocalFile) {
                        Button(
                            onClick = { onOpenApplySheet(hero) },
                            enabled = !isBusy,
                            modifier = Modifier
                                .weight(1f)
                                .height(48.dp),
                            shape = RoundedCornerShape(10.dp),
                            colors = ButtonDefaults.buttonColors(
                                containerColor = MaterialTheme.colorScheme.secondary,
                                contentColor = MaterialTheme.colorScheme.onSecondary
                            )
                        ) {
                            Text(
                                text = Localization.t(lang, "BtnSetWallpaper"),
                                fontWeight = FontWeight.SemiBold
                            )
                        }
                    }
                }

                if (hero != null && hero.copyrightLink.isNotBlank()) {
                    OutlinedButton(
                        onClick = {
                            runCatching {
                                context.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(hero.copyrightLink)))
                            }
                        },
                        modifier = Modifier.fillMaxWidth(),
                        shape = RoundedCornerShape(10.dp)
                    ) {
                        Text(Localization.t(lang, "BtnViewStory"))
                    }
                }
            }
        }
    }
}

@Composable
private fun HistoryTabScreen(
    settings: AppSettings,
    history: List<WallpaperMetadata>,
    isWideLayout: Boolean,
    isWideWindowNow: Boolean,
    onRefresh: () -> Unit,
    onOpenApplySheet: (WallpaperMetadata) -> Unit
) {
    val lang = settings.language

    Column(
        modifier = Modifier
            .fillMaxSize()
            .padding(horizontal = if (isWideLayout) 24.dp else 16.dp, vertical = 14.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment = Alignment.CenterVertically
        ) {
            Column(modifier = Modifier.weight(1f)) {
                Text(
                    text = Localization.t(lang, "HistoryHeader"),
                    fontSize = 20.sp,
                    fontWeight = FontWeight.Bold,
                    color = MaterialTheme.colorScheme.onBackground
                )
                Text(
                    text = Localization.f(lang, "HistorySummaryFmt", history.size),
                    fontSize = 12.5.sp,
                    color = MaterialTheme.colorScheme.onSurfaceVariant
                )
            }
            OutlinedButton(
                onClick = onRefresh,
                shape = RoundedCornerShape(10.dp)
            ) {
                Icon(Icons.Default.Refresh, contentDescription = null, modifier = Modifier.size(16.dp))
                Spacer(modifier = Modifier.width(4.dp))
                Text(Localization.t(lang, "BtnRefresh"))
            }
        }

        if (history.isEmpty()) {
            Card(
                modifier = Modifier
                    .fillMaxWidth()
                    .weight(1f),
                shape = RoundedCornerShape(14.dp),
                border = BorderStroke(1.dp, MaterialTheme.colorScheme.outline),
                colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surface)
            ) {
                Column(
                    modifier = Modifier
                        .fillMaxSize()
                        .padding(24.dp),
                    verticalArrangement = Arrangement.Center,
                    horizontalAlignment = Alignment.CenterHorizontally
                ) {
                    Text(
                        text = Localization.t(lang, "HistoryEmptyTitle"),
                        fontSize = 16.sp,
                        fontWeight = FontWeight.SemiBold,
                        color = MaterialTheme.colorScheme.onSurface
                    )
                    Spacer(modifier = Modifier.height(6.dp))
                    Text(
                        text = Localization.t(lang, "HistoryEmptyDesc"),
                        fontSize = 13.sp,
                        color = MaterialTheme.colorScheme.onSurfaceVariant
                    )
                }
            }
        } else {
            val gridCells = if (isWideLayout) {
                GridCells.Adaptive(minSize = 310.dp)
            } else {
                GridCells.Fixed(1)
            }

            LazyVerticalGrid(
                columns = gridCells,
                modifier = Modifier
                    .fillMaxWidth()
                    .weight(1f),
                contentPadding = PaddingValues(bottom = 16.dp),
                horizontalArrangement = Arrangement.spacedBy(12.dp),
                verticalArrangement = Arrangement.spacedBy(12.dp)
            ) {
                items(history, key = { it.id }) { item ->
                    HistoryItemCard(
                        item = item,
                        settings = settings,
                        isWideLayout = isWideLayout,
                        isWideWindowNow = isWideWindowNow,
                        onOpenApplySheet = { onOpenApplySheet(item) }
                    )
                }
            }
        }
    }
}

@Composable
private fun HistoryItemCard(
    item: WallpaperMetadata,
    settings: AppSettings,
    isWideLayout: Boolean,
    isWideWindowNow: Boolean,
    onOpenApplySheet: () -> Unit
) {
    val lang = settings.language
    val allPaths = listOfNotNull(item.localPathPortrait, item.localPath4K, item.localPath1080P)
    val isHome = settings.currentHomeWallpaperPath.isNotBlank() && settings.currentHomeWallpaperPath in allPaths
    val isLock = settings.currentLockWallpaperPath.isNotBlank() && settings.currentLockWallpaperPath in allPaths

    val activeBadge = when {
        isHome && isLock -> Localization.t(lang, "BadgeBothActive")
        isHome -> Localization.t(lang, "BadgeHomeActive")
        isLock -> Localization.t(lang, "BadgeLockActive")
        else -> null
    }

    val thumbPath = item.preferredPathForMode(settings.deviceMode, isWideWindowNow)
    val thumbBmp = rememberLocalBitmap(thumbPath, maxDim = 640)
    val copy = item.displayCopyright(lang)

    Card(
        modifier = Modifier
            .fillMaxWidth()
            .clickable { onOpenApplySheet() },
        shape = RoundedCornerShape(14.dp),
        border = BorderStroke(
            width = if (activeBadge != null) 1.5.dp else 1.dp,
            color = if (activeBadge != null) MaterialTheme.colorScheme.primary else MaterialTheme.colorScheme.outline
        ),
        colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surface)
    ) {
        if (isWideLayout && settings.deviceMode == DeviceScreenMode.TABLET_PAD) {
            // Widescreen vertical card for Pad multi-column grid
            Column(modifier = Modifier.fillMaxWidth()) {
                Box(
                    modifier = Modifier
                        .fillMaxWidth()
                        .aspectRatio(16f / 9f)
                        .background(Color(0xFF0F172A))
                ) {
                    if (thumbBmp != null) {
                        Image(
                            bitmap = thumbBmp,
                            contentDescription = item.title,
                            contentScale = ContentScale.Crop,
                            modifier = Modifier.fillMaxSize()
                        )
                    }
                    if (activeBadge != null) {
                        Box(modifier = Modifier.padding(10.dp)) {
                            BadgePill(text = activeBadge, bg = MaterialTheme.colorScheme.primary, fg = Color.White)
                        }
                    }
                }
                Column(
                    modifier = Modifier.padding(13.dp),
                    verticalArrangement = Arrangement.spacedBy(8.dp)
                ) {
                    Row(horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                        BadgePill(
                            text = item.date,
                            bg = MaterialTheme.colorScheme.surfaceVariant,
                            fg = MaterialTheme.colorScheme.onSurfaceVariant
                        )
                        BadgePill(
                            text = item.resolutionBadge(
                                portraitTag = Localization.t(lang, "BadgePortrait"),
                                onlineTag = Localization.t(lang, "BadgeOnline")
                            ),
                            bg = MaterialTheme.colorScheme.primaryContainer,
                            fg = MaterialTheme.colorScheme.onPrimaryContainer
                        )
                        BadgePill(
                            text = item.region,
                            bg = MaterialTheme.colorScheme.surfaceVariant,
                            fg = MaterialTheme.colorScheme.onSurfaceVariant
                        )
                    }
                    Text(
                        text = item.displayTitle(lang, Localization.t(lang, "DefaultWallpaperTitle")),
                        fontWeight = FontWeight.Bold,
                        fontSize = 15.sp,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis
                    )
                    Text(
                        text = copy.ifBlank { Localization.t(lang, "LocalSavedCaption") },
                        fontSize = 12.sp,
                        color = MaterialTheme.colorScheme.onSurfaceVariant,
                        maxLines = 2,
                        overflow = TextOverflow.Ellipsis
                    )
                    Button(
                        onClick = onOpenApplySheet,
                        modifier = Modifier
                            .fillMaxWidth()
                            .height(42.dp),
                        shape = RoundedCornerShape(9.dp)
                    ) {
                        Text(Localization.t(lang, "BtnSetWallpaper"), fontWeight = FontWeight.SemiBold)
                    }
                }
            }
        } else {
            // Touch-friendly horizontal card for Portrait Phone & Foldables
            Row(
                modifier = Modifier
                    .fillMaxWidth()
                    .padding(12.dp),
                horizontalArrangement = Arrangement.spacedBy(13.dp),
                verticalAlignment = Alignment.CenterVertically
            ) {
                Box(
                    modifier = Modifier
                        .width(88.dp)
                        .height(142.dp)
                        .clip(RoundedCornerShape(10.dp))
                        .background(Color(0xFF0F172A))
                ) {
                    if (thumbBmp != null) {
                        Image(
                            bitmap = thumbBmp,
                            contentDescription = item.title,
                            contentScale = ContentScale.Crop,
                            modifier = Modifier.fillMaxSize()
                        )
                    }
                }

                Column(
                    modifier = Modifier.weight(1f),
                    verticalArrangement = Arrangement.spacedBy(6.dp)
                ) {
                    Row(horizontalArrangement = Arrangement.spacedBy(5.dp)) {
                        BadgePill(
                            text = item.date,
                            bg = MaterialTheme.colorScheme.surfaceVariant,
                            fg = MaterialTheme.colorScheme.onSurfaceVariant
                        )
                        BadgePill(
                            text = item.resolutionBadge(
                                portraitTag = Localization.t(lang, "BadgePortrait"),
                                onlineTag = Localization.t(lang, "BadgeOnline")
                            ),
                            bg = MaterialTheme.colorScheme.primaryContainer,
                            fg = MaterialTheme.colorScheme.onPrimaryContainer
                        )
                    }
                    if (activeBadge != null) {
                        BadgePill(
                            text = activeBadge,
                            bg = MaterialTheme.colorScheme.primary,
                            fg = Color.White
                        )
                    }
                    Text(
                        text = item.displayTitle(lang, Localization.t(lang, "DefaultWallpaperTitle")),
                        fontWeight = FontWeight.Bold,
                        fontSize = 15.sp,
                        color = MaterialTheme.colorScheme.onSurface,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis
                    )
                    Text(
                        text = copy.ifBlank { Localization.t(lang, "LocalSavedCaption") },
                        fontSize = 12.sp,
                        color = MaterialTheme.colorScheme.onSurfaceVariant,
                        maxLines = 2,
                        overflow = TextOverflow.Ellipsis
                    )
                    Spacer(modifier = Modifier.height(2.dp))
                    Button(
                        onClick = onOpenApplySheet,
                        modifier = Modifier
                            .fillMaxWidth()
                            .height(42.dp),
                        shape = RoundedCornerShape(9.dp)
                    ) {
                        Text(Localization.t(lang, "BtnSetWallpaper"), fontWeight = FontWeight.SemiBold)
                    }
                }
            }
        }
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun ApplyWallpaperBottomSheet(
    item: WallpaperMetadata,
    settings: AppSettings,
    isWideWindowNow: Boolean,
    onDismiss: () -> Unit,
    onSelectTarget: (WallpaperApplyTarget, WallpaperOrientationVariant?) -> Unit
) {
    val lang = settings.language
    val canChooseVariant = settings.deviceMode == DeviceScreenMode.FOLD_HORIZONTAL &&
        item.hasPortraitFile && item.hasLandscapeFile

    var selectedVariant by remember(item.id, isWideWindowNow) {
        mutableStateOf(
            if (isWideWindowNow && item.hasLandscapeFile) {
                WallpaperOrientationVariant.LANDSCAPE
            } else {
                WallpaperOrientationVariant.PORTRAIT
            }
        )
    }

    val displayTitle = item.displayTitle(lang, Localization.t(lang, "DefaultWallpaperTitle"))

    ModalBottomSheet(
        onDismissRequest = onDismiss,
        containerColor = MaterialTheme.colorScheme.surface
    ) {
        Column(
            modifier = Modifier
                .fillMaxWidth()
                .navigationBarsPadding()
                .padding(horizontal = 20.dp, vertical = 8.dp),
            verticalArrangement = Arrangement.spacedBy(12.dp)
        ) {
            Text(
                text = Localization.t(lang, "ApplySheetTitle"),
                fontSize = 18.sp,
                fontWeight = FontWeight.Bold,
                color = MaterialTheme.colorScheme.onSurface
            )
            Text(
                text = Localization.f(lang, "ApplySheetSubtitle", displayTitle),
                fontSize = 13.5.sp,
                color = MaterialTheme.colorScheme.onSurfaceVariant
            )

            if (canChooseVariant) {
                Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    Text(
                        text = Localization.t(lang, "ApplyVariantLabel"),
                        fontSize = 12.5.sp,
                        fontWeight = FontWeight.SemiBold,
                        color = MaterialTheme.colorScheme.onSurfaceVariant
                    )
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        FilterChip(
                            selected = selectedVariant == WallpaperOrientationVariant.PORTRAIT,
                            onClick = { selectedVariant = WallpaperOrientationVariant.PORTRAIT },
                            label = { Text(Localization.t(lang, "VariantPortrait")) }
                        )
                        FilterChip(
                            selected = selectedVariant == WallpaperOrientationVariant.LANDSCAPE,
                            onClick = { selectedVariant = WallpaperOrientationVariant.LANDSCAPE },
                            label = { Text(Localization.t(lang, "VariantLandscape")) }
                        )
                    }
                }
            }

            val chosenVariantArg = if (canChooseVariant) selectedVariant else null

            // Option 1: Home Screen Only
            Button(
                onClick = { onSelectTarget(WallpaperApplyTarget.HOME_ONLY, chosenVariantArg) },
                modifier = Modifier
                    .fillMaxWidth()
                    .height(50.dp),
                shape = RoundedCornerShape(11.dp)
            ) {
                Text(Localization.t(lang, "BtnApplyHome"), fontSize = 15.sp, fontWeight = FontWeight.SemiBold)
            }

            // Option 2: Lock Screen Only
            Button(
                onClick = { onSelectTarget(WallpaperApplyTarget.LOCK_ONLY, chosenVariantArg) },
                modifier = Modifier
                    .fillMaxWidth()
                    .height(50.dp),
                shape = RoundedCornerShape(11.dp),
                colors = ButtonDefaults.buttonColors(
                    containerColor = MaterialTheme.colorScheme.secondary,
                    contentColor = MaterialTheme.colorScheme.onSecondary
                )
            ) {
                Text(Localization.t(lang, "BtnApplyLock"), fontSize = 15.sp, fontWeight = FontWeight.SemiBold)
            }

            // Option 3: Home Screen + Lock Screen
            OutlinedButton(
                onClick = { onSelectTarget(WallpaperApplyTarget.HOME_AND_LOCK, chosenVariantArg) },
                modifier = Modifier
                    .fillMaxWidth()
                    .height(50.dp),
                shape = RoundedCornerShape(11.dp),
                border = BorderStroke(1.5.dp, MaterialTheme.colorScheme.primary)
            ) {
                Text(
                    text = Localization.t(lang, "BtnApplyBoth"),
                    fontSize = 15.sp,
                    fontWeight = FontWeight.Bold,
                    color = MaterialTheme.colorScheme.primary
                )
            }

            TextButton(
                onClick = onDismiss,
                modifier = Modifier
                    .fillMaxWidth()
                    .height(44.dp)
            ) {
                Text(Localization.t(lang, "BtnCancel"), fontSize = 14.sp)
            }

            Spacer(modifier = Modifier.height(8.dp))
        }
    }
}

@Composable
private fun SettingsTabScreen(
    settings: AppSettings,
    isBusy: Boolean,
    pastProgress: String?,
    isCheckingUpdate: Boolean,
    updateStatus: String,
    vm: WallpaperViewModel
) {
    val context = LocalContext.current
    val lang = settings.language
    val scroll = rememberScrollState()

    var pastDays by rememberSaveable { mutableIntStateOf(7) }
    var retentionInput by rememberSaveable(settings.retentionDays) {
        mutableStateOf(settings.retentionDays.toString())
    }
    var regionDropdownOpen by remember { mutableStateOf(false) }

    Column(
        modifier = Modifier
            .fillMaxSize()
            .verticalScroll(scroll)
            .padding(horizontal = 16.dp, vertical = 14.dp),
        verticalArrangement = Arrangement.spacedBy(14.dp)
    ) {
        Column {
            Text(
                text = Localization.t(lang, "SettingsHeader"),
                fontSize = 20.sp,
                fontWeight = FontWeight.Bold,
                color = MaterialTheme.colorScheme.onBackground
            )
            Text(
                text = Localization.t(lang, "SettingsSubHeader"),
                fontSize = 12.5.sp,
                color = MaterialTheme.colorScheme.onSurfaceVariant
            )
        }

        // Section 1: 4 Device Screen Modes
        SettingsSectionCard(
            title = Localization.t(lang, "SecDeviceTitle"),
            subtitle = Localization.t(lang, "SecDeviceDesc")
        ) {
            val modes = listOf(
                Triple(DeviceScreenMode.PORTRAIT_PHONE, "ModePortraitPhone", "ModePortraitPhoneDesc"),
                Triple(DeviceScreenMode.FOLD_HORIZONTAL, "ModeFoldHorizontal", "ModeFoldHorizontalDesc"),
                Triple(DeviceScreenMode.FOLD_VERTICAL, "ModeFoldVertical", "ModeFoldVerticalDesc"),
                Triple(DeviceScreenMode.TABLET_PAD, "ModeTabletPad", "ModeTabletPadDesc")
            )
            modes.forEach { (mode, titleKey, descKey) ->
                val selected = settings.deviceMode == mode
                Row(
                    modifier = Modifier
                        .fillMaxWidth()
                        .clip(RoundedCornerShape(10.dp))
                        .background(
                            if (selected) MaterialTheme.colorScheme.primaryContainer
                            else MaterialTheme.colorScheme.surfaceVariant.copy(alpha = 0.55f)
                        )
                        .clickable { vm.updateDeviceMode(mode) }
                        .padding(horizontal = 10.dp, vertical = 10.dp),
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    RadioButton(
                        selected = selected,
                        onClick = { vm.updateDeviceMode(mode) }
                    )
                    Column(modifier = Modifier.weight(1f)) {
                        Text(
                            text = Localization.t(lang, titleKey),
                            fontWeight = FontWeight.Bold,
                            fontSize = 14.5.sp,
                            color = MaterialTheme.colorScheme.onSurface
                        )
                        Text(
                            text = Localization.t(lang, descKey),
                            fontSize = 12.sp,
                            color = MaterialTheme.colorScheme.onSurfaceVariant
                        )
                    }
                }
            }
        }

        // Section 2: Language & Theme
        SettingsSectionCard(
            title = Localization.t(lang, "SecAppearanceTitle"),
            subtitle = null
        ) {
            Text(
                text = Localization.t(lang, "LabelLanguage"),
                fontSize = 13.sp,
                fontWeight = FontWeight.SemiBold,
                color = MaterialTheme.colorScheme.onSurfaceVariant
            )
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.spacedBy(6.dp)
            ) {
                LanguageOption.supported.take(3).forEach { opt ->
                    FilterChip(
                        selected = settings.language == opt.code,
                        onClick = { vm.updateLanguage(opt.code) },
                        label = { Text(opt.nativeName) }
                    )
                }
            }
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.spacedBy(6.dp)
            ) {
                LanguageOption.supported.drop(3).forEach { opt ->
                    FilterChip(
                        selected = settings.language == opt.code,
                        onClick = { vm.updateLanguage(opt.code) },
                        label = { Text(opt.nativeName) }
                    )
                }
            }

            HorizontalDivider(color = MaterialTheme.colorScheme.outline)

            Text(
                text = Localization.t(lang, "LabelTheme"),
                fontSize = 13.sp,
                fontWeight = FontWeight.SemiBold,
                color = MaterialTheme.colorScheme.onSurfaceVariant
            )
            Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                FilterChip(
                    selected = settings.theme == AppThemeMode.LIGHT,
                    onClick = { vm.updateTheme(AppThemeMode.LIGHT) },
                    label = { Text(Localization.t(lang, "ThemeLight")) }
                )
                FilterChip(
                    selected = settings.theme == AppThemeMode.DARK,
                    onClick = { vm.updateTheme(AppThemeMode.DARK) },
                    label = { Text(Localization.t(lang, "ThemeDark")) }
                )
            }
        }

        // Section 3: Region, Resolution (Pad / FoldHorizontal only) & Past Days Downloader
        SettingsSectionCard(
            title = Localization.t(lang, "SecDownloadTitle"),
            subtitle = Localization.t(lang, "SecDownloadDesc")
        ) {
            Text(
                text = Localization.t(lang, "LabelRegion"),
                fontSize = 13.sp,
                fontWeight = FontWeight.SemiBold,
                color = MaterialTheme.colorScheme.onSurfaceVariant
            )
            val currentRegionObj = RegionOption.supported.firstOrNull { it.code == settings.region }
                ?: RegionOption.supported.first()
            Box {
                OutlinedButton(
                    onClick = { regionDropdownOpen = true },
                    modifier = Modifier.fillMaxWidth(),
                    shape = RoundedCornerShape(10.dp)
                ) {
                    Text(
                        text = currentRegionObj.displayName(lang),
                        modifier = Modifier.weight(1f)
                    )
                }
                DropdownMenu(
                    expanded = regionDropdownOpen,
                    onDismissRequest = { regionDropdownOpen = false }
                ) {
                    RegionOption.supported.forEach { reg ->
                        DropdownMenuItem(
                            text = { Text(reg.displayName(lang)) },
                            trailingIcon = {
                                if (reg.code == settings.region) {
                                    Icon(Icons.Default.Check, contentDescription = null)
                                }
                            },
                            onClick = {
                                regionDropdownOpen = false
                                vm.updateRegion(reg.code)
                            }
                        )
                    }
                }
            }

            if (settings.deviceMode.supportsResolutionChoice) {
                Text(
                    text = Localization.t(lang, "LabelResMode"),
                    fontSize = 13.sp,
                    fontWeight = FontWeight.SemiBold,
                    color = MaterialTheme.colorScheme.onSurfaceVariant
                )
                val resChoices = listOf(
                    DownloadResolutionMode.BOTH to "ResBoth",
                    DownloadResolutionMode.ONLY_1080P to "Res1080",
                    DownloadResolutionMode.ONLY_4K to "Res4K"
                )
                resChoices.forEach { (resMode, key) ->
                    Row(
                        modifier = Modifier
                            .fillMaxWidth()
                            .clickable { vm.updateDownloadResolution(resMode) }
                            .padding(vertical = 2.dp),
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        RadioButton(
                            selected = settings.downloadMode == resMode,
                            onClick = { vm.updateDownloadResolution(resMode) }
                        )
                        Text(
                            text = Localization.t(lang, key),
                            fontSize = 13.5.sp,
                            color = MaterialTheme.colorScheme.onSurface
                        )
                    }
                }
            } else {
                Surface(
                    shape = RoundedCornerShape(9.dp),
                    color = MaterialTheme.colorScheme.surfaceVariant
                ) {
                    Text(
                        text = Localization.t(lang, "PortraitNoResHint"),
                        fontSize = 12.5.sp,
                        color = MaterialTheme.colorScheme.onSurfaceVariant,
                        modifier = Modifier.padding(11.dp)
                    )
                }
            }

            HorizontalDivider(color = MaterialTheme.colorScheme.outline)

            Text(
                text = Localization.t(lang, "LabelPastWallpapers"),
                fontSize = 13.sp,
                fontWeight = FontWeight.SemiBold,
                color = MaterialTheme.colorScheme.onSurfaceVariant
            )
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                listOf(3 to "PastDays3", 7 to "PastDays7", 14 to "PastDays14").forEach { (d, k) ->
                    FilterChip(
                        selected = pastDays == d,
                        onClick = { pastDays = d },
                        label = { Text(Localization.t(lang, k)) }
                    )
                }
            }
            Button(
                onClick = { vm.downloadPastWallpapers(pastDays) },
                enabled = !isBusy,
                modifier = Modifier
                    .fillMaxWidth()
                    .height(46.dp),
                shape = RoundedCornerShape(10.dp)
            ) {
                Text(
                    text = pastProgress ?: Localization.t(lang, "BtnDownloadPast"),
                    fontWeight = FontWeight.SemiBold
                )
            }
        }

        // Section 4: Auto Cleanup
        SettingsSectionCard(
            title = Localization.t(lang, "SecCleanupTitle"),
            subtitle = Localization.t(lang, "SecCleanupDesc")
        ) {
            Row(
                modifier = Modifier.fillMaxWidth(),
                verticalAlignment = Alignment.CenterVertically
            ) {
                Text(
                    text = Localization.t(lang, "ChkAutoCleanup"),
                    modifier = Modifier.weight(1f),
                    fontSize = 14.sp,
                    color = MaterialTheme.colorScheme.onSurface
                )
                Switch(
                    checked = settings.autoCleanupEnabled,
                    onCheckedChange = { enabled ->
                        val parsed = retentionInput.toIntOrNull()?.coerceIn(1, 3650) ?: settings.retentionDays
                        vm.updateAutoCleanup(enabled, parsed)
                    }
                )
            }

            Row(
                modifier = Modifier.fillMaxWidth(),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(10.dp)
            ) {
                OutlinedTextField(
                    value = retentionInput,
                    onValueChange = { text ->
                        retentionInput = text.filter { it.isDigit() }.take(4)
                        val parsed = retentionInput.toIntOrNull()
                        if (parsed != null && parsed in 1..3650) {
                            vm.updateAutoCleanup(settings.autoCleanupEnabled, parsed)
                        }
                    },
                    enabled = settings.autoCleanupEnabled,
                    label = { Text(Localization.t(lang, "LabelKeepDays")) },
                    keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Number),
                    singleLine = true,
                    modifier = Modifier.weight(1f)
                )
                OutlinedButton(
                    onClick = {
                        val parsed = retentionInput.toIntOrNull()
                        if (parsed == null || parsed !in 1..3650) {
                            Toast.makeText(context, Localization.t(lang, "ValidationDays"), Toast.LENGTH_SHORT).show()
                        } else {
                            vm.runManualCleanup(parsed)
                        }
                    },
                    enabled = settings.autoCleanupEnabled,
                    modifier = Modifier.height(50.dp),
                    shape = RoundedCornerShape(10.dp)
                ) {
                    Text(Localization.t(lang, "BtnCleanNow"))
                }
            }
        }

        // Section 5: About & Updates
        SettingsSectionCard(
            title = Localization.t(lang, "SecAboutTitle"),
            subtitle = null
        ) {
            Text(
                text = "${Localization.t(lang, "LabelCurrentVersion")}: ${AppInfo.APP_NAME} v${AppInfo.VERSION} (${AppInfo.PLATFORM_ARCH})",
                fontSize = 13.5.sp,
                color = MaterialTheme.colorScheme.onSurface
            )
            Text(
                text = "${Localization.t(lang, "LabelGitHubRepo")}: ${AppInfo.GITHUB_REPO_URL}",
                fontSize = 12.5.sp,
                color = MaterialTheme.colorScheme.primary
            )
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.spacedBy(10.dp)
            ) {
                OutlinedButton(
                    onClick = {
                        runCatching {
                            context.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(AppInfo.GITHUB_REPO_URL)))
                        }
                    },
                    modifier = Modifier
                        .weight(1f)
                        .height(44.dp),
                    shape = RoundedCornerShape(10.dp)
                ) {
                    Text(Localization.t(lang, "BtnOpenGitHub"))
                }
                Button(
                    onClick = { vm.checkUpdates() },
                    enabled = !isCheckingUpdate,
                    modifier = Modifier
                        .weight(1f)
                        .height(44.dp),
                    shape = RoundedCornerShape(10.dp)
                ) {
                    Text(
                        text = if (isCheckingUpdate) Localization.t(lang, "CheckingUpdate") else Localization.t(lang, "BtnCheckUpdate")
                    )
                }
            }
            if (updateStatus.isNotBlank()) {
                Text(
                    text = updateStatus,
                    fontSize = 12.5.sp,
                    color = MaterialTheme.colorScheme.onSurfaceVariant
                )
            }
        }

        Spacer(modifier = Modifier.height(12.dp))
    }
}

@Composable
private fun SettingsSectionCard(
    title: String,
    subtitle: String?,
    content: @Composable () -> Unit
) {
    Card(
        modifier = Modifier.fillMaxWidth(),
        shape = RoundedCornerShape(14.dp),
        border = BorderStroke(1.dp, MaterialTheme.colorScheme.outline),
        colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surface)
    ) {
        Column(
            modifier = Modifier.padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(10.dp)
        ) {
            Column(verticalArrangement = Arrangement.spacedBy(2.dp)) {
                Text(
                    text = title,
                    fontSize = 15.5.sp,
                    fontWeight = FontWeight.Bold,
                    color = MaterialTheme.colorScheme.onSurface
                )
                if (!subtitle.isNullOrBlank()) {
                    Text(
                        text = subtitle,
                        fontSize = 12.sp,
                        color = MaterialTheme.colorScheme.onSurfaceVariant
                    )
                }
            }
            content()
        }
    }
}

@Composable
private fun BadgePill(text: String, bg: Color, fg: Color) {
    Box(
        modifier = Modifier
            .clip(RoundedCornerShape(6.dp))
            .background(bg)
            .padding(horizontal = 8.dp, vertical = 3.dp)
    ) {
        Text(
            text = text,
            color = fg,
            fontSize = 11.sp,
            fontWeight = FontWeight.SemiBold
        )
    }
}
