using Shiny.AiConversation;
using Shiny.DocumentDb;
using Shiny.Locations;
using Shiny.Obd;
using Shiny.Obd.Commands;
using Shiny.Mediator;
using Shiny.Notifications;
using Shiny.Speech;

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

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 20,
                Spacing = 12,
                Children =
                {
                    Button("Get forecast", "ForecastButton", GetForecast),
                    Button("Get forecast without a city (fails)", "BadForecastButton", () => Run(() => mediator.Request(new GetForecast("")))),
                    Button("Save a note", "SaveNoteButton", () => Run(() => mediator.Send(new SaveNote($"Note at {DateTime.Now:T}")))),
                    Button("Call the local server", "CallServerButton", CallServer),
                    Button("Start listening", "ListenButton", Listen),
                    prompt,
                    Button("Ask the AI", "AskButton", Ask),
                    Button("Schedule a notification", "NotifyButton", Notify),
                    Button("Save a note to the database", "SaveDocButton", SaveDocument),
                    Button("Read engine RPM", "RpmButton", ReadRpm),
                    Button("Monitor a geofence", "GeofenceButton", MonitorGeofence),
                    heard,
                    activity,
                    output
                }
            }
        };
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

    Button Button(string text, string automationId, Func<Task> action)
    {
        var button = new Button { Text = text, AutomationId = automationId };
        button.Clicked += async (_, _) =>
        {
            try { await action(); }
            catch (Exception ex) { Show($"{ex.GetType().Name}: {ex.Message}"); }
        };
        return button;
    }

    void Show(string text) => MainThread.BeginInvokeOnMainThread(() => output.Text = text);
}
