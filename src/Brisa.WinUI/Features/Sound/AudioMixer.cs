using System.Diagnostics;
using System.Runtime.InteropServices;
using static Brisa.WinUI.PropertyVariantNativeMethods;

namespace Brisa.WinUI;

internal record AudioOutput(string Id, string Name, bool Default);

internal record AudioSession(string Id, string Name, int Volume, bool Muted, bool Active);

internal static partial class Audio
{
    [
        ComImport,
        Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),
        InterfaceType(ComInterfaceType.InterfaceIsIUnknown)
    ]
    interface IDevices
    {
        void GetCount(out uint count);
        void Item(uint index, out IDevice device);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PropertyKey
    {
        public Guid Format;
        public uint Id;
    }

    [
        ComImport,
        Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),
        InterfaceType(ComInterfaceType.InterfaceIsIUnknown)
    ]
    interface IProperties
    {
        void GetCount(out uint count);
        void GetAt(uint index, out PropertyKey key);
        void GetValue(ref PropertyKey key, out Variant value);
    }

    [
        ComImport,
        Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),
        InterfaceType(ComInterfaceType.InterfaceIsIUnknown)
    ]
    interface ISessionManager
    {
        void GetAudioSessionControl(nint session, uint flags, out nint control);
        void GetSimpleAudioVolume(nint session, uint flags, out nint volume);
        void GetSessionEnumerator(out ISessions sessions);
    }

    [
        ComImport,
        Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),
        InterfaceType(ComInterfaceType.InterfaceIsIUnknown)
    ]
    interface ISessions
    {
        void GetCount(out int count);
        void GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
    }

    [
        ComImport,
        Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),
        InterfaceType(ComInterfaceType.InterfaceIsIUnknown)
    ]
    interface ISessionControl
    {
        void GetState(out int state);
        void GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string name);
        void SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name, ref Guid context);
        void GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string path);
        void SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid context);
        void GetGroupingParam(out Guid grouping);
        void SetGroupingParam(ref Guid grouping, ref Guid context);
        void RegisterAudioSessionNotification(nint notification);
        void UnregisterAudioSessionNotification(nint notification);
        void GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetProcessId(out uint process);

        [PreserveSig]
        int IsSystemSoundsSession();
    }

    [
        ComImport,
        Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"),
        InterfaceType(ComInterfaceType.InterfaceIsIUnknown)
    ]
    interface ISessionVolume
    {
        void SetMasterVolume(float value, ref Guid context);
        void GetMasterVolume(out float value);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, ref Guid context);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
    }

    static void Release(object? value)
    {
        if (value != null && Marshal.IsComObject(value))
            Marshal.ReleaseComObject(value);
    }

    static T OnDevice<T>(string id, Func<IDevice, T> action)
    {
        var enumerator = (IEnumerator)new Enumerator();
        IDevice? device = null;
        try
        {
            enumerator.GetDevice(id, out device);
            return action(device);
        }
        finally
        {
            Release(device);
            Release(enumerator);
        }
    }

    public static IReadOnlyList<AudioOutput> Outputs()
    {
        var enumerator = (IEnumerator)new Enumerator();
        IDevices? devices = null;
        IDevice? current = null;
        try
        {
            string? defaultId = null;
            try
            {
                enumerator.GetDefaultAudioEndpoint(0, 1, out current);
                current.GetId(out defaultId);
            }
            catch (COMException) { }
            enumerator.EnumAudioEndpoints(0, 1, out devices);
            devices.GetCount(out uint count);
            var outputs = new List<AudioOutput>();
            for (uint i = 0; i < count; i++)
            {
                IDevice? device = null;
                IProperties? properties = null;
                try
                {
                    devices.Item(i, out device);
                    device.GetId(out string id);
                    device.OpenPropertyStore(0, out properties);
                    var key = new PropertyKey
                    {
                        Format = new("A45C254E-DF1C-4EFD-8020-67D146A850E0"),
                        Id = 14,
                    };
                    properties.GetValue(ref key, out var value);
                    string name;
                    try
                    {
                        name =
                            value.Type == 31
                                ? Marshal.PtrToStringUni(value.Pointer) ?? "Salida de audio"
                                : "Salida de audio";
                    }
                    finally
                    {
                        PropVariantClear(ref value);
                    }
                    outputs.Add(new(id, name, id == defaultId));
                }
                catch (COMException)
                { /* A disconnected endpoint must not hide the others. */
                }
                finally
                {
                    Release(properties);
                    Release(device);
                }
            }
            return outputs.OrderByDescending(o => o.Default).ThenBy(o => o.Name).ToArray();
        }
        finally
        {
            Release(current);
            Release(devices);
            Release(enumerator);
        }
    }

    public static (int Volume, bool Muted) Read(string id)
    {
        using var endpoint = AudioEndpoint.Open(id);
        return endpoint.Read();
    }

    public static IReadOnlyList<AudioSession> ReadSessions(string output)
    {
        using var endpoint = AudioEndpoint.Open(output);
        return endpoint.ReadSessions();
    }

    // Friendly names by session instance id: resolving version information is slow, and a
    // session keeps its process for its whole life.
    static readonly Dictionary<string, string> sessionNames = [];

    static string SessionName(string id, uint pid)
    {
        if (sessionNames.TryGetValue(id, out var cached))
            return cached;
        string name = "Aplicación de audio";
        try
        {
            using var process = Process.GetProcessById((int)pid);
            string? description = null;
            string? product = null;
            try
            {
                if (process.MainModule?.FileName is { } file)
                {
                    var info = FileVersionInfo.GetVersionInfo(file);
                    description = info.FileDescription;
                    product = info.ProductName;
                }
            }
            catch (Exception e)
                when (e
                        is System.ComponentModel.Win32Exception
                            or InvalidOperationException
                            or System.IO.IOException
                ) { }
            name = Brisa.Core.SoundLevels.AppName(description, product, process.ProcessName);
        }
        catch (Exception e)
            when (e
                    is ArgumentException
                        or InvalidOperationException
                        or System.ComponentModel.Win32Exception
            ) { }
        if (sessionNames.Count > 256)
            sessionNames.Clear();
        sessionNames[id] = name;
        return name;
    }

    /// <summary>
    /// One output's volume and session manager, held for a panel's lifetime so slider moves do
    /// not create COM objects per step. Session controls from the last read are kept by id for
    /// per-application writes. Dispose releases everything; use it from one thread.
    /// </summary>
    internal sealed class AudioEndpoint : IDisposable
    {
        IVolume? volume;
        ISessionManager? manager;
        readonly Dictionary<string, object> sessions = [];

        AudioEndpoint(string id) => Id = id;

        public string Id { get; }

        public static AudioEndpoint Open(string id)
        {
            var endpoint = new AudioEndpoint(id);
            try
            {
                OnDevice(id, device =>
                {
                    var iid = typeof(IVolume).GUID;
                    device.Activate(ref iid, 23, 0, out object volume);
                    endpoint.volume = (IVolume)volume;
                    iid = typeof(ISessionManager).GUID;
                    device.Activate(ref iid, 23, 0, out object manager);
                    endpoint.manager = (ISessionManager)manager;
                    return 0;
                });
                return endpoint;
            }
            catch
            {
                endpoint.Dispose();
                throw;
            }
        }

        IVolume Volume => volume ?? throw new ObjectDisposedException(nameof(AudioEndpoint));

        public (int Volume, bool Muted) Read()
        {
            Volume.GetMasterVolumeLevelScalar(out float level);
            Volume.GetMute(out bool muted);
            return ((int)Math.Round(level * 100), muted);
        }

        public void SetVolume(float value)
        {
            var context = Guid.Empty;
            Volume.SetMasterVolumeLevelScalar(Math.Clamp(value, 0, 1), ref context);
        }

        public void SetMute(bool muted)
        {
            var context = Guid.Empty;
            Volume.SetMute(muted, ref context);
        }

        public IReadOnlyList<AudioSession> ReadSessions()
        {
            if (manager == null)
                throw new ObjectDisposedException(nameof(AudioEndpoint));
            ISessions? list = null;
            var result = new List<AudioSession>();
            var seen = new HashSet<string>();
            try
            {
                manager.GetSessionEnumerator(out list);
                list.GetCount(out int count);
                for (int i = 0; i < count; i++)
                {
                    object? instance = null;
                    bool kept = false;
                    try
                    {
                        list.GetSession(i, out instance);
                        var control = (ISessionControl)instance;
                        control.GetState(out int state);
                        if (state == 2)
                            continue;
                        control.GetSessionInstanceIdentifier(out string id);
                        if (!seen.Add(id))
                            continue;
                        control.GetProcessId(out uint pid);
                        string name =
                            control.IsSystemSoundsSession() == 0
                                ? "Sonidos del sistema"
                                : SessionName(id, pid);
                        var session = (ISessionVolume)instance;
                        session.GetMasterVolume(out float level);
                        session.GetMute(out bool muted);
                        result.Add(new(id, name, (int)Math.Round(level * 100), muted, state == 1));
                        if (!sessions.ContainsKey(id))
                        {
                            sessions[id] = instance;
                            kept = true;
                        }
                    }
                    catch (COMException) { }
                    finally
                    {
                        if (!kept)
                            Release(instance);
                    }
                }
            }
            finally
            {
                Release(list);
            }
            foreach (var gone in sessions.Keys.Where(k => !seen.Contains(k)).ToArray())
            {
                Release(sessions[gone]);
                sessions.Remove(gone);
            }
            var names = Brisa.Core.SoundLevels.Distinct(result.Select(s => s.Name).ToArray());
            return result
                .Select((s, i) => s with { Name = names[i] })
                .OrderByDescending(s => s.Active)
                .ThenBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToArray();
        }

        /// <summary>
        /// Writes a session read by the last <see cref="ReadSessions"/>; false when it has ended.
        /// </summary>
        public bool SetSession(string id, float? level = null, bool? muted = null)
        {
            if (!sessions.TryGetValue(id, out var instance))
                return false;
            var session = (ISessionVolume)instance;
            var context = Guid.Empty;
            if (level.HasValue)
                session.SetMasterVolume(Math.Clamp(level.Value, 0, 1), ref context);
            if (muted.HasValue)
                session.SetMute(muted.Value, ref context);
            return true;
        }

        public void Dispose()
        {
            foreach (var instance in sessions.Values)
                Release(instance);
            sessions.Clear();
            Release(volume);
            Release(manager);
            volume = null;
            manager = null;
        }
    }
}
