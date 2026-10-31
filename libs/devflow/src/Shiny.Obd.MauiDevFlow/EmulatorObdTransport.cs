using System.Text;
using Shiny.Obd.Emulator;

namespace Shiny.Obd.MauiDevFlow;

/// <summary>
/// An <see cref="IObdTransport"/> that answers in-process from Shiny.Obd.Emulator's ELM327 responder, so the
/// app talks to a virtual car with no Bluetooth, WiFi or adapter. Replies are rendered the way the emulator's
/// TCP front-end puts them on the wire, so the app's <see cref="ObdConnection"/> parses them exactly as it
/// would a real adapter's.
/// </summary>
sealed class EmulatorObdTransport(Elm327Responder responder) : IObdTransport, IDisposable
{
    readonly Elm327Session session = new("DevFlow in-process");
    readonly SemaphoreSlim gate = new(1, 1);
    volatile bool connected;

    public bool IsConnected => connected;

    public Task Connect(CancellationToken ct = default)
    {
        // A fresh connection is a freshly powered adapter: echo on, no protocol chosen.
        session.Reset();
        connected = true;
        return Task.CompletedTask;
    }

    public Task Disconnect()
    {
        connected = false;
        return Task.CompletedTask;
    }

    public async Task<string> Send(string command, CancellationToken ct = default)
    {
        if (!connected)
            throw new ObdException("The emulated adapter is not connected. Call Connect first.");

        // One command at a time, as on a serial adapter.
        await gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var wire = new StringBuilder();
            foreach (var raw in command.Split('\r', StringSplitOptions.RemoveEmptyEntries))
            {
                var exchange = responder.Respond(session, raw);
                wire.Append(session.Render(exchange));
            }
            // What the TCP and BLE transports hand back: everything up to the prompt, trimmed.
            return wire.ToString().Replace(">", "").Trim();
        }
        finally
        {
            gate.Release();
        }
    }

    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }

    public void Dispose()
    {
        connected = false;
    }
}
