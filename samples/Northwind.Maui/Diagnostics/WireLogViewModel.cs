// Licensed under the MIT license. See license.txt file in the project root for license information.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Northwind.Client.Wire;

namespace Northwind.Maui.Diagnostics;

internal sealed partial class WireLogViewModel : ObservableObject, IDisposable
{
    private readonly WireLog _log;
    private readonly IDispatcher _dispatcher;
    private readonly ObservableCollection<WireLogItem> _entries = [];
    private int _count;
    private bool _disposed;

    internal WireLogViewModel(WireLog log, IDispatcher dispatcher)
    {
        _log = log;
        _dispatcher = dispatcher;
        Entries = new ReadOnlyObservableCollection<WireLogItem>(_entries);
        _log.Changed += OnLogChanged;
        Refresh();
    }

    public ReadOnlyObservableCollection<WireLogItem> Entries { get; }
    public string CountText => $"{_count} round trip{(_count == 1 ? "" : "s")}";
    public bool IsEmpty => _entries.Count == 0;

    [RelayCommand]
    private void Clear() => _log.Clear();

    public void Dispose()
    {
        _disposed = true;
        _log.Changed -= OnLogChanged;
    }

    private void OnLogChanged()
    {
        _dispatcher.Dispatch(Refresh);
    }

    private void Refresh()
    {
        if (_disposed)
        {
            return;
        }

        int count = _log.Sequence;
        bool wasEmpty = IsEmpty;
        IReadOnlyList<WireEntry> current = _log.Entries;
        // Keep surviving rows so their expanded details remain open.
        while (_entries.Count > 0 && (current.Count == 0 || _entries[^1].Entry.Sequence < current[^1].Sequence))
        {
            _entries.RemoveAt(_entries.Count - 1);
        }

        for (int i = 0; i < current.Count; i++)
        {
            if (i == _entries.Count || _entries[i].Entry.Sequence != current[i].Sequence)
            {
                _entries.Insert(i, new WireLogItem(current[i]));
            }
        }

        if (count != _count)
        {
            _count = count;
            OnPropertyChanged(nameof(CountText));
        }

        if (wasEmpty != IsEmpty)
        {
            OnPropertyChanged(nameof(IsEmpty));
        }
    }
}

internal sealed partial class WireLogItem(WireEntry entry) : ObservableObject
{
    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    public WireEntry Entry { get; } = entry;
    public bool HasBeenExpanded { get; private set; }
    public bool HasFault => Entry.Fault is not null;
    public bool HasResponse => Entry.ResponsePayload.Length > 0;
    public string Operation => $"{Entry.OperationIcon} {Entry.Operation}{(HasFault ? " ⚠️" : "")}";
    public string Duration => $"{Entry.Duration.TotalMilliseconds:F0} ms";
    public string Description => $"#{Entry.Sequence}, {Entry.Operation}, {Duration}{(HasFault ? ", fault" : "")}";
    public string ByteCounts => $"{Entry.RequestBytes:N0} B out · {Entry.ResponseBytes:N0} B in";

    partial void OnIsExpandedChanged(bool value)
    {
        if (value && !HasBeenExpanded)
        {
            HasBeenExpanded = true;
            OnPropertyChanged(nameof(HasBeenExpanded));
        }
    }
}
