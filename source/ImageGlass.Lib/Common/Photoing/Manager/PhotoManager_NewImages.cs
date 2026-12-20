/*
ImageGlass - A Fast, Seamless Photo Viewer
Copyright (C) 2010 - 2027 DUONG DIEU PHAP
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
using D2Phap.FileWatcherEx;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ImageGlass.Common.Photoing;

public partial class PhotoManager
{
    private volatile FileSystemWatcher? _newImages;
    private readonly Dictionary<string, (CancellationTokenSource Source, long Order)> _pendingImages = new(StringComparer.OrdinalIgnoreCase);
    private long _arrivalOrder;
    private long _latestReadyOrder;
    private readonly Dictionary<string, long> _pendingDeletes = new(StringComparer.OrdinalIgnoreCase);
    private DispatcherTimer? _deleteTimer;


    /// <summary>
    /// Follows the displayed folder without changing the selection or sorting the gallery.
    /// </summary>
    internal void WatchNewImages(string? directory)
    {
        if (_newImages?.Path == directory) return;

        _newImages?.Dispose();
        _newImages = null;
        _deleteTimer?.Stop();
        _pendingDeletes.Clear();
        if (_pendingImages.Count > 0)
        {
            foreach (var pending in _pendingImages.Values.ToArray()) pending.Source.Cancel();
        }
        _pendingImages.Clear();
        if (string.IsNullOrEmpty(directory) || IsDisposed) return;

        try
        {
            _newImages = new FileSystemWatcher(directory)
            {
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite,
            };
            _newImages.Created += NewImageChanged;
            _newImages.Deleted += NewImageChanged;
            _newImages.Renamed += NewImageChanged;
            _newImages.Changed += NewImageChanged;
            _newImages.EnableRaisingEvents = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            _newImages?.Dispose();
            _newImages = null;
            Debug.WriteLine(ex.Message);
        }
    }


    private bool GalleryWatcherCovers(string directory)
    {
        var root = FileWatcherFolderPath;
        if (string.IsNullOrEmpty(root)) return false;

        var relative = Path.GetRelativePath(root, directory);
        return relative == "." || (_fileWatcher.IncludeSubdirectories && !Path.IsPathRooted(relative)
            && relative != ".." && !relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
    }


    private void NewImageChanged(object sender, FileSystemEventArgs e)
    {
        var path = e.FullPath;
        if (e.ChangeType == WatcherChangeTypes.Changed && IndexOf(path) >= 0) return;

        Dispatcher.UIThread.Post(() =>
        {
            if (sender != _newImages) return;
            if (e is RenamedEventArgs renamed) QueueMissingImage(renamed.OldFullPath);
            if (e.ChangeType == WatcherChangeTypes.Deleted)
            {
                QueueMissingImage(path);
                return;
            }

            _pendingDeletes.Remove(path);
            if (IndexOf(path) >= 0 || !IsSupportedFile(path)
                || GalleryWatcherCovers(_newImages.Path) || CurrentImageWatcher.IsWatching(path)) return;

            // Repeated writes to a pending file do not make it a newer arrival.
            var order = ++_arrivalOrder;
            if (_pendingImages.Remove(path, out var previous))
            {
                previous.Source.Cancel();
                order = previous.Order;
            }
            var pending = new CancellationTokenSource();
            _pendingImages[path] = (pending, order);
            _ = AppendWhenReadyAsync(path, pending, order);
        });
    }


    private bool WatchesImageFolder(string path)
    {
        var watcher = _newImages;
        return watcher is not null && string.Equals(watcher.Path, Path.GetDirectoryName(path),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }


    private void QueueMissingImage(string path)
    {
        if (_pendingImages.Remove(path, out var pending)) pending.Source.Cancel();
        if (IndexOf(path) < 0) return;

        // Editors may remove the target before renaming a temporary file into place.
        _pendingDeletes[path] = Environment.TickCount64 + 2000;
        if (_deleteTimer is null)
        {
            _deleteTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            _deleteTimer.Tick += (_, _) => ConfirmMissingImages();
        }
        _deleteTimer.Start();
    }


    private void ConfirmMissingImages()
    {
        var now = Environment.TickCount64;
        var missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (path, deadline) in _pendingDeletes)
        {
            if (deadline > now) continue;
            _pendingDeletes.Remove(path);
            if (IndexOf(path) < 0) continue;

            try
            {
                _ = File.GetAttributes(path);
            }
            catch (FileNotFoundException)
            {
                missing.Add(path);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        if (_pendingDeletes.Count == 0) _deleteTimer?.Stop();
        if (missing.Count > 0) RemoveDeletedImages(missing);
    }


    private async Task AppendWhenReadyAsync(string path, CancellationTokenSource pending, long order)
    {
        var token = pending.Token;
        try
        {
            await Task.Delay(250, token);
            for (var attempt = 0; attempt < 8; attempt++)
            {
                try
                {
                    if (await Task.Run(() => CurrentImageFileWatcher.IsFileReadyAsync(path, token), token))
                    {
                        token.ThrowIfCancellationRequested();
                        if (_newImages is null || GalleryWatcherCovers(_newImages.Path)
                            || BHelper.IsPathSkippedByAttributes(path, Core.Config.EnableHiddenImagesLoading)
                            || !File.Exists(path) || CurrentImageWatcher.IsWatching(path)) return;

                        bool wasEmpty;
                        lock (_lock)
                        {
                            if (IndexOf(path) >= 0) return;
                            wasEmpty = Count == 0;
                            Add(path);
                        }

                        var newest = order > _latestReadyOrder;
                        if (newest) _latestReadyOrder = order;
                        if (wasEmpty || (newest && Core.Config.FollowNewestImage))
                        {
                            FileWatcherChanged?.Invoke(this, new FileWatcherChangedEventArgs(ChangeType.CREATED, [path]));
                        }
                        return;
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // The producer may still hold the file open.
                }

                await Task.Delay(150, token);
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            if (_pendingImages.GetValueOrDefault(path).Source == pending) _pendingImages.Remove(path);
            pending.Dispose();
        }
    }
}
