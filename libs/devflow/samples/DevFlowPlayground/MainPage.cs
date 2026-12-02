using Shiny.AiConversation;
using Shiny.DocumentDb;
using Shiny.Locations;
using Shiny.Obd;
using Shiny.Obd.Commands;
using Shiny.Mediator;
using Shiny.Notifications;
using Shiny.Speech;
using Microsoft.Maui.Controls.Shapes;

namespace DevFlowPlayground;

public class MainPage : ContentPage
{
    readonly IMediator mediator;
    readonly ISpeechToTextService speech;
    readonly IAiSessionManager sessions;
    readonly INotificationManager notifications;
    readonly IDocumentStore store;
    readonly IGeofenceManager geofences;
    readonly IServiceProvider services;
    readonly Label activity = new() { AutomationId = "Activity", Text = "Delegates: (nothing yet)" };
    readonly Label output = new() { AutomationId = "Output", LineBreakMode = LineBreakMode.WordWrap };
    readonly Label heard = new() { AutomationId = "Heard", Text = "Heard: (nothing yet)" };
    readonly Entry prompt = new() { AutomationId = "Prompt", Placeholder = "Ask the AI (try 'weather')", Text = "What's the weather?" };
    IAiSession? session;

    public MainPage(
        IMediator mediator,
        ISpeechToTextService speech,
        IAiSessionManager sessions,
        INotificationManager notifications,
        IDocumentStore store,
        IGeofenceManager geofences,
        IServiceProvider services)
    {
        this.store = store;
        this.geofences = geofences;
        this.services = services;
        AppActivity.Changed += text => MainThread.BeginInvokeOnMainThread(() => activity.Text = text);
        this.mediator = mediator;
        this.speech = speech;
        this.sessions = sessions;
        this.notifications = notifications;
        Title = "DevFlow Playground";

        // What the app does with recognized speech; DevFlow's simulate_speech arrives here too.
        speech.ResultReceived += (_, result) => MainThread.BeginInvokeOnMainThread(
            () => heard.Text = $"Heard{(result.IsFinal ? "" : " (partial)")}: {result.Text}");

        NavigationPage.SetHasNavigationBar(this, false);
        this.SetAppThemeColor(BackgroundColorProperty, Theme.PageLight, Theme.PageDark);

        cards =
        [
            Card("Mediator", "Requests and commands, recorded with the handler that ran them.", ["org.shiny.mediator"],
                Button("Get forecast", "ForecastButton", GetForecast),
                Button("Get forecast without a city (fails)", "BadForecastButton", () => Run(() => mediator.Request(new GetForecast(""))), primary: false),
                Button("Save a note", "SaveNoteButton", () => Run(() => mediator.Send(new SaveNote($"Note at {DateTime.Now:T}"))))),

            Card("HTTP server", $"A server inside the app on port {MauiProgram.ServerPort}. Calls /hello, /notes/42 and /boom.", ["org.shiny.httpserver"],
                Button("Call the local server", "CallServerButton", CallServer)),

            Card("Speech & AI", "Recognition you can simulate, and a conversation with an offline chat client and a weather tool.", ["org.shiny.speech", "org.shiny.ai"],
                Button("Start listening", "ListenButton", Listen),
                Field(prompt),
                Button("Ask the AI", "AskButton", Ask)),

            Card("Notifications", "Schedules a local notification ten minutes out. A cleanup job is registered too.", ["org.shiny.notifications", "org.shiny.jobs"],
                Button("Schedule a notification", "NotifyButton", Notify)),

            Card("Document database", "SQLite document store - inserts a note and counts them.", ["org.shiny.documentdb"],
                Button("Save a note to the database", "SaveDocButton", SaveDocument)),

            Card("Vehicle (OBD-II)", "The plugin's emulator stands in for an adapter in debug builds.", ["org.shiny.obd"],
                Button("Read engine RPM", "RpmButton", ReadRpm)),

            Card("Locations", "Geofence monitoring. GPS and geofence delegates report to the console.", ["org.shiny.locations", "org.shiny.transfers"],
                Button("Monitor a geofence", "GeofenceButton", MonitorGeofence))
        ];
        console = Console();

        foreach (var card in cards)
            cardGrid.Children.Add(card);

        scrolling.Children.Add(Header());
        scrolling.Children.Add(cardGrid);
        root.Children.Add(new ScrollView { Content = scrolling });
        Content = root;

        SizeChanged += (_, _) => Arrange(Width);
    }

