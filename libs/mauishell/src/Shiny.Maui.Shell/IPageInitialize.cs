namespace Shiny;

/// <summary>
/// Implemented by a ViewModel that loads its data asynchronously, once, when its page first appears.
/// </summary>
/// <remarks>
/// <see cref="IPageLifecycleAware.OnAppearing"/> is synchronous and fires every time the page comes
/// back into view - returning from a pushed page, switching back to a tab. <see cref="OnInitialize"/>
/// is the hook for "load my data": it runs once per ViewModel instance, after navigation has bound
/// the ViewModel and applied its <c>[ShellProperty]</c> values, and immediately before the first
/// <see cref="IPageLifecycleAware.OnAppearing"/>.
///
/// <para>
/// The <see cref="CancellationToken"/> is cancelled when the page leaves the navigation stack (the
/// user goes back while the load is still running) or the ViewModel is disposed, so pass it on to
/// every awaited call. Cancellation is expected and is not logged; any other exception is logged and
/// does not crash the app. Navigation does not wait for this method - the page is already showing
/// while it runs, so bind an <c>IsBusy</c> flag if the user should see that it is loading.
/// </para>
/// <code>
/// public partial class OrderViewModel(IOrderService orders) : ObservableObject, IPageInitialize
/// {
///     [ShellProperty] public int OrderId { get; set; }
///     [ObservableProperty] Order? order;
///
///     public async Task OnInitialize(CancellationToken cancellationToken)
///         => this.Order = await orders.Get(this.OrderId, cancellationToken);
/// }
/// </code>
/// </remarks>
public interface IPageInitialize
{
    /// <summary>
    /// Runs once, the first time the ViewModel's page appears.
    /// </summary>
    /// <param name="cancellationToken">Cancelled when the page is removed from the navigation stack.</param>
    Task OnInitialize(CancellationToken cancellationToken);
}
