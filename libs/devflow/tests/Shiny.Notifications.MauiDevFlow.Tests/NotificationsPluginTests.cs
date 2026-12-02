using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shiny.Notifications;
using Shiny.Notifications.MauiDevFlow;

namespace Shiny.MauiDevFlow.Tests;

// The plain net10.0 Shiny.Notifications has the interfaces but no manager and no AddNotifications, so the
// manager is a fake. It and the app's delegate are registered the way AddNotifications<TDelegate> does it on
// a device: AddSingletonAsImplementedInterfaces.
public class NotificationsPluginTests
{
    const string Ns = NotificationsDevFlowExtension.ExtensionNamespace;

    [Fact]
    public async Task Pending_ListsScheduledNotifications()
    {
        await using var host = Start();
        var due = DateTimeOffset.Now.AddHours(1);
        await host.Services.GetRequiredService<INotificationManager>().Send(new Notification
        {
            Title = "Standup",
            Message = "In one hour",
            Channel = "reminders",
            ScheduleDate = due,
            Payload = new Dictionary<string, string> { ["meeting"] = "42" }
        });
        await host.Services.GetRequiredService<INotificationManager>().Send(new Notification
        {
            Title = "Water the plants",
            Channel = "reminders",
            RepeatInterval = new IntervalTrigger { TimeOfDay = TimeSpan.FromHours(9) }
        });

        var pending = await host.CallAsync(Ns, "pending");
        Assert.Equal(2, pending.GetArrayLength());

        var standup = Assert.Single(pending.EnumerateArray(), p => p.Str("title") == "Standup");
        Assert.Equal(1, standup.GetProperty("id").GetInt32());
        Assert.Equal("In one hour", standup.Str("message"));
        Assert.Equal("reminders", standup.Str("channel"));
        Assert.Equal(due, standup.GetProperty("scheduleDate").GetDateTimeOffset());
        Assert.Equal("42", standup.GetProperty("payload").Str("meeting"));

        var plants = Assert.Single(pending.EnumerateArray(), p => p.Str("title") == "Water the plants");
        Assert.Equal("09:00:00", plants.GetProperty("repeat").Str("timeOfDay"));

        var filtered = await host.CallAsync(Ns, "pending", new { contains = "plants" });
        Assert.Equal("Water the plants", Assert.Single(filtered.EnumerateArray()).Str("title"));
    }

    [Fact]
    public async Task Channels_ListsTheAppsChannelsWithTheirActions()
    {
        await using var host = Start();
        host.Services.GetRequiredService<INotificationManager>().AddChannel(new Channel
        {
            Identifier = "reminders",
            Description = "Reminders",
            Importance = ChannelImportance.High,
            Actions = [ChannelAction.Create("snooze", "Snooze", ChannelActionType.None)]
        });

        var channels = await host.CallAsync(Ns, "channels");

        var channel = Assert.Single(channels.EnumerateArray());
        Assert.Equal("reminders", channel.Str("identifier"));
        Assert.Equal("high", channel.Str("importance"));
        var action = Assert.Single(channel.GetProperty("actions").EnumerateArray());
        Assert.Equal("snooze", action.Str("identifier"));
        Assert.Equal("Snooze", action.Str("title"));
    }

    [Fact]
    public async Task SendTest_ReachesTheAppsManager_AndIsRecordedOnce()
    {
        await using var host = Start();
        var fake = host.Services.GetRequiredService<FakeNotificationManager>();

        var sent = await host.CallAsync(Ns, "send_test", new
        {
            title = "Hello",
            message = "From the test",
            channel = "reminders",
            delaySeconds = 60,
            payload = new { order = "A-1", count = 3 }
        });

        var notification = Assert.Single(fake.Sent);
        Assert.Equal("Hello", notification.Title);
        Assert.Equal("From the test", notification.Message);
        Assert.Equal("reminders", notification.Channel);
        Assert.InRange(notification.ScheduleDate!.Value, DateTimeOffset.Now.AddSeconds(50), DateTimeOffset.Now.AddSeconds(70));
        Assert.Equal("A-1", notification.Payload["order"]);
        Assert.Equal("3", notification.Payload["count"]);

        Assert.Equal(notification.Id, sent.GetProperty("id").GetInt32());
        Assert.Equal("plugin", sent.Str("source"));

        var events = await host.ReadStreamAsync(Ns, "events");
        var evt = Assert.Single(events);
        Assert.Equal("sent", evt.Str("kind"));
        Assert.Equal("plugin", evt.Str("source"));
        Assert.Contains("\"order\":\"A-1\"", evt.Str("payload"));
    }

