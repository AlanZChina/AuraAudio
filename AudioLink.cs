// Core Audio interop adapted from chrispoulter/bluetooth-audio-switch (MIT, see ThirdParty.txt).
using System;
using System.Runtime.InteropServices;
using BluetoothAudioSwitch.Interop;

internal static class AudioLink
{
    internal static IMMDeviceEnumerator Audio() => (IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(ComIds.MMDeviceEnumeratorClsid, true));
    internal static (string filter, bool active, string endpoint) Find(string key, Action<IPeakMeter> bind = null)
    {
        if (key.Length != 16) return default;
        var audio = Audio();
        audio.EnumAudioEndpoints(EDataFlow.Render, DeviceState.Active | DeviceState.Unplugged, out var list);
        list.GetCount(out var count);
        for (uint i = 0; i < count; i++)
        {
            try
            {
                list.Item(i, out var endpoint);
                var iid = ComIds.DeviceTopologyIid;
                endpoint.Activate(ref iid, ComIds.ClsCtxAll, IntPtr.Zero, out var obj);
                ((IDeviceTopology)obj).GetConnector(0, out var port);
                port.GetDeviceIdConnectedTo(out var filter);
                if (filter == null || !filter.Contains("bthenum#{0000110b", StringComparison.OrdinalIgnoreCase) ||
                    !filter.Contains("&" + key[4..] + "_", StringComparison.OrdinalIgnoreCase)) continue;
                endpoint.GetState(out var state);
                if (bind != null && state == DeviceState.Active)
                {
                    var iidMeter = typeof(IPeakMeter).GUID;
                    endpoint.Activate(ref iidMeter, ComIds.ClsCtxAll, IntPtr.Zero, out var monitor);
                    bind((IPeakMeter)monitor);
                }
                endpoint.GetId(out var deviceId); return (filter, state == DeviceState.Active, state == DeviceState.Active ? deviceId : null);
            }
            catch (COMException) { }
            catch (InvalidCastException) { /* Some non-A2DP endpoints do not expose the topology interface. */ }
        }
        return default;
    }
    internal static IKsControl Control(string filter)
    {
        Audio().GetDevice(filter, out var device);
        var iid = ComIds.KsControlIid;
        device.Activate(ref iid, ComIds.ClsCtxAll, IntPtr.Zero, out var obj);
        return (IKsControl)obj;
    }
    internal static void Send(string filter, bool connect)
    {
        var control=Control(filter);
        var p = new KsProperty { Set = KsBluetoothAudio.PropertySet, Id = connect ? KsBluetoothAudio.OneShotReconnect : KsBluetoothAudio.OneShotDisconnect, Flags = KsBluetoothAudio.KsPropertyTypeGet };
        Marshal.ThrowExceptionForHR(control.KsProperty(ref p, (uint)Marshal.SizeOf<KsProperty>(), IntPtr.Zero, 0, out _));
    }
}

