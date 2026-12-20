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
using ImageGlass.Common.Types;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace ImageGlass.Common.Photoing;

/// <summary>
/// Watches one image path, including replacement saves, without changing the photo list.
/// </summary>
internal sealed class CurrentImageFileWatcher : PhDisposable
{
    private readonly Lock _lock = new();
    private readonly SemaphoreSlim _reloadGate = new(1, 1);
    private FileSystemWatcher? _watcher;
    private string? _filePath;
    private Func<string, CancellationToken, Task<bool>>? _reloadAsync;
    private CancellationTokenSource? _pendingReload;


    /// <summary>
    /// Checks whether this path is handled by the current-image watcher.
    /// </summary>
    public bool IsWatching(string? filePath)
    {
        lock (_lock)
        {
            return _watcher is not null && string.Equals(_filePath, filePath,
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        }
    }


    /// <summary>
    /// Changes the watched image and cancels any work queued for the previous path.
    /// </summary>
    public void Watch(string? filePath, Func<string, CancellationToken, Task<bool>> reloadAsync)
    {
        lock (_lock)
        {
            if (IsDisposed || IsWatching(filePath)) return;
            Stop();
            if (string.IsNullOrEmpty(filePath)) return;

            try
            {
                var directory = Path.GetDirectoryName(filePath);
                if (string.IsNullOrEmpty(directory)) return;

                _watcher = new FileSystemWatcher(directory, Path.GetFileName(filePath))
                {
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
                    IncludeSubdirectories = false,
                };
                _filePath = filePath;
                _reloadAsync = reloadAsync;
                _watcher.Changed += FileChanged;
                _watcher.Created += FileChanged;
                _watcher.Deleted += FileChanged;
                _watcher.Renamed += FileChanged;
                _watcher.Error += WatcherError;
                _watcher.EnableRaisingEvents = true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Debug.WriteLine($"❌❌❌ {nameof(CurrentImageFileWatcher)}: {ex.Message}");
                Stop();
            }
        }
    }


    /// <summary>
    /// Stops observing the current image and cancels pending retries.
    /// </summary>
    public void Stop()
    {
        lock (_lock)
        {
            _pendingReload?.Cancel();
            _pendingReload = null;
            _filePath = null;
            _reloadAsync = null;

            if (_watcher is null) return;
            _watcher.Dispose();
            _watcher = null;
        }
    }


    protected override void OnDisposing()
    {
        Stop();
        base.OnDisposing();
    }


    private void FileChanged(object sender, FileSystemEventArgs e) => QueueReload(sender);
    private void WatcherError(object sender, ErrorEventArgs e) => QueueReload(sender);


    private void QueueReload(object sender)
    {
        lock (_lock)
        {
            if (IsDisposed || sender != _watcher || _filePath is null || _reloadAsync is null) return;

            _pendingReload?.Cancel();
            _pendingReload = new();
            _ = ReloadAfterChangeAsync(_filePath, _reloadAsync, _pendingReload);
        }
    }


    private async Task ReloadAfterChangeAsync(string filePath,
        Func<string, CancellationToken, Task<bool>> reloadAsync, CancellationTokenSource cancellation)
    {
        var token = cancellation.Token;
        try
        {
            await Task.Delay(250, token).ConfigureAwait(false);
            await _reloadGate.WaitAsync(token).ConfigureAwait(false);
            try
            {
                for (var attempt = 0; attempt < 8; attempt++)
                {
                    token.ThrowIfCancellationRequested();
                    try
                    {
                        if (await IsFileReadyAsync(filePath, token).ConfigureAwait(false)
                            && await reloadAsync(filePath, token).ConfigureAwait(false)) return;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        // A replacement or a writer holding the file may outlive the debounce.
                    }

                    await Task.Delay(150, token).ConfigureAwait(false);
                }
            }
            finally
            {
                _reloadGate.Release();
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌❌❌ {nameof(CurrentImageFileWatcher)}: {ex.Message}");
        }
        finally
        {
            lock (_lock)
            {
                if (_pendingReload == cancellation) _pendingReload = null;
                cancellation.Dispose();
            }
        }
    }


    internal static async Task<bool> IsFileReadyAsync(string filePath, CancellationToken token)
    {
        var before = new FileInfo(filePath);
        var length = before.Length;
        var writeTime = before.LastWriteTimeUtc;
        if (length == 0) return false;

        await Task.Delay(100, token).ConfigureAwait(false);

        // Deny active writers while probing, but allow atomic replacement of the path.
        using var input = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        return input.Length == length && File.GetLastWriteTimeUtc(filePath) == writeTime;
    }
}