    [Fact]
    public async Task SendTest_WithoutParameters_UsesDefaultsAndShowsNow()
    {
        await using var host = Start();

        await host.CallAsync(Ns, "send_test", new { });

        var notification = Assert.Single(host.Services.GetRequiredService<FakeNotificationManager>().Sent);
        Assert.Equal("DevFlow test", notification.Title);
        Assert.Null(notification.ScheduleDate);
    }

    [Fact]
    public async Task Cancel_ByIdOrScope_ReachesTheAppsManager()
    {
        await using var host = Start();
        var fake = host.Services.GetRequiredService<FakeNotificationManager>();

        await host.CallAsync(Ns, "cancel", new { id = 7 });
        await host.CallAsync(Ns, "cancel", new { scope = "pending" });

        Assert.Equal([7], fake.CancelledIds);
        Assert.Equal([CancelScope.Pending], fake.CancelledScopes);

        var events = await host.ReadStreamAsync(Ns, "events");
        Assert.Equal(2, events.Count);
        Assert.Equal(7, events[0].GetProperty("id").GetInt32());
        Assert.Equal("Pending", events[1].Str("value"));
        Assert.All(events, e => Assert.Equal("cancelled", e.Str("kind")));
    }

    [Fact]
    public async Task Cancel_NeedsExactlyOneOfIdOrScope()
    {
        await using var host = Start();

        var none = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "cancel", new { }));
        var both = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "cancel", new { id = 1, scope = "all" }));
        var unknown = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "cancel", new { scope = "everything" }));

        Assert.All([none, both, unknown], ex => Assert.Equal(HttpStatusCode.BadRequest, ex.StatusCode));
        Assert.Empty(host.Services.GetRequiredService<FakeNotificationManager>().CancelledScopes);
    }

    [Fact]
    public async Task Taps_ThroughTheDelegatePipeline_ReachTheAppAndTheFeed()
    {
        await using var host = Start();
        var response = new NotificationResponse(
            new Notification
            {
                Id = 12,
                Title = "Reply?",
                Channel = "chat",
                Payload = new Dictionary<string, string> { ["thread"] = "t-9" }
            },
            "reply",
            "on my way");

        // What the platform manager does when the user acts on a notification.
        await host.Services.RunDelegates<INotificationDelegate>(d => d.OnEntry(response), NullLogger.Instance);

        Assert.Same(response, Assert.Single(host.Services.GetRequiredService<AppNotificationDelegate>().Entries));

        var evt = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "entry");
        Assert.Equal("user", evt.Str("source"));
        Assert.Equal(12, evt.GetProperty("id").GetInt32());
        Assert.Equal("Reply?", evt.Str("title"));
        Assert.Equal("reply", evt.Str("action"));
        Assert.Equal("on my way", evt.Str("text"));
        Assert.Contains("t-9", evt.Str("payload"));
    }

    [Fact]
    public async Task TheAppsOwnCalls_AreRecorded_AndBadgeSupportIsKept()
    {
        await using var host = Start();
        var manager = host.Services.GetRequiredService<INotificationManager>();

        await manager.Send(new Notification { Title = "Order shipped", Channel = "orders" });
        await manager.Cancel(CancelScope.All);
        Assert.True(await manager.TrySetBadge(4));

        var fake = host.Services.GetRequiredService<FakeNotificationManager>();
        Assert.Equal("Order shipped", Assert.Single(fake.Sent).Title);
        Assert.Equal(4, fake.Badge);

        var events = await host.ReadStreamAsync(Ns, "events");
        Assert.Equal(["sent", "cancelled", "badge"], events.Select(e => e.Str("kind")));
        Assert.All(events, e => Assert.Equal("app", e.Str("source")));
        Assert.Equal(1, events[0].GetProperty("id").GetInt32());
        Assert.Equal("4", events[2].Str("value"));
    }

    [Fact]
    public async Task FailedSends_AreRecorded_AndStillThrowToTheApp()
    {
        await using var host = Start();
        host.Services.GetRequiredService<FakeNotificationManager>().FailSends = true;

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => host.Services.GetRequiredService<INotificationManager>().Send(new Notification { Title = "Nope" }));

        var evt = await host.WaitForEventAsync(Ns, "events", e => e.Str("kind") == "sent");
        Assert.Equal("InvalidOperationException: permission denied", evt.Str("error"));
    }

    [Fact]
    public async Task Status_ReportsAccessBadgePendingAndDelegates()
    {
        await using var host = Start();
        var fake = host.Services.GetRequiredService<FakeNotificationManager>();
        fake.Badge = 3;
        fake.AddChannel(new Channel { Identifier = "reminders" });
        await fake.Send(new Notification { Title = "Later", ScheduleDate = DateTimeOffset.Now.AddDays(1) });

        var status = await host.CallAsync(Ns, "status");

        Assert.True(status.GetProperty("managerRegistered").GetBoolean());
        Assert.Equal(nameof(FakeNotificationManager), status.Str("manager"));
        Assert.True(status.GetProperty("appCallsRecorded").GetBoolean());
        Assert.Equal("available", status.Str("access"));
        Assert.True(status.GetProperty("badgeSupported").GetBoolean());
        Assert.Equal(3, status.GetProperty("badge").GetInt32());
        Assert.Equal(1, status.GetProperty("pending").GetInt32());
        Assert.Equal(1, status.GetProperty("channels").GetInt32());
        Assert.Equal([nameof(AppNotificationDelegate)], status.GetProperty("appDelegates").EnumerateArray().Select(d => d.GetString()));
        Assert.Equal(0, status.GetProperty("errors").GetArrayLength());
    }

    [Fact]
    public async Task SetBadge_ReachesTheAppsManager()
    {
        await using var host = Start();

        await host.CallAsync(Ns, "set_badge", new { value = 9 });

        Assert.Equal(9, host.Services.GetRequiredService<FakeNotificationManager>().Badge);
        var evt = Assert.Single(await host.ReadStreamAsync(Ns, "events"));
        Assert.Equal("badge", evt.Str("kind"));
        Assert.Equal("plugin", evt.Str("source"));
    }

    [Fact]
    public async Task WithoutBadgeSupport_TheWrapperDoesNotClaimIt_AndSetBadgeConflicts()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingletonAsImplementedInterfaces<NoBadgeNotificationManager>();
        services.AddShinyNotificationsDevFlow();
        await using var host = PluginHost.Start(services.BuildServiceProvider());

        Assert.IsNotAssignableFrom<ICanManageBadge>(host.Services.GetRequiredService<INotificationManager>());
        Assert.False((await host.CallAsync(Ns, "status")).GetProperty("badgeSupported").GetBoolean());

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "set_badge", new { value = 1 }));
        Assert.Equal(HttpStatusCode.Conflict, ex.StatusCode);
    }

    [Fact]
    public async Task RegisteredBeforeTheManager_StillRecordsTapsAndItsOwnSends_ButSaysAppCallsAreNot()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddShinyNotificationsDevFlow();
        services.AddSingletonAsImplementedInterfaces<FakeNotificationManager>();
        await using var host = PluginHost.Start(services.BuildServiceProvider());

        await host.Services.GetRequiredService<INotificationManager>().Send(new Notification { Title = "Unseen" });
        await host.CallAsync(Ns, "send_test", new { title = "Seen" });

        Assert.False((await host.CallAsync(Ns, "status")).GetProperty("appCallsRecorded").GetBoolean());
        var evt = Assert.Single(await host.ReadStreamAsync(Ns, "events"));
        Assert.Equal("Seen", evt.Str("title"));
    }

    [Fact]
    public async Task WithoutShinyNotifications_ToolsConflict()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddShinyNotificationsDevFlow();
        await using var host = PluginHost.Start(services.BuildServiceProvider());

        Assert.False((await host.CallAsync(Ns, "status")).GetProperty("managerRegistered").GetBoolean());
        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "send_test", new { }));
        Assert.Equal(HttpStatusCode.Conflict, ex.StatusCode);
    }

    [Fact]
    public async Task CapturePayloadsOff_LeavesThePayloadOut()
    {
        await using var host = Start(o => o.CapturePayloads = false);

        await host.CallAsync(Ns, "send_test", new { payload = new { secret = "x" } });

        Assert.Null(Assert.Single(await host.ReadStreamAsync(Ns, "events")).Str("payload"));
    }

    [Fact]
    public void Registering_Twice_AddsTheDelegateOnce()
    {
        var services = new ServiceCollection().AddShinyNotificationsDevFlow().AddShinyNotificationsDevFlow();
        Assert.Single(services, d => d.ServiceType == typeof(INotificationDelegate));
    }

    static PluginHost Start(Action<NotificationsDevFlowOptions>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        // What AddNotifications<AppNotificationDelegate>() registers on a device, with a fake manager.
        services.AddSingletonAsImplementedInterfaces<AppNotificationDelegate>();
        services.AddSingletonAsImplementedInterfaces<FakeNotificationManager>();

        // What the app adds in a debug build. The agent finds the plugin in the services.
        services.AddShinyNotificationsDevFlow(configure);

        return PluginHost.Start(services.BuildServiceProvider());
    }
}

