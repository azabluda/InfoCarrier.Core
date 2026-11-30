// Licensed under the MIT license. See license.txt file in the project root for license information.

using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Northwind.Shared;

namespace Northwind.Maui;

internal abstract class ViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Notify([CallerMemberName] string? property = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? property = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        Notify(property);
        return true;
    }
}

internal abstract class SampleViewModel(IDbContextFactory<NorthwindContext> contexts) : ViewModel, IAsyncDisposable
{
    private readonly CancellationTokenSource _lifetime = new();
    private Task _operation = Task.CompletedTask;
    private Task? _disposal;
    private bool _busy;
    private string? _status;

    protected IDbContextFactory<NorthwindContext> Contexts { get; } = contexts;
    public bool Busy { get => _busy; private set => Set(ref _busy, value); }
    public string? Status { get => _status; protected set => Set(ref _status, value); }

    protected Task RunAsync(Func<CancellationToken, Task> action)
    {
        if (Busy || _lifetime.IsCancellationRequested)
        {
            return _operation;
        }

        Busy = true;
        _operation = ExecuteAsync(action);
        return _operation;
    }

    private async Task ExecuteAsync(Func<CancellationToken, Task> action)
    {
        try
        {
            Status = null;
            await action(_lifetime.Token);
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            Status = exception.GetBaseException().Message;
        }
        finally
        {
            Busy = false;
        }
    }

    public ValueTask DisposeAsync() => new(_disposal ??= CloseAsync());

    private async Task CloseAsync()
    {
        await _lifetime.CancelAsync();
        await _operation;
        _lifetime.Dispose();
        await ReleaseAsync();
    }

    protected virtual ValueTask ReleaseAsync() => ValueTask.CompletedTask;
}

internal abstract class PagedViewModel<T>(IDbContextFactory<NorthwindContext> contexts) : SampleViewModel(contexts)
{
    protected const int PageSize = 12;
    private int _page;
    private int _total;
    private IReadOnlyList<T> _rows = [];

    public IReadOnlyList<T> Rows => _rows;
    public string PageText => $"{_total:N0} {(_total == 1 ? "row" : "rows")} · Page {_page + 1} of {Math.Max(1, (_total + PageSize - 1) / PageSize)}";
    public bool HasPrevious => _page > 0;
    public bool HasNext => (_page + 1) * PageSize < _total;
    public int SortColumn { get; private set; }
    public bool Descending { get; private set; }

    public Task FirstAsync() => HasPrevious ? RunAsync(token => LoadAsync(0, SortColumn, Descending, token)) : Task.CompletedTask;
    public Task PreviousAsync() => HasPrevious ? RunAsync(token => LoadAsync(_page - 1, SortColumn, Descending, token)) : Task.CompletedTask;
    public Task NextAsync() => HasNext ? RunAsync(token => LoadAsync(_page + 1, SortColumn, Descending, token)) : Task.CompletedTask;
    public Task LastAsync() => HasNext ? RunAsync(token => LoadAsync((_total - 1) / PageSize, SortColumn, Descending, token)) : Task.CompletedTask;
    public Task SortAsync(int column, bool descending) => RunAsync(token => LoadAsync(0, column, descending, token));

    protected abstract Task LoadAsync(int page, int sort, bool descending, CancellationToken token);

    protected void UpdatePage(IReadOnlyList<T> rows, int total, int page, int sort, bool descending)
    {
        _rows = rows;
        _total = total;
        _page = page;
        SortColumn = sort;
        Descending = descending;
        Notify(nameof(Rows));
        Notify(nameof(PageText));
        Notify(nameof(HasNext));
        Notify(nameof(HasPrevious));
    }

    protected static IOrderedQueryable<TEntity> Ordered<TEntity, TKey>(IQueryable<TEntity> query,
        System.Linq.Expressions.Expression<Func<TEntity, TKey>> key, bool descending) =>
        descending ? query.OrderByDescending(key) : query.OrderBy(key);
}
