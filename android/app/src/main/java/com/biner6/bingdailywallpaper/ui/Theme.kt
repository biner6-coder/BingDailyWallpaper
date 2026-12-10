package com.biner6.bingdailywallpaper.ui

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color
import com.biner6.bingdailywallpaper.model.AppThemeMode

private val EmeraldLightColors = lightColorScheme(
    primary = Color(0xFF0D9F6E),
    onPrimary = Color.White,
    primaryContainer = Color(0xFFE6FBF2),
    onPrimaryContainer = Color(0xFF065F46),
    secondary = Color(0xFF2563EB),
    onSecondary = Color.White,
    background = Color(0xFFF4F7F9),
    onBackground = Color(0xFF111827),
    surface = Color.White,
    onSurface = Color(0xFF111827),
    surfaceVariant = Color(0xFFF1F5F9),
    onSurfaceVariant = Color(0xFF475569),
    outline = Color(0xFFE2E8F0)
)

private val EmeraldDarkColors = darkColorScheme(
    primary = Color(0xFF10B981),
    onPrimary = Color(0xFF022C22),
    primaryContainer = Color(0xFF133B34),
    onPrimaryContainer = Color(0xFF6EE7B7),
    secondary = Color(0xFF60A5FA),
    onSecondary = Color(0xFF0F172A),
    background = Color(0xFF0F172A),
    onBackground = Color(0xFFF8FAFC),
    surface = Color(0xFF1E293B),
    onSurface = Color(0xFFF8FAFC),
    surfaceVariant = Color(0xFF162032),
    onSurfaceVariant = Color(0xFF94A3B8),
    outline = Color(0xFF334155)
)

@Composable
fun BingWallpaperTheme(
    themeMode: AppThemeMode,
    content: @Composable () -> Unit
) {
    val colors = if (themeMode == AppThemeMode.DARK) EmeraldDarkColors else EmeraldLightColors
    MaterialTheme(
        colorScheme = colors,
        content = content
    )
}