    // --- layout -----------------------------------------------------------------------------------

    readonly IReadOnlyList<View> cards;
    readonly View console;
    readonly Grid root = new();
    // Its own ScrollView, so the pinned console gets the same safe-area inset as the cards
    readonly ScrollView consoleColumn = new();
    readonly VerticalStackLayout scrolling = new() { Padding = new Thickness(24, 28), Spacing = 20 };
    readonly Grid cardGrid = new() { ColumnSpacing = 16, RowSpacing = 16 };
    int arrangedFor = -1;

    /// <summary>
    /// Wide (Mac Catalyst, tablets): the console is pinned in its own column beside the scrolling
    /// cards, so a result shows wherever you are. Narrower: it sits above the cards in the scroll.
    /// </summary>
    void Arrange(double width)
    {
        if (width <= 0)
            return;

        var mode = width >= 1000 ? 2 : width >= 640 ? 1 : 0;
        if (mode == arrangedFor)
            return;
        arrangedFor = mode;

        scrolling.Children.Remove(console);
        consoleColumn.Content = null;
        root.Children.Remove(consoleColumn);
        root.ColumnDefinitions.Clear();
        if (mode == 2)
        {
            root.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            root.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(380)));
            console.Margin = new Thickness(0, 28, 24, 28);
            consoleColumn.Content = console;
            Grid.SetColumn(consoleColumn, 1);
            root.Children.Add(consoleColumn);
        }
        else
        {
            console.Margin = 0;
            scrolling.Children.Insert(1, console);
        }

        var columns = mode == 0 ? 1 : 2;
        cardGrid.ColumnDefinitions.Clear();
        cardGrid.RowDefinitions.Clear();
        for (var c = 0; c < columns; c++)
            cardGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        for (var r = 0; r < (cards.Count + columns - 1) / columns; r++)
            cardGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        for (var i = 0; i < cards.Count; i++)
        {
            Grid.SetColumn((BindableObject)cards[i], i % columns);
            Grid.SetRow((BindableObject)cards[i], i / columns);
        }
    }

    static View Header()
    {
        var title = new Label { Text = "DevFlow Playground", FontSize = 30, FontAttributes = FontAttributes.Bold };
        title.SetAppThemeColor(Label.TextColorProperty, Theme.TextLight, Theme.TextDark);

        var subtitle = new Label
        {
            Text = "Each Shiny library used the way an app would, with its DevFlow plugin attached. Tap here, or drive it from maui devflow and its MCP server.",
            FontSize = 14,
            LineBreakMode = LineBreakMode.WordWrap
        };
        subtitle.SetAppThemeColor(Label.TextColorProperty, Theme.MutedLight, Theme.MutedDark);

        var badge = Tag("debug build · agent attached", accent: true);
        badge.HorizontalOptions = LayoutOptions.Start;

        return new VerticalStackLayout { Spacing = 8, Children = { badge, title, subtitle } };
    }

    static Border Card(string title, string description, string[] extensions, params View[] actions)
    {
        var heading = new Label { Text = title, FontSize = 17, FontAttributes = FontAttributes.Bold, VerticalOptions = LayoutOptions.Center };
        heading.SetAppThemeColor(Label.TextColorProperty, Theme.TextLight, Theme.TextDark);

        var about = new Label { Text = description, FontSize = 13, LineBreakMode = LineBreakMode.WordWrap };
        about.SetAppThemeColor(Label.TextColorProperty, Theme.MutedLight, Theme.MutedDark);

        var tags = new HorizontalStackLayout { Spacing = 6 };
        foreach (var extension in extensions)
            tags.Children.Add(Tag(extension));

        var stack = new VerticalStackLayout { Spacing = 10, Children = { heading, about, tags } };
        var buttons = new VerticalStackLayout { Spacing = 8, Margin = new Thickness(0, 6, 0, 0) };
        foreach (var action in actions)
            buttons.Children.Add(action);
        stack.Children.Add(buttons);

        var card = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = 16 },
            StrokeThickness = 1,
            Padding = 18,
            Content = stack
        };
        card.SetAppThemeColor(BackgroundColorProperty, Theme.CardLight, Theme.CardDark);
        card.SetAppThemeColor(Border.StrokeProperty, Theme.BorderLight, Theme.BorderDark);
        return card;
    }

    View Console()
    {
        var dot = new Ellipse { WidthRequest = 8, HeightRequest = 8, Fill = Theme.Live, VerticalOptions = LayoutOptions.Center };
        var heading = new Label { Text = "Console", FontSize = 15, FontAttributes = FontAttributes.Bold, TextColor = Theme.ConsoleText };

        var stack = new VerticalStackLayout
        {
            Spacing = 14,
            Children =
            {
                new HorizontalStackLayout { Spacing = 8, Children = { dot, heading } },
                ConsoleRow("Last result", output),
                ConsoleRow("Delegates", activity),
                ConsoleRow("Speech", heard)
            }
        };

        output.Text ??= "Tap a button to see what happened.";
        var panel = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = 16 },
            StrokeThickness = 1,
            Padding = 18,
            BackgroundColor = Theme.Console,
            VerticalOptions = LayoutOptions.Start,
            Content = stack
        };
        // Dark in both themes; the outline keeps it apart from the dark page
        panel.SetAppThemeColor(Border.StrokeProperty, Theme.Console, Theme.BorderDark);
        return panel;
    }

    static View ConsoleRow(string caption, Label value)
    {
        value.FontFamily = Theme.Mono;
        value.FontSize = 13;
        value.TextColor = Theme.ConsoleText;
        value.LineBreakMode = LineBreakMode.WordWrap;

        return new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                new Label { Text = caption.ToUpperInvariant(), FontSize = 11, FontAttributes = FontAttributes.Bold, CharacterSpacing = 1, TextColor = Theme.ConsoleMuted },
                value
            }
        };
    }

    static Border Tag(string text, bool accent = false)
    {
        var label = new Label { Text = text, FontSize = 11, FontFamily = Theme.Mono };
        label.SetAppThemeColor(Label.TextColorProperty, Theme.Accent, Theme.AccentDark);
        var tag = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = 999 },
            StrokeThickness = 0,
            Padding = new Thickness(8, 3),
            Content = label
        };
        tag.SetAppThemeColor(BackgroundColorProperty, Theme.AccentSoftLight, Theme.AccentSoftDark);
        return tag;
    }

    static View Field(Entry entry)
    {
        entry.FontSize = 14;
        entry.BackgroundColor = Colors.Transparent;
        entry.SetAppThemeColor(Entry.TextColorProperty, Theme.TextLight, Theme.TextDark);
        entry.SetAppThemeColor(Entry.PlaceholderColorProperty, Theme.MutedLight, Theme.MutedDark);

        var field = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            StrokeThickness = 1,
            Padding = new Thickness(10, 2),
            Content = entry
        };
        field.SetAppThemeColor(BackgroundColorProperty, Theme.PageLight, Theme.PageDark);
        field.SetAppThemeColor(Border.StrokeProperty, Theme.BorderLight, Theme.BorderDark);
        return field;
    }

    async Task GetForecast()
    {
        var (_, forecast) = await mediator.Request(new GetForecast("Toronto"));
        Show($"{forecast.City}: {forecast.Celsius}°C, {forecast.Summary}");
    }

    async Task CallServer()
    {
        using var http = new HttpClient();
        var hello = await http.GetStringAsync($"http://127.0.0.1:{MauiProgram.ServerPort}/hello");
        var note = await http.GetStringAsync($"http://127.0.0.1:{MauiProgram.ServerPort}/notes/42");
        using var boom = await http.GetAsync($"http://127.0.0.1:{MauiProgram.ServerPort}/boom");
        Show($"{hello} / {note} / boom returned {(int)boom.StatusCode}");
    }

    async Task Listen()
    {
        var access = await speech.RequestAccess();
        await speech.Start(new SpeechRecognitionOptions());
        Show($"Listening ({access})");
    }

    async Task Ask()
    {
        session ??= await sessions.Start();
        var turn = session.Send(AiInput.Text(prompt.Text ?? ""));
        var result = await turn.Completion;
        Show($"AI ({result.Outcome}): {result.Reply?.Text ?? result.Error?.Message}");
    }

    async Task Notify()
    {
        await notifications.RequestAccess();
        await notifications.Send(new Notification
        {
            Title = "Playground",
            Message = "A notification scheduled from the app",
            ScheduleDate = DateTimeOffset.Now.AddMinutes(10)
        });
        Show("Notification scheduled for 10 minutes from now");
    }

    async Task SaveDocument()
    {
        await store.Insert(new SavedNote(Guid.NewGuid().ToString("N")[..8], $"Saved at {DateTime.Now:T}", DateTimeOffset.Now));
        var count = await store.Count<SavedNote>();
        Show($"{count} notes in the database");
    }

    async Task ReadRpm()
    {
        // In this debug build the DevFlow OBD plugin's emulator stands in for an adapter.
        var obd = services.GetService<IObdConnection>() ?? throw new InvalidOperationException("No OBD connection is registered.");
        if (!obd.IsConnected)
            await obd.Connect();
        var rpm = await obd.Execute(StandardCommands.EngineRpm);
        Show($"Engine: {rpm} rpm");
    }

    async Task MonitorGeofence()
    {
        await geofences.StartMonitoring(new GeofenceRegion("office", new Position(43.6532, -79.3832), Distance.FromMeters(200)));
        Show("Monitoring the office geofence");
    }

    async Task Run(Func<Task> action)
    {
        try
        {
            await action();
            Show("Done");
        }
        catch (Exception ex)
        {
            Show($"{ex.GetType().Name}: {ex.Message}");
        }
    }

    Button Button(string text, string automationId, Func<Task> action, bool primary = true)
    {
        var button = new Button
        {
            Text = text,
            AutomationId = automationId,
            FontSize = 14,
            FontAttributes = FontAttributes.Bold,
            CornerRadius = 10,
            HeightRequest = 40,
            Padding = new Thickness(14, 0)
        };
        if (primary)
        {
            button.SetAppThemeColor(BackgroundColorProperty, Theme.Accent, Theme.AccentDark);
            button.TextColor = Colors.White;
        }
        else
        {
            // The deliberately failing call reads as secondary
            button.BackgroundColor = Colors.Transparent;
            button.BorderWidth = 1;
            button.SetAppThemeColor(Microsoft.Maui.Controls.Button.BorderColorProperty, Theme.Accent, Theme.AccentDark);
            button.SetAppThemeColor(Microsoft.Maui.Controls.Button.TextColorProperty, Theme.Accent, Theme.AccentDark);
        }

        button.Clicked += async (_, _) =>
        {
            try { await action(); }
            catch (Exception ex) { Show($"{ex.GetType().Name}: {ex.Message}"); }
        };
        return button;
    }

    void Show(string text) => MainThread.BeginInvokeOnMainThread(() => output.Text = text);
}


