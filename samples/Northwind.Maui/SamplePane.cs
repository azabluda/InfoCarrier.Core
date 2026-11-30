// Licensed under the MIT license. See license.txt file in the project root for license information.

namespace Northwind.Maui;

internal abstract class SamplePane : ContentView
{
    private readonly CancellationTokenSource _lifetime = new();
    private readonly Label _status = NorthwindUi.Text(size: 13, muted: true);
    private Task _running = Task.CompletedTask;
    private Task? _closing;
    private bool _busy;
    private bool _error;

    protected SamplePane(string title, string description)
    {
        var heading = NorthwindUi.Text(title, 28, bold: true);
        SemanticProperties.SetHeadingLevel(heading, SemanticHeadingLevel.Level1);
        Body = new VerticalStackLayout { Spacing = 14, Padding = new Thickness(24, 20) };
        Body.Add(heading);
        Body.Add(NorthwindUi.Text(description, muted: true));

        var layout = new Grid
        {
            RowDefinitions = { new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto) },
        };
        layout.Add(new ScrollView { Content = Body }, 0, 0);
        _status.Margin = new Thickness(24, 6, 24, 10);
        _status.IsVisible = false;
        layout.Add(_status, 0, 1);
        Content = layout;
    }

    protected VerticalStackLayout Body { get; }

    internal abstract Task OpenAsync();

    internal Task CloseAsync() => _closing ??= CloseCoreAsync();

    protected Task RunAsync(Func<CancellationToken, Task> action, bool showBusy = true)
    {
        if (!_busy && !_lifetime.IsCancellationRequested)
        {
            _running = ExecuteAsync(action, showBusy);
        }

        return _running;
    }

    protected void ShowStatus(string message)
    {
        _status.Text = message;
        _status.IsVisible = message.Length > 0;
        _error = false;
    }

    protected virtual ValueTask ReleaseAsync() => ValueTask.CompletedTask;

    private async Task ExecuteAsync(Func<CancellationToken, Task> action, bool showBusy)
    {
        _busy = true;
        if (showBusy)
        {
            IsEnabled = false;
            ShowStatus("Working…");
        }

        try
        {
            await action(_lifetime.Token);
            if (_error || _status.Text == "Working…")
            {
                ShowStatus("");
            }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            ShowStatus(exception.Message);
            _error = true;
        }
        finally
        {
            _busy = false;
            if (showBusy)
            {
                IsEnabled = true;
            }
        }
    }

    private async Task CloseCoreAsync()
    {
        await _lifetime.CancelAsync();
        await _running;
        await ReleaseAsync();
        _lifetime.Dispose();
    }
}
