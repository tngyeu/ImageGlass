/*
ImageGlass - A Fast, Seamless Photo Viewer
Copyright (C) 2010 - 2026 DUONG DIEU PHAP
Project homepage: https://imageglass.org

This program is free software: you can redistribute it and/or modify
it under the terms of the GNU General Public License as published by
the Free Software Foundation, either version 3 of the License, or
(at your option) any later version.

This program is distributed in the hope that it will be useful,
but WITHOUT ANY WARRANTY; without even the implied warranty of
MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
GNU General Public License for more details.

You should have received a copy of the GNU General Public License
along with this program.  If not, see <https://www.gnu.org/licenses/>.
*/
using Avalonia.Threading;
using ImageGlass.Common.Photoing;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ImageGlass.Common.Windows;

public partial class MainWindowView
{
    /// <summary>
    /// Follows navigation and explicit in-app renames without changing the gallery.
    /// </summary>
    internal void WatchCurrentImage(Photo? photo)
    {
        Core.Photos.CurrentImageWatcher.Watch(photo?.FilePath, ReloadCurrentImageAsync);
        Core.Photos.WatchNewImages(photo?.DirPath);
    }


    private async Task<bool> ReloadCurrentImageAsync(string filePath, CancellationToken token)
    {
        return await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            if (token.IsCancellationRequested || !IsLoaded) return true;

            var photo = PART_Viewer.Photo;
            if (Core.IsBusy || photo is null || photo.IsDisposed
                || !Core.Photos.CurrentImageWatcher.IsWatching(photo.FilePath)
                || !string.Equals(photo.FilePath, filePath, StringComparison.OrdinalIgnoreCase)
                || photo.State != PhotoState.Loaded) return false;

            ThumbnailDiskCache.Invalidate(filePath);
            await PART_Viewer.SetPhotoAsync(photo, new PhotoLoadingOptions
            {
                ResetZoom = false,
                UseCache = false,
                Channels = Core.ColorChannels,
            });

            if (token.IsCancellationRequested || PART_Viewer.Photo != photo) return true;
            if (photo.Error is not null) return false;

            var index = Core.Photos.IndexOf(filePath);
            if (index >= 0) PART_Gallery.LoadThumbnail(index, false);
            return true;
        });
    }
}
