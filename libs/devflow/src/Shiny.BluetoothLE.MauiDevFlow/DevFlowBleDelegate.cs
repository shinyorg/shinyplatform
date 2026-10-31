namespace Shiny.BluetoothLE.MauiDevFlow;

/// <summary>
/// An extra <see cref="IBleDelegate"/>. Shiny calls every registered delegate, so the app's own still run.
/// Added only when the app registered a delegate of its own, because on Apple and Windows the presence of
/// any delegate changes how Shiny sets Bluetooth up (state restoration, radio monitoring).
/// </summary>
sealed class DevFlowBleDelegate(BleDevFlowRecorder recorder) : IBleDelegate
{
    public Task OnAdapterStateChanged(AccessState state)
    {
        recorder.AdapterStateChanged(state);
        return Task.CompletedTask;
    }

    public Task OnPeripheralStateChanged(IPeripheral peripheral)
    {
        recorder.DelegatePeripheralState(peripheral);
        return Task.CompletedTask;
    }
}