public class AppNotificationDelegate : INotificationDelegate
{
    public List<NotificationResponse> Entries { get; } = [];

    public Task OnEntry(NotificationResponse response)
    {
        Entries.Add(response);
        return Task.CompletedTask;
    }
}

/// <summary>Behaves like a platform manager: assigns ids, keeps scheduled notifications pending, supports badges.</summary>
public class FakeNotificationManager : INotificationManager, ICanManageBadge
{
    readonly List<Channel> channels = [];
    int nextId;

    public List<Notification> Sent { get; } = [];
    public List<int> CancelledIds { get; } = [];
    public List<CancelScope> CancelledScopes { get; } = [];
    public int Badge { get; set; }
    public bool FailSends { get; set; }

    public Task Send(Notification notification)
    {
        if (FailSends)
            throw new InvalidOperationException("permission denied");
        if (notification.Id == 0)
            notification.Id = ++nextId;
        Sent.Add(notification);
        return Task.CompletedTask;
    }

    public Task<IList<Notification>> GetPendingNotifications()
        => Task.FromResult<IList<Notification>>(Sent.Where(n => n.ScheduleDate is not null || n.RepeatInterval is not null).ToList());

    public Task Cancel(int id)
    {
        CancelledIds.Add(id);
        return Task.CompletedTask;
    }

