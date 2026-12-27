using System.Collections.ObjectModel;
using Shiny;

namespace Sample;

[ShellMap<LifecycleDemoPage>]
public partial class LifecycleDemoViewModel(INavigator navigator, IDialogs dialogs)
    : ObservableObject, IPageInitialize, IPageLifecycleAware, INavigationAware, INavigationConfirmation, IDisposable
{
    public ObservableCollection<string> Events { get; } = [];

    [ObservableProperty] bool isBusy;

    // Runs once, the first time the page appears - not again when you come back from Push Detail.
    // Go back while it is still "loading" and the token is cancelled.
    public async Task OnInitialize(CancellationToken cancellationToken)
    {
        this.Log("OnInitialize started (2s load)");
        this.IsBusy = true;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
            this.Log("OnInitialize finished");
        }
        catch (OperationCanceledException)
        {
            // only visible in the debug log - the page is already gone
            System.Diagnostics.Debug.WriteLine("LifecycleDemoViewModel.OnInitialize cancelled");
            throw;
        }
        finally
        {
            this.IsBusy = false;
        }
    }

    void Log(string message) => Events.Add($"[{DateTime.Now:HH:mm:ss}] {message}");

    public void OnAppearing() => this.Log("OnAppearing");
    public void OnDisappearing() => this.Log("OnDisappearing");

    public void OnNavigatingFrom(IDictionary<string, object> parameters)
    {
        this.Log($"OnNavigatingFrom (params: {parameters.Count})");
        parameters["FromLifecycle"] = "true";
    }

    public async Task<bool> CanNavigate()
    {
        this.Log("CanNavigate called");
        return await dialogs.Confirm("Leave?", "Allow navigation away from Lifecycle page?");
    }

    public void Dispose() => this.Log("Dispose");

    [RelayCommand]
    Task PushDetail() => navigator.NavigateTo<DetailViewModel>(
        x => x.Text = "From Lifecycle"
    );

    [RelayCommand]
    void Clear() => Events.Clear();
}
