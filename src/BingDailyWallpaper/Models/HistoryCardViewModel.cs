using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BingDailyWallpaper.Services;

namespace BingDailyWallpaper.Models;

public sealed class HistoryCardViewModel : INotifyPropertyChanged
{
    private bool _isCurrentWallpaper;
    private ImageSource? _thumbnail;

    public WallpaperMetadata Metadata { get; }

    public string Title => Metadata.DisplayTitle;

    public string Date => Metadata.Date;

    public string Region => Metadata.Region;

    public string ResolutionBadge => Metadata.ResolutionBadge;

    public string Copyright => string.IsNullOrWhiteSpace(Metadata.DisplayCopyright)
        ? LocalizationService.Get("Loc_LocalSavedCaption")
        : Metadata.DisplayCopyright;

    public bool IsCurrentWallpaper
    {
        get => _isCurrentWallpaper;
        set
        {
            if (_isCurrentWallpaper != value)
            {
                _isCurrentWallpaper = value;
                OnPropertyChanged();
            }
        }
    }

    public ImageSource? Thumbnail
    {
        get => _thumbnail;
        private set
        {
            _thumbnail = value;
            OnPropertyChanged();
        }
    }

    public HistoryCardViewModel(WallpaperMetadata metadata, bool isCurrent)
    {
        Metadata = metadata;
        _isCurrentWallpaper = isCurrent;
    }

    public void LoadThumbnailAsync()
    {
        var path = Metadata.Has1080PFile ? Metadata.LocalPath1080P : Metadata.PreferredLocalPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;

        Task.Run(() =>
        {
            try
            {
                var bmp = new BitmapImage();
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.DecodePixelWidth = 380;
                    bmp.StreamSource = fs;
                    bmp.EndInit();
                }
                bmp.Freeze();

                System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
                {
                    Thumbnail = bmp;
                });
            }
            catch
            {
            }
        });
    }

    public static BitmapImage? LoadFullPreviewNoLock(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return null;

        try
        {
            var bmp = new BitmapImage();
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.DecodePixelWidth = 1600;
                bmp.StreamSource = fs;
                bmp.EndInit();
            }
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