    public Task Cancel(CancelScope cancelScope = CancelScope.All)
    {
        CancelledScopes.Add(cancelScope);
        return Task.CompletedTask;
    }

    public Task SetBadge(int value)
    {
        Badge = value;
        return Task.CompletedTask;
    }

    public Task<int> GetBadge() => Task.FromResult(Badge);

    public void AddChannel(Channel channel) => channels.Add(channel);
    public void RemoveChannel(string channelId) => channels.RemoveAll(c => c.Identifier == channelId);
    public void ClearChannels() => channels.Clear();
    public Channel? GetChannel(string channelId) => channels.FirstOrDefault(c => c.Identifier == channelId);
    public IList<Channel> GetChannels() => channels.ToList();
    public Task<AccessState> GetCurrentAccess(AccessRequestFlags flags = AccessRequestFlags.Notification) => Task.FromResult(AccessState.Available);
    public Task<AccessState> RequestAccess(AccessRequestFlags flags = AccessRequestFlags.Notification) => Task.FromResult(AccessState.Available);
    public Task<Notification>? GetNotification(int notificationId) => Task.FromResult(Sent.First(n => n.Id == notificationId));
}

/// <summary>A manager like Android's, which has no badge support.</summary>
public class NoBadgeNotificationManager : INotificationManager
{
    public Task Send(Notification notification) => Task.CompletedTask;
    public Task<IList<Notification>> GetPendingNotifications() => Task.FromResult<IList<Notification>>([]);
    public Task Cancel(int id) => Task.CompletedTask;
    public Task Cancel(CancelScope cancelScope = CancelScope.All) => Task.CompletedTask;
    public void AddChannel(Channel channel) { }
    public void RemoveChannel(string channelId) { }
    public void ClearChannels() { }
    public Channel? GetChannel(string channelId) => null;
    public IList<Channel> GetChannels() => [];
    public Task<AccessState> GetCurrentAccess(AccessRequestFlags flags = AccessRequestFlags.Notification) => Task.FromResult(AccessState.Available);
    public Task<AccessState> RequestAccess(AccessRequestFlags flags = AccessRequestFlags.Notification) => Task.FromResult(AccessState.Available);
    public Task<Notification>? GetNotification(int notificationId) => null;
}
