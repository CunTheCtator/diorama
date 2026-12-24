using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace Diorama;

public sealed class FolderWatcher : IDisposable
{
    private const int MillisecondsBetweenScans = 300;

    private readonly string _directory;
    private readonly Timer _timer;
    private readonly object _lock = new();
    private readonly HashSet<string> _changes = new();

    private Dictionary<string, FileState> _knownFiles;
    private Dictionary<string, FileState> _lastScan;
    private bool _isDisposed;

    public FolderWatcher(string directory)
    {
        _directory = directory;
        _knownFiles = _lastScan = Scan();
        _timer = new Timer(_ => FindChanges(), null, MillisecondsBetweenScans, Timeout.Infinite);
    }

    public IReadOnlyCollection<string> TakeChanges()
    {
        lock (_lock)
        {
            string[] changes = _changes.ToArray();
            _changes.Clear();
            return changes;
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _isDisposed = true;
            _timer.Dispose();
        }
    }

    private void FindChanges()
    {
        Dictionary<string, FileState> scan = null;

        try
        {
            scan = Scan();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }

        lock (_lock)
        {
            if (_isDisposed)
                return;

            if (scan is not null)
            {
                if (FindDifferences(_lastScan, scan).Count == 0)
                {
                    _changes.UnionWith(FindDifferences(_knownFiles, scan));
                    _knownFiles = scan;
                }

                _lastScan = scan;
            }

            _timer.Change(MillisecondsBetweenScans, Timeout.Infinite);
        }
    }

    private Dictionary<string, FileState> Scan()
    {
        var directory = new DirectoryInfo(_directory);

        if (!directory.Exists)
            return new Dictionary<string, FileState>();

        return directory.EnumerateFiles("*", SearchOption.AllDirectories)
            .Where(file => !file.Name.StartsWith('.') && file.Extension != ".cs")
            .ToDictionary(
                file => Path.GetRelativePath(_directory, file.FullName).Replace('\\', '/'),
                file => new FileState(file.LastWriteTimeUtc, file.Length)
            );
    }

    private static HashSet<string> FindDifferences(
        Dictionary<string, FileState> before, Dictionary<string, FileState> after)
    {
        return before.Except(after).Concat(after.Except(before)).Select(file => file.Key).ToHashSet();
    }

    private readonly record struct FileState(DateTime ChangedAt, long Length);
}