/// <summary>The playground's colours - the app icon's blue, a light and a dark set.</summary>
static class Theme
{
    public static readonly Color Accent = Color.FromArgb("#0B5FFF");
    public static readonly Color AccentDark = Color.FromArgb("#5B8DFF");
    public static readonly Color AccentSoftLight = Color.FromArgb("#E7EEFF");
    public static readonly Color AccentSoftDark = Color.FromArgb("#1A2547");

    public static readonly Color PageLight = Color.FromArgb("#F3F5FA");
    public static readonly Color PageDark = Color.FromArgb("#0B0F1C");
    public static readonly Color CardLight = Colors.White;
    public static readonly Color CardDark = Color.FromArgb("#141A2C");
    public static readonly Color BorderLight = Color.FromArgb("#E2E6EF");
    public static readonly Color BorderDark = Color.FromArgb("#232B42");
    public static readonly Color TextLight = Color.FromArgb("#0F172A");
    public static readonly Color TextDark = Color.FromArgb("#E6EAF4");
    public static readonly Color MutedLight = Color.FromArgb("#5B6478");
    public static readonly Color MutedDark = Color.FromArgb("#8C96B0");

    // The console is dark in both themes, like a terminal
    public static readonly Color Console = Color.FromArgb("#0A0E1A");
    public static readonly Color ConsoleText = Color.FromArgb("#D7DEEE");
    public static readonly Color ConsoleMuted = Color.FromArgb("#6E7893");
    public static readonly Color Live = Color.FromArgb("#22C55E");

    public static string Mono => DeviceInfo.Platform == DevicePlatform.Android ? "monospace" : "Menlo";
}
