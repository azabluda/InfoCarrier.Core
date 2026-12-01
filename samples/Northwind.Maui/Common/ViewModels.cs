// Licensed under the MIT license. See license.txt file in the project root for license information.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Northwind.Shared;

namespace Northwind.Maui;

internal abstract class SampleViewModel(IDbContextFactory<NorthwindContext> contexts) : ObservableObject, IAsyncDisposable
{
    private readonly CancellationTokenSource _lifetime = new();
    private Task _operation = Task.CompletedTask;
    private Task? _disposal;
    private bool _busy;
    private string? _status;

    protected IDbContextFactory<NorthwindContext> Contexts { get; } = contexts;
    public bool Busy
    {
        get => _busy;
        private set
        {
            if (SetProperty(ref _busy, value))
            {
                OnBusyChanged();
            }
        }
    }

    public string? Status { get => _status; protected set => SetProperty(ref _status, value); }

    public abstract Task OpenAsync();

    protected virtual void OnBusyChanged() { }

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

internal interface IPagedViewModel
{
    string PageText { get; }
    IAsyncRelayCommand FirstCommand { get; }
    IAsyncRelayCommand PreviousCommand { get; }
    IAsyncRelayCommand NextCommand { get; }
    IAsyncRelayCommand LastCommand { get; }
}

internal abstract partial class PagedViewModel<T>(IDbContextFactory<NorthwindContext> contexts) : SampleViewModel(contexts), IPagedViewModel
{
    protected const int PageSize = 12;
    private int _page;
    private int _total;
    private IReadOnlyList<T> _rows = [];

    public IReadOnlyList<T> Rows => _rows;
    public string PageText => $"{_total:N0} {(_total == 1 ? "row" : "rows")} · Page {_page + 1} of {Math.Max(1, (_total + PageSize - 1) / PageSize)}";
    private bool CanGoBack => !Busy && _page > 0;
    private bool CanGoForward => !Busy && (_page + 1) * PageSize < _total;
    public int SortColumn { get; private set; }
    public bool Descending { get; private set; }

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private Task FirstAsync() => CanGoBack ? RunAsync(token => LoadAsync(0, SortColumn, Descending, token)) : Task.CompletedTask;

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private Task PreviousAsync() => CanGoBack ? RunAsync(token => LoadAsync(_page - 1, SortColumn, Descending, token)) : Task.CompletedTask;

    [RelayCommand(CanExecute = nameof(CanGoForward))]
    private Task NextAsync() => CanGoForward ? RunAsync(token => LoadAsync(_page + 1, SortColumn, Descending, token)) : Task.CompletedTask;

    [RelayCommand(CanExecute = nameof(CanGoForward))]
    private Task LastAsync() => CanGoForward ? RunAsync(token => LoadAsync((_total - 1) / PageSize, SortColumn, Descending, token)) : Task.CompletedTask;

    public Task SortAsync(int column, bool descending) => RunAsync(token => LoadAsync(0, column, descending, token));

    protected abstract Task LoadAsync(int page, int sort, bool descending, CancellationToken token);

    protected void UpdatePage(IReadOnlyList<T> rows, int total, int page, int sort, bool descending)
    {
        _rows = rows;
        _total = total;
        _page = page;
        SortColumn = sort;
        Descending = descending;
        OnPropertyChanged(nameof(Rows));
        OnPropertyChanged(nameof(PageText));
        RefreshPagerCommands();
    }

    protected override void OnBusyChanged() => RefreshPagerCommands();

    private void RefreshPagerCommands()
    {
        FirstCommand.NotifyCanExecuteChanged();
        PreviousCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();
        LastCommand.NotifyCanExecuteChanged();
    }

    protected static IOrderedQueryable<TEntity> Ordered<TEntity, TKey>(IQueryable<TEntity> query,
        System.Linq.Expressions.Expression<Func<TEntity, TKey>> key, bool descending) =>
        descending ? query.OrderByDescending(key) : query.OrderBy(key);
}
