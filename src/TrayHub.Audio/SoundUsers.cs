using System.Runtime.InteropServices;
using Windows.Win32.Media.Audio;
using Windows.Win32.System.Com;

namespace TrayHub.Audio;

/// <summary>Which programs play or record sound, as in a film or a call.</summary>
public static class SoundUsers
{
    public static unsafe IReadOnlyCollection<int> ProcessIds()
    {
        HashSet<int> found = [];
        // By class ID, for the reason given in SoundService.
        IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(typeof(MMDeviceEnumerator).GUID)!)!;
        try
        {
            enumerator.EnumAudioEndpoints(EDataFlow.eAll, DEVICE_STATE.DEVICE_STATE_ACTIVE, out IMMDeviceCollection devices);
            try
            {
                devices.GetCount(out uint count);
                for (uint i = 0; i < count; i++)
                {
                    devices.Item(i, out IMMDevice device);
                    try
                    {
                        Guid iid = typeof(IAudioSessionManager2).GUID;
                        device.Activate(&iid, CLSCTX.CLSCTX_ALL, null, out object manager);
                        AddFrom((IAudioSessionManager2)manager, found);
                    }
                    catch (COMException)
                    {
                        // The device went away meanwhile.
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(device);
                    }
                }
            }
            finally
            {
                Marshal.ReleaseComObject(devices);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(enumerator);
        }

        return found;
    }

    private static void AddFrom(IAudioSessionManager2 manager, HashSet<int> found)
    {
        IAudioSessionEnumerator? sessions = null;
        try
        {
            sessions = manager.GetSessionEnumerator();
            int count = sessions.GetCount();
            for (int i = 0; i < count; i++)
            {
                object session = sessions.GetSession(i);
                try
                {
                    IAudioSessionControl2 control = (IAudioSessionControl2)session;
                    if (control.GetState() == AudioSessionState.Active && control.GetProcessId(out uint process) >= 0)
                    {
                        found.Add((int)process);
                    }
                }
                finally
                {
                    Marshal.ReleaseComObject(session);
                }
            }
        }
        finally
        {
            if (sessions is not null)
            {
                Marshal.ReleaseComObject(sessions);
            }

            Marshal.ReleaseComObject(manager);
        }
    }
}
