package com.biner6.bingdailywallpaper

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.SystemBarStyle
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.viewModels
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.platform.LocalConfiguration
import com.biner6.bingdailywallpaper.model.AppThemeMode
import com.biner6.bingdailywallpaper.ui.BingWallpaperAppRoot
import com.biner6.bingdailywallpaper.ui.BingWallpaperTheme
import com.biner6.bingdailywallpaper.viewmodel.WallpaperViewModel

class MainActivity : ComponentActivity() {
    private val viewModel: WallpaperViewModel by viewModels()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)

        setContent {
            val settings by viewModel.settings.collectAsState()
            val config = LocalConfiguration.current

            LaunchedEffect(config.smallestScreenWidthDp, config.screenWidthDp, config.screenHeightDp) {
                viewModel.ensureInitialDeviceMode(
                    smallestWidthDp = config.smallestScreenWidthDp,
                    widthDp = config.screenWidthDp,
                    heightDp = config.screenHeightDp
                )
            }

            LaunchedEffect(settings.theme) {
                val isDark = settings.theme == AppThemeMode.DARK
                enableEdgeToEdge(
                    statusBarStyle = if (isDark) {
                        SystemBarStyle.dark(android.graphics.Color.TRANSPARENT)
                    } else {
                        SystemBarStyle.light(android.graphics.Color.TRANSPARENT, android.graphics.Color.TRANSPARENT)
                    },
                    navigationBarStyle = if (isDark) {
                        SystemBarStyle.dark(android.graphics.Color.TRANSPARENT)
                    } else {
                        SystemBarStyle.light(android.graphics.Color.TRANSPARENT, android.graphics.Color.TRANSPARENT)
                    }
                )
            }

            BingWallpaperTheme(themeMode = settings.theme) {
                BingWallpaperAppRoot(vm = viewModel)
            }
        }
    }
}
