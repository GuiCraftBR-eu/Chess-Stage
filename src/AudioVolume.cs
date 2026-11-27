using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ChessStage
{
    // Adjust only audio sessions owned by this WebView2 process tree. Streams
    // may live in cross-origin frames, so their media elements are not available
    // to the Chess.com page's JavaScript.
    internal sealed class AudioVolume
    {
        private readonly HashSet<string> appliedSessions = new HashSet<string>();
        private int appliedVolume = -1;

        public int Apply(uint browserProcessId, int volume)
        {
            volume = Math.Max(0, Math.Min(100, volume));
            if (volume != appliedVolume) { appliedSessions.Clear(); appliedVolume = volume; }
            if (browserProcessId == 0) return 0;
            HashSet<uint> processes = ProcessTree(browserProcessId);
            processes.Add((uint)Process.GetCurrentProcess().Id);
            return VisitSessions(processes, delegate(IAudioSessionControl2 session, ISimpleAudioVolume simple)
            {
                string id;
                if (session.GetSessionInstanceIdentifier(out id) < 0 || String.IsNullOrEmpty(id) || appliedSessions.Contains(id)) return false;
                Guid context = Guid.Empty;
                if (simple.SetMasterVolume(volume / 100f, ref context) < 0) return false;
                appliedSessions.Add(id);
                return true;
            });
        }

        // Used by the audio regression test to verify the actual session volume.
        internal static List<float> ReadVolumes(uint processId)
        {
            var values = new List<float>();
            VisitSessions(ProcessTree(processId), delegate(IAudioSessionControl2 session, ISimpleAudioVolume simple)
            {
                float value;
                if (simple.GetMasterVolume(out value) < 0) return false;
                values.Add(value);
                return true;
            });
            return values;
        }

        private static int VisitSessions(HashSet<uint> processIds, Func<IAudioSessionControl2, ISimpleAudioVolume, bool> action)
        {
            int matched = 0;
            object enumeratorObject = null;
            IMMDeviceCollection devices = null;
            try
            {
                enumeratorObject = new MMDeviceEnumerator();
                var enumerator = (IMMDeviceEnumerator)enumeratorObject;
                Marshal.ThrowExceptionForHR(enumerator.EnumAudioEndpoints(0, 1, out devices));
                uint deviceCount;
                Marshal.ThrowExceptionForHR(devices.GetCount(out deviceCount));
                for (uint d = 0; d < deviceCount; d++)
                {
                    IMMDevice device = null;
                    object managerObject = null;
                    IAudioSessionEnumerator sessions = null;
                    try
                    {
                        Marshal.ThrowExceptionForHR(devices.Item(d, out device));
                        Guid iid = typeof(IAudioSessionManager2).GUID;
                        Marshal.ThrowExceptionForHR(device.Activate(ref iid, 23, IntPtr.Zero, out managerObject));
                        var manager = (IAudioSessionManager2)managerObject;
                        Marshal.ThrowExceptionForHR(manager.GetSessionEnumerator(out sessions));
                        int count;
                        Marshal.ThrowExceptionForHR(sessions.GetCount(out count));
                        for (int i = 0; i < count; i++)
                        {
                            IAudioSessionControl control = null;
                            try
                            {
                                if (sessions.GetSession(i, out control) < 0 || control == null) continue;
                                var session = control as IAudioSessionControl2;
                                var simple = control as ISimpleAudioVolume;
                                uint owner;
                                if (session != null && simple != null && session.GetProcessId(out owner) >= 0 && processIds.Contains(owner) && action(session, simple)) matched++;
                            }
                            catch (COMException) { }
                            catch (UnauthorizedAccessException) { }
                            finally { Release(control); }
                        }
                    }
                    catch (COMException) { }
                    catch (UnauthorizedAccessException) { }
                    finally { Release(sessions); Release(managerObject); Release(device); }
                }
            }
            catch (COMException) { }
            catch (UnauthorizedAccessException) { }
            finally { Release(devices); Release(enumeratorObject); }
            return matched;
        }

        private static void Release(object value)
        {
            if (value != null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value);
        }

        private static HashSet<uint> ProcessTree(uint root)
        {
            var result = new HashSet<uint>();
            if (root == 0) return result;
            result.Add(root);
            var links = new List<KeyValuePair<uint, uint>>();
            IntPtr snapshot = CreateToolhelp32Snapshot(2, 0);
            if (snapshot == new IntPtr(-1)) return result;
            try
            {
                var entry = new PROCESSENTRY32();
                entry.dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32));
                if (Process32First(snapshot, ref entry))
                    do { links.Add(new KeyValuePair<uint, uint>(entry.th32ParentProcessID, entry.th32ProcessID)); }
                    while (Process32Next(snapshot, ref entry));
            }
            finally { CloseHandle(snapshot); }
            bool added;
            do
            {
                added = false;
                foreach (var link in links)
                    if (result.Contains(link.Key) && result.Add(link.Value)) added = true;
            } while (added);
            return result;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct PROCESSENTRY32
        {
            public uint dwSize, cntUsage, th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID, cntThreads, th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile;
        }
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool Process32First(IntPtr snapshot, ref PROCESSENTRY32 entry);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool Process32Next(IntPtr snapshot, ref PROCESSENTRY32 entry);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] private class MMDeviceEnumerator { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int flow, uint state, out IMMDeviceCollection devices);
        }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceCollection
        {
            [PreserveSig] int GetCount(out uint count);
            [PreserveSig] int Item(uint index, out IMMDevice device);
        }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, uint context, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
        }
        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioSessionManager2
        {
            [PreserveSig] int GetAudioSessionControl(IntPtr guid, uint flags, out IntPtr control);
            [PreserveSig] int GetSimpleAudioVolume(IntPtr guid, uint flags, out IntPtr volume);
            [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator enumerator);
        }
        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioSessionEnumerator
        {
            [PreserveSig] int GetCount(out int count);
            [PreserveSig] int GetSession(int index, out IAudioSessionControl session);
        }
        [ComImport, Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioSessionControl { }
        [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioSessionControl2
        {
            [PreserveSig] int GetState(out int state);
            [PreserveSig] int GetDisplayName(out IntPtr name);
            [PreserveSig] int SetDisplayName(IntPtr name, IntPtr context);
            [PreserveSig] int GetIconPath(out IntPtr path);
            [PreserveSig] int SetIconPath(IntPtr path, IntPtr context);
            [PreserveSig] int GetGroupingParam(out Guid group);
            [PreserveSig] int SetGroupingParam(ref Guid group, IntPtr context);
            [PreserveSig] int RegisterAudioSessionNotification(IntPtr client);
            [PreserveSig] int UnregisterAudioSessionNotification(IntPtr client);
            [PreserveSig] int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
            [PreserveSig] int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
            [PreserveSig] int GetProcessId(out uint processId);
        }
        [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ISimpleAudioVolume
        {
            [PreserveSig] int SetMasterVolume(float level, ref Guid context);
            [PreserveSig] int GetMasterVolume(out float level);
        }
    }
}
