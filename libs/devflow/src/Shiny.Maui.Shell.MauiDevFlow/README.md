# Shiny.Maui.Shell.MauiDevFlow

A [DevFlow](https://github.com/dotnet/maui-labs) plugin for
[Shiny.Maui.Shell](https://shinylib.net/client/mauishell/). While a .NET MAUI app runs, the
`maui devflow` CLI, MCP clients and the DevFlow Inspector can see where the app is (route, navigation
stack, each page's ViewModel and its values), list the routes it can go to, navigate it by route with
typed parameters, follow every navigation with its redirects and cancellations, and answer the app's
dialogs.

```csharp
#if DEBUG
builder.Services.AddShinyMauiShellDevFlow(); // after UseShinyShell
builder.AddMauiDevFlowAgent();
#endif
```

| Tool | |
|---|---|
| `status` | Shell location, current page and ViewModel, whether a navigation is in progress, the last destination, open dialogs, and what the plugin can see |
| `stack` | The navigation stack and modal stack: page, route, title, ViewModel type and its public property values (cut to size; commands left out) |
| `routes` | Routes mapped with Shiny (page, ViewModel, and description and parameters with generated route info), the tabs and flyout items in AppShell with the URI for each, app link templates and shortcuts |
| `navigate` | Navigates by route through `INavigator`, with `args` the ViewModel receives as navigation parameters; `root=true` resets the stack (changes app state) |
| `go_back` | Goes back `count` pages (changes app state) |
| `pop_to_root` | Returns to the root of the current tab (changes app state) |
| `dialogs` | Dialogs open through `IDialogs`, with their buttons |
| `simulate_dialogs` | Turns dialog simulation on or off: dialogs show nothing and wait for `answer_dialog` (changes app state) |
| `answer_dialog` | Answers a simulated alert, confirm, prompt or action sheet; the app's code continues with the answer (changes app state) |
| `clear` | Empties the plugin's event feed |

The `navigation` stream has one event per step:

- `call` and `completed`: a call on `INavigator` (including a fluent builder's `Navigate`, `ShowDialog`,
  `SwitchShell` and tab badges) and how it ended: `ok`, `cancelled` (an interceptor or the page's
  `INavigationConfirmation` said no), `error` with the exception, or `aborted`. `source` is `app` or
  `plugin`.
- `intercepting`: a destination reached Shiny's interceptor chain. This includes navigation the app's code
  did not start: tab and flyout taps, the back button, app links and shortcuts.
- `redirected`: an interceptor sent the navigation elsewhere; `redirectedFrom` is the destination it
  replaced and `redirectCount` how many redirects so far.
- `navigating` and `navigated`: Shiny's own `INavigator` events, with the parameters, the ViewModel and
  the time between them.
- `dialog` and `dialog_closed`: an `IDialogs` call, with its text and the answer.

```bash
maui devflow extensions watch org.shiny.shell navigation
maui devflow extensions call org.shiny.shell navigate '{"route":"details","args":{"ProductId":42}}'
```

MCP tools: `ext_shell_status`, `ext_shell_stack`, `ext_shell_routes`, `ext_shell_navigate`,
`ext_shell_go_back`, `ext_shell_pop_to_root`, `ext_shell_dialogs`, `ext_shell_simulate_dialogs`,
`ext_shell_answer_dialog`, `ext_shell_clear`, `ext_shell_navigation_events`.

Parameters and dialog text are included, each value cut to 512 characters. Turn that off with
`AddShinyMauiShellDevFlow(o => o.CaptureParameters = false)`.

## Route descriptions and typed parameters

The source generator writes route descriptions and `[ShellProperty]` parameters into the app's own
assembly, where the plugin can't see them. When the app opts in with
`<ShinyMauiShell_GenerateAiExtensions>true</ShinyMauiShell_GenerateAiExtensions>`, pass them on:

```csharp
builder.Services.AddShinyMauiShellDevFlow(o => o.RouteInfo = nav => nav.GetGeneratedRouteInfo());
```

`routes` then includes each route's description and parameters, and `navigate` converts `args` to each
parameter's declared type (so `"42"` reaches an `int` property as `42`) and passes it under the declared
name whatever its case. Without it, strings, numbers and booleans are passed as JSON gives them.

## Dialogs an agent can answer

Native alerts can't be pressed from code. With simulation on (`simulate_dialogs`, or
`o.SimulateDialogs = true` for simulator builds), `IDialogs.Alert`, `Confirm`, `Prompt` and `ActionSheet`
show nothing; each waits until `answer_dialog` answers it, then returns that answer to the app. Dialogs
shown while simulation is off appear on screen as usual and are listed by `dialogs`, but only the user can
answer them.

## How it records

- `AddShinyMauiShellDevFlow` wraps the registered `INavigator` and `IDialogs` (neither has optional
  interfaces, so the wrappers hide nothing), and creates the navigator at app start so its events are heard
  from the first navigation. The unwrapped services are `DevFlowNavigator.Inner` and `DevFlowDialogs.Inner`.
  Call it after `UseShinyShell`: called before, there is nothing to wrap, so the plugin only subscribes to
  the navigator's events, can't simulate dialogs, and `status` says so.
- It adds an `INavigationInterceptor` with `Order = int.MinValue` that records and always continues. It
  runs first, and a redirect reruns the chain, so it sees every destination and every redirect.
- Tools that touch Shell run on the main thread through Shiny's `IMainThread`.

**Side effect of the interceptor.** Shiny skips its interceptor pipeline in an app that registers none. With
the plugin's interceptor registered, an app with no interceptors of its own now runs it: Shiny takes a
Shell deferral for tab, flyout and back navigation (released at once, since the plugin's interceptor
completes synchronously), and resolves the destination ViewModel before `NavigateTo(route)` instead of
when Shell builds the page. Apps that already have interceptors see no difference. Turn it off with
`o.ObserveInterceptors = false`; the feed then has no `intercepting` or `redirected` events.

## What the plugin can't see

| Gap | Why | Upstream change that would fix it |
|---|---|---|
| Whether a tab, flyout or back button navigation completed or was cancelled | Shiny raises `Navigating` and `Navigated` only for navigation it performs; Shell-driven navigation reaches only the interceptor chain | mauishell: raise `Navigating`/`Navigated` for Shell-driven navigation too, or a navigation observer (or `ActivitySource`) on `NavigationInterceptorPipeline` that reports each outcome |
| Which interceptor cancelled or redirected | The pipeline only logs it | mauishell: the same observer, carrying the interceptor type |
| Routes when the app doesn't pass `RouteInfo` | `ShinyAppBuilder`'s route map is private; the plugin finds routes by asking it about each transient type in the app's services, and gets no descriptions or parameters | mauishell: an `IGeneratedRouteProvider` registered by `AddGeneratedMaps()`, and a public read of the route map |
| Calls, outcomes and durations of app link and shortcut navigation | Shiny's routers call its navigator class directly, past the `INavigator` wrapper (they still show as `intercepting`, `navigating` and `navigated`) | mauishell: the navigation observer above |
| Answering a native dialog, or a `ShowDialog` ViewModel dialog | Only simulated `IDialogs` calls can be answered; `ShowDialog` is recorded as a call with its outcome | mauishell: a dialog presenter hook that reports presented dialogs and can complete them |
| Tab badge values | `ShellTabBadgeManager` keeps them private; the plugin only records badge calls made through `INavigator` | mauishell: a public read of the badge values |
| A navigation that never makes a page appear | `Navigated` is raised from page appearing, so `status` shows it as pending until the next navigation | mauishell: the navigation observer above |
