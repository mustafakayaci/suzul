// Brightness, lock, sleep, recycle bin, battery, disks and network of a Windows PC.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Suzul
{
    /// <summary>The calls into Windows. The tests put a pretend one in its place: they must not lock or darken the PC of whoever runs them.</summary>
    public class Machine
    {
        [StructLayout(LayoutKind.Sequential)] struct POWER { public byte Plugged, Battery, Percent, Flag; public int Left, Full; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct MONITOR { public IntPtr Handle; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Name; }
        [StructLayout(LayoutKind.Sequential)] struct BIN { public int Size; public long Bytes, Items; }
        delegate bool MonitorProc(IntPtr monitor, IntPtr dc, IntPtr area, IntPtr data);
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out POWER p);
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
        [DllImport("powrprof.dll")] static extern bool GetPwrCapabilities(byte[] all);
        [DllImport("powrprof.dll", SetLastError = true)] static extern bool SetSuspendState(bool hibernate, bool force, bool noWake);
        [DllImport("user32.dll", SetLastError = true)] static extern bool LockWorkStation();
        [DllImport("user32.dll")] static extern IntPtr DefWindowProc(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr area, MonitorProc p, IntPtr data);
        [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor, out uint n);
        [DllImport("dxva2.dll", CharSet = CharSet.Unicode)] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor, uint n, [Out] MONITOR[] all);
        [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitor(IntPtr h);
        [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(IntPtr h, out uint least, out uint now, out uint most);
        [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(IntPtr h, uint value);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string root, ref BIN info);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBin(IntPtr owner, string root, uint flags);

        public virtual int? Loudness() { try { bool off; int n = Sound.Level(out off); return off ? 0 : n; } catch (COMException) { return null; } catch (InvalidCastException) { return null; } }

        // ---- brightness

        /// <summary>Every screen that lets itself be set. to: from the brightness now to the wanted one. Returns what they have afterwards; failed: screens that do not take it from the PC.</summary>
        public virtual List<int> Brightness(Func<int, int> to, out int failed)
        {
            var r = new List<int>(); int built = 0, screens = 0;
            BuiltIn(delegate(int now) { built++; return Within(to(now)); }, r);
            var all = new List<IntPtr>(); MonitorProc p = delegate(IntPtr m, IntPtr dc, IntPtr a, IntPtr d) { all.Add(m); return true; }; EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, p, IntPtr.Zero); GC.KeepAlive(p);
            foreach (IntPtr m in all)
            {
                uint n; if (!GetNumberOfPhysicalMonitorsFromHMONITOR(m, out n) || n == 0) continue; var l = new MONITOR[n]; if (!GetPhysicalMonitorsFromHMONITOR(m, n, l)) continue;
                foreach (MONITOR x in l)
                {
                    screens++;
                    try
                    {
                        uint least, now, most; if (!GetMonitorBrightness(x.Handle, out least, out now, out most) || most <= least) continue;
                        int percent = (int)Math.Round((now - least) * 100.0 / (most - least)), want = Within(to(percent)); uint value = least + (uint)Math.Round((most - least) * want / 100.0);
                        if (value == now || SetMonitorBrightness(x.Handle, value)) r.Add(want);
                    }
                    finally { DestroyPhysicalMonitor(x.Handle); }
                }
            }
            failed = Math.Max(0, Math.Max(screens, built) - r.Count); return r;
        }
        static int Within(int v) { return Math.Max(0, Math.Min(100, v)); }

        /// <summary>The screen of a laptop, through Windows' own management interface. Desktops have none, which is no fault.</summary>
        static void BuiltIn(Func<int, int> to, List<int> done)
        {
            object locator = null, service = null;
            try
            {
                locator = Activator.CreateInstance(Type.GetTypeFromProgID("WbemScripting.SWbemLocator", true)); service = Call(locator, "ConnectServer", ".", "root\\wmi");
                var want = new Dictionary<string, int>();
                foreach (object o in (System.Collections.IEnumerable)Call(service, "ExecQuery", "SELECT InstanceName, CurrentBrightness FROM WmiMonitorBrightness WHERE Active=TRUE", "WQL", 0)) want[(string)Get(o, "InstanceName")] = to(Convert.ToInt32(Get(o, "CurrentBrightness"), CultureInfo.InvariantCulture));
                if (want.Count == 0) return;
                foreach (object o in (System.Collections.IEnumerable)Call(service, "ExecQuery", "SELECT * FROM WmiMonitorBrightnessMethods WHERE Active=TRUE", "WQL", 0)) { int v; if (!want.TryGetValue((string)Get(o, "InstanceName"), out v)) continue; Call(o, "WmiSetBrightness", 1, v); done.Add(v); }
            }
            catch (COMException e) { NoSuchScreen(e); } catch (TargetInvocationException e) { if (!(e.InnerException is COMException)) throw; NoSuchScreen((COMException)e.InnerException); }
            finally { if (service != null) Marshal.ReleaseComObject(service); if (locator != null) Marshal.ReleaseComObject(locator); }
        }
        /// <summary>"Not supported", "no such class", "not found": there is no screen of that kind. Anything else is a fault.</summary>
        static void NoSuchScreen(COMException e) { if (e.ErrorCode != unchecked((int)0x8004100C) && e.ErrorCode != unchecked((int)0x80041010) && e.ErrorCode != unchecked((int)0x80041002)) ErrorLog.Write("brightness", e); }
        internal static object Call(object o, string method, params object[] args) { return o.GetType().InvokeMember(method, BindingFlags.InvokeMethod, null, o, args, CultureInfo.InvariantCulture); }
        internal static object Get(object o, string property) { return o.GetType().InvokeMember(property, BindingFlags.GetProperty, null, o, null, CultureInfo.InvariantCulture); }

        // ---- power

        public virtual void Lock() { if (!LockWorkStation()) throw new PlanException("Windows did not lock the computer (" + Marshal.GetLastWin32Error() + ")"); }
        /// <summary>Newer laptops have no other sleep than the one that begins when the screen goes dark.</summary>
        public virtual bool SleepsWithScreen { get { var b = new byte[256]; return GetPwrCapabilities(b) && b[20] != 0; } }          // SYSTEM_POWER_CAPABILITIES.AoAc
        public virtual void Sleep() { if (SetSuspendState(false, false, false)) return; if (!SleepsWithScreen) throw new PlanException("Windows does not let this computer sleep"); ScreenOff(); }
        /// <summary>The first movement of the mouse brings the picture back.</summary>
        public virtual void ScreenOff()
        {
            using (var w = new HiddenWindow()) { System.Threading.Thread.Sleep(600); DefWindowProc(w.Handle, 0x112, new IntPtr(0xF170), new IntPtr(2)); }      // SC_MONITORPOWER; a moment first, so that the key that gave the command does not wake it again
        }
        sealed class HiddenWindow : System.Windows.Forms.NativeWindow, IDisposable { public HiddenWindow() { CreateHandle(new System.Windows.Forms.CreateParams()); } public void Dispose() { DestroyHandle(); } }

        // ---- files

        public virtual long InBin(out double bytes) { var b = new BIN(); b.Size = Marshal.SizeOf(typeof(BIN)); bytes = 0; if (SHQueryRecycleBin(null, ref b) != 0) return -1; bytes = b.Bytes; return b.Items; }
        public virtual bool EmptyBin() { int r = SHEmptyRecycleBin(IntPtr.Zero, null, 7); double x; return r == 0 || InBin(out x) == 0; }        // no question, no progress window, no sound: Süzül has asked already

        /// <summary>All screens as one picture in the folder of Windows' own screenshots. Returns the path.</summary>
        public virtual string Picture()
        {
            Native.RECT r = Native.VirtualScreen(); string folder = Folder(), name = Settings.L("Ekran görüntüsü ", "Screenshot ") + DateTime.Now.ToString("yyyy-MM-dd HHmmss", CultureInfo.InvariantCulture), path = Path.Combine(folder, name + ".png"); for (int i = 2; File.Exists(path); i++) path = Path.Combine(folder, name + " (" + i + ").png");
            using (var b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb)) { using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(r.Left, r.Top, 0, 0, b.Size, CopyPixelOperation.SourceCopy); b.Save(path, ImageFormat.Png); } return path;
        }
        static string Folder()
        {
            string own = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots"); foreach (string f in new FileFinder().Folders("screenshots")) return f; Directory.CreateDirectory(own); return own;
        }

        // ---- only looking

        /// <summary>False: there is none. percent -1: Windows does not know. left: seconds, 0 when unknown.</summary>
        public virtual bool Battery(out int percent, out bool plugged, out int left)
        {
            POWER p; percent = -1; plugged = false; left = 0; if (!GetSystemPowerStatus(out p) || p.Battery == 255 || (p.Battery & 128) != 0) return false; percent = p.Percent > 100 ? -1 : p.Percent; plugged = p.Plugged == 1; left = plugged ? 0 : Math.Max(0, p.Left); return true;
        }
        public virtual List<DiskSpace> Disks()
        {
            var l = new List<DiskSpace>(); foreach (DriveInfo d in DriveInfo.GetDrives()) try { if ((d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Removable) && d.IsReady) l.Add(new DiskSpace { Name = d.Name.Substring(0, 1), Free = d.AvailableFreeSpace, Total = d.TotalSize }); } catch (IOException) { } catch (UnauthorizedAccessException) { } return l;      // an empty card reader
        }
        /// <summary>Windows' own opinion; nothing is sent for it. null: it has none.</summary>
        public virtual bool? Internet(out bool network)
        {
            network = NetworkInterface.GetIsNetworkAvailable(); object o = null;
            try { o = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B"), true)); return Convert.ToBoolean(Get(o, "IsConnectedToInternet"), CultureInfo.InvariantCulture); }
            catch (COMException) { return null; } catch (TargetInvocationException) { return null; } finally { if (o != null) Marshal.ReleaseComObject(o); }
        }
        /// <summary>Only networks that lead somewhere: virtual ones have no gateway.</summary>
        public virtual List<string> Addresses()
        {
            var l = new List<string>(); foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue; IPInterfaceProperties p = n.GetIPProperties(); bool out_ = false; foreach (GatewayIPAddressInformation g in p.GatewayAddresses) out_ |= g.Address.AddressFamily == AddressFamily.InterNetwork && g.Address.ToString() != "0.0.0.0"; if (!out_) continue;
                foreach (UnicastIPAddressInformation a in p.UnicastAddresses) if (a.Address.AddressFamily == AddressFamily.InterNetwork && !l.Contains(a.Address.ToString())) l.Add(a.Address.ToString());
            }
            return l;
        }
        public virtual double UpSeconds() { return GetTickCount64() / 1000.0; }
    }
}
