using Shiny;

namespace Sample;

[ShellMap<NavigationDemoPage>]
public partial class NavigationDemoViewModel(
    INavigator navigator,
    INotificationNavigator notifications
) : ObservableObject, IQueryAttributable, INavigationAware
{
    [ObservableProperty] string arg = "Hello";

    [NotifyPropertyChangedFor(nameof(HasBackResult))]
    [ObservableProperty] string? backResult;
    public bool HasBackResult => !string.IsNullOrWhiteSpace(BackResult);

    [RelayCommand]
    Task PushByRoute() => navigator.NavigateTo(
        nameof(DetailPage),
        args: [("Text", this.Arg)]
    );

    [RelayCommand]
    Task PushByViewModel() => navigator.NavigateTo<DetailViewModel>(
        args: [("Text", this.Arg)]
    );

    [RelayCommand]
    Task PushByViewModelConfigure() => navigator.NavigateTo<DetailViewModel>(
        x => x.Text = $"{this.Arg} (configured)"
    );

    [RelayCommand]
    Task GoBack() => navigator.GoBack();

    // What a push delegate does with a tapped notification's payload - the route form binds the
    // other keys onto DetailViewModel's [ShellProperty] values with the generated route binder.
    [RelayCommand]
    async Task NotificationRoute()
        => this.NotificationResult = (await notifications.Handle(new Dictionary<string, string>
        {
            ["route"] = nameof(DetailPage),
            ["text"] = $"{this.Arg} (from a notification route)",
            ["highlight"] = "3"
        })).ToString();

    // The link form goes through the app link templates - DetailViewModel declares "detail/{text}".
    [RelayCommand]
    async Task NotificationLink()
        => this.NotificationResult = (await notifications.Handle(new Dictionary<string, string>
        {
            ["link"] = $"detail/{Uri.EscapeDataString(this.Arg)}?highlight=7"
        })).ToString();

    [ObservableProperty] string notificationResult = "(none)";

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("BackArg", out var value))
            this.BackResult = value?.ToString();
    }

    public void OnNavigatingFrom(IDictionary<string, object> parameters) { }
}
