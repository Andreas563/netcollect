// =====================================================================================
//  NETCOLLECT  -  read-only network collector: spanning tree, LLDP, interfaces, time/NTP,
//                 topology drawing
//
//  * Hosts the topology UI on http://127.0.0.1:<port>/ (loopback only, token protected)
//  * Logs in to switches with the Windows built-in OpenSSH client (ssh.exe) through a
//    Windows pseudo console (ConPTY), exactly like a person typing in a terminal.
//  * READ-ONLY: every line sent to a switch passes ReadOnlyGuard. Only fixed show/get
//    commands, paging-off for the session and 'enable' are allowed; anything else is
//    blocked and logged. Sessions are ended by closing the connection (no logout dialogs).
//  * Passwords typed for a job live in memory only. Saved logins are encrypted with Windows
//    DPAPI (current user) in %LOCALAPPDATA%\NETCOLLECT. All data stays on this PC.
//
//  Builds with the C# compiler that ships with .NET Framework 4.x (C# 5) - see build.cmd.
// =====================================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

[assembly: System.Reflection.AssemblyTitle("NETCOLLECT")]
[assembly: System.Reflection.AssemblyProduct("NETCOLLECT")]
[assembly: System.Reflection.AssemblyDescription("Read-only network collector and topology viewer")]
[assembly: System.Reflection.AssemblyVersion("3.21.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("3.21.0.0")]

namespace NetCollect
{
    // ------------------------------------------------------------------ application / tray
    static class App
    {
        public const string Version = "3.21.0";
        public static string ProgramDir, DataDir, Token, SshPath, SshVersion = "";
        public static int Port;
        public static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
        static NotifyIcon tray;
        static Control uiThread;
        static HttpServer server;
        static string portFile;

        [STAThread]
        static void Main(string[] args)
        {
            Json.MaxJsonLength = int.MaxValue;
            ProgramDir = AppDomain.CurrentDomain.BaseDirectory;
            string dd = Path.Combine(ProgramDir, "datadir.txt");
            DataDir = File.Exists(dd) ? File.ReadAllText(dd).Trim() : "";
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (DataDir == "" || DataDir.TrimEnd('\\').Equals(Path.Combine(home, "STP-Topology"), StringComparison.OrdinalIgnoreCase))
            {
                DataDir = Path.Combine(home, "NETCOLLECT");
                Migrate(Path.Combine(home, "STP-Topology"), DataDir);
            }
            Migrate(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "STP-Topology"), Creds.LocalDir);
            foreach (string sub in new[] { "", "collected", "scans", "backups", "logs" })
                Directory.CreateDirectory(Path.Combine(DataDir, sub));
            portFile = Path.Combine(DataDir, ".port");

            bool created;
            Mutex mutex = new Mutex(true, "Local\\NETCOLLECT-App-v3", out created);
            if (!created)
            {
                // already running and answering: ask that copy to open its window, then leave quietly
                if (RunningCopyAnswers() && SignalRunning()) return;
                // the other copy does not answer (an older version or hung): replace it with this one
                int me = Process.GetCurrentProcess().Id;
                foreach (var p in Process.GetProcessesByName("NETCOLLECT"))
                    if (p.Id != me) { try { Log.Info("replacing unresponsive instance pid " + p.Id); p.Kill(); p.WaitForExit(5000); } catch { } }
                try { if (!mutex.WaitOne(5000)) return; } catch (AbandonedMutexException) { }
            }
            // a second start signals this event; the window is then opened by this (first) copy
            var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            new Thread(delegate () { while (true) { try { showEvent.WaitOne(); OpenUi(); } catch { Thread.Sleep(1000); } } }) { IsBackground = true, Name = "show" }.Start();

            byte[] rnd = new byte[24];
            using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create()) rng.GetBytes(rnd);
            Token = BitConverter.ToString(rnd).Replace("-", "").ToLowerInvariant();

            SshPath = FindSsh();
            ThreadPool.QueueUserWorkItem(delegate { SshVersion = ReadSshVersion(); LoadSshAlgorithms(); });

            server = new HttpServer();
            try { Port = server.Start(); }
            catch (Exception e) { MessageBox.Show("Could not start the local web server: " + e.Message, "NETCOLLECT"); return; }
            File.WriteAllText(portFile, Port.ToString());
            Log.Info("Started v" + Version + " on 127.0.0.1:" + Port + "  data=" + DataDir + "  ssh=" + (SshPath ?? "NOT FOUND"));
            Vault.Init();
            ThreadPool.QueueUserWorkItem(delegate { try { Creds.Upgrade(); Vault.SealOldFiles(); } catch (Exception e) { Log.Error("vault upgrade: " + e.Message); } });
            Scheduler.Start();
            Scheduler.MigrateAutostart();

            Application.EnableVisualStyles();
            uiThread = new Control();
            uiThread.CreateControl();
            IntPtr forceHandle = uiThread.Handle;

            tray = new NotifyIcon();
            string ico = Path.Combine(ProgramDir, "NETCOLLECT.ico");
            tray.Icon = File.Exists(ico) ? new Icon(ico) : SystemIcons.Application;
            tray.Text = "NETCOLLECT";
            var menu = new ContextMenuStrip();
            menu.Items.Add("Open NETCOLLECT", null, delegate { OpenUi(); });
            menu.Items.Add("Open data folder", null, delegate { OpenFolder(DataDir); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, delegate { Quit(); });
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += delegate { OpenUi(); };
            tray.Visible = true;

            if (Array.IndexOf(args, "--background") < 0) OpenUi();
            Application.Run();
            // the message loop has ended (Exit): release the single-instance lock and end the process for sure,
            // so a background thread can never keep a half-closed copy alive that blocks the next start
            try { mutex.ReleaseMutex(); } catch { }
            Environment.Exit(0);
        }

        /// <summary>true when the copy that holds the lock has a working web server (it is not hung or half closed)</summary>
        static bool RunningCopyAnswers()
        {
            for (int i = 0; i < 3; i++)
            {
                try
                {
                    int port = int.Parse(File.ReadAllText(portFile).Trim());
                    var rq = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + port + "/");
                    rq.Timeout = 2500; rq.ReadWriteTimeout = 2500; rq.Proxy = null;
                    using (var rs = (HttpWebResponse)rq.GetResponse()) if ((int)rs.StatusCode == 200) return true;
                }
                catch { }
                Thread.Sleep(400);
            }
            Log.Warn("the running copy does not answer - replacing it");
            return false;
        }

        /// <summary>One-time move of data from the old "STP-Topology" folders (versions 1-2) to the NETCOLLECT folders.</summary>
        static void Migrate(string oldDir, string newDir)
        {
            try
            {
                if (!Directory.Exists(oldDir) || Directory.Exists(newDir)) return;
                try { Directory.Move(oldDir, newDir); return; }
                catch { }
                // something is locked (e.g. an old window still open) - copy what can be copied, leave the rest
                CopyTree(oldDir, newDir);
            }
            catch { }
        }
        static void CopyTree(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string f in Directory.GetFiles(from)) { try { File.Copy(f, Path.Combine(to, Path.GetFileName(f)), false); } catch { } }
            foreach (string d in Directory.GetDirectories(from)) { if (Path.GetFileName(d).Equals("edge-profile", StringComparison.OrdinalIgnoreCase)) continue; try { CopyTree(d, Path.Combine(to, Path.GetFileName(d))); } catch { } }
        }

        const string ShowEventName = "Local\\NETCOLLECT-Show-v3";

        /// <summary>true when a running copy was reached and will open its window</summary>
        static bool SignalRunning()
        {
            for (int i = 0; i < 10; i++)
            {
                try { using (var ev = EventWaitHandle.OpenExisting(ShowEventName)) { ev.Set(); return true; } }
                catch (WaitHandleCannotBeOpenedException) { Thread.Sleep(300); }   // the other copy may still be starting
                catch { break; }
            }
            // copies older than 3.2.3 have no event: open the window ourselves if their web server answers
            try
            {
                int port = int.Parse(File.ReadAllText(portFile).Trim());
                using (var c = new TcpClient())
                {
                    var ar = c.BeginConnect(IPAddress.Loopback, port, null, null);
                    if (ar.AsyncWaitHandle.WaitOne(1500) && c.Connected) { c.EndConnect(ar); Port = port; OpenUi(); return true; }
                }
            }
            catch { }
            return false;
        }

        public static void OpenUi()
        {
            string url = "http://127.0.0.1:" + Port + "/";
            string[] edges = {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) + @"\Microsoft\Edge\Application\msedge.exe",
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + @"\Microsoft\Edge\Application\msedge.exe" };
            foreach (string e in edges)
            {
                if (!File.Exists(e)) continue;
                // own, local Edge profile: not signed in, no sync, no cloud services - keeps project data off Microsoft's servers
                string prof = Path.Combine(Creds.LocalDir, "edge-profile");
                string flags = " --user-data-dir=\"" + prof + "\" --no-first-run --disable-sync --disable-features=msEditorProofing,msUndersideButton,EdgeCollections,msShoppingExp,Translate --disable-background-networking";
                try { Process.Start(new ProcessStartInfo(e, "--app=" + url + " --window-size=1560,980" + flags) { UseShellExecute = false }); return; }
                catch { }
            }
            try { Process.Start(url); } catch { }
        }

        public static void OpenFolder(string dir)
        {
            try { Process.Start("explorer.exe", "\"" + dir + "\""); } catch { }
        }

        public static void Quit()
        {
            Action a = delegate
            {
                Log.Info("Exit requested");
                Jobs.CancelAll();
                try { tray.Visible = false; } catch { }
                try { server.Stop(); } catch { }
                try { File.Delete(portFile); } catch { }
                Application.Exit();
                // never leave a copy behind: if something still holds the process after 4 s, end it
                new Thread(delegate () { Thread.Sleep(4000); Environment.Exit(0); }) { IsBackground = true }.Start();
            };
            if (uiThread != null && uiThread.IsHandleCreated) uiThread.BeginInvoke(a); else a();
        }

        static string FindSsh()
        {
            string win = Environment.GetEnvironmentVariable("WINDIR") ?? @"C:\Windows";
            var cands = new List<string> { Path.Combine(win, @"Sysnative\OpenSSH\ssh.exe"), Path.Combine(win, @"System32\OpenSSH\ssh.exe") };
            foreach (string p in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
                if (p.Trim() != "") cands.Add(Path.Combine(p.Trim(), "ssh.exe"));
            foreach (string c in cands) { try { if (File.Exists(c)) return c; } catch { } }
            return null;
        }

        public static HashSet<string> SshKex = new HashSet<string>(), SshKeys = new HashSet<string>(), SshCiphers = new HashSet<string>(), SshMacs = new HashSet<string>();
        static void LoadSshAlgorithms()
        {
            SshKex = SshQuery("kex"); SshKeys = SshQuery("key"); SshCiphers = SshQuery("cipher"); SshMacs = SshQuery("mac");
            Log.Info("ssh supports kex: " + string.Join(",", SshKex) + " | macs: " + string.Join(",", SshMacs));
        }
        static HashSet<string> SshQuery(string what)
        {
            var r = new HashSet<string>();
            if (SshPath == null) return r;
            try
            {
                var psi = new ProcessStartInfo(SshPath, "-Q " + what) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                using (var p = Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(4000);
                    foreach (string l in o.Split('\n')) if (l.Trim() != "") r.Add(l.Trim());
                }
            }
            catch { }
            return r;
        }
        /// <summary>Old algorithms to append, limited to what this ssh.exe knows (an unknown name makes ssh refuse the option).</summary>
        public static string Legacy(HashSet<string> supported, params string[] wanted)
        {
            var list = wanted.Where(w => supported.Count == 0 || supported.Contains(w)).ToList();
            return list.Count == 0 ? null : "+" + string.Join(",", list);
        }

        static string ReadSshVersion()
        {
            if (SshPath == null) return "";
            try
            {
                var psi = new ProcessStartInfo(SshPath, "-V") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
                using (var p = Process.Start(psi))
                {
                    string e = p.StandardError.ReadToEnd() + p.StandardOutput.ReadToEnd();
                    p.WaitForExit(4000);
                    return e.Trim();
                }
            }
            catch (Exception ex) { return "error: " + ex.Message; }
        }
    }

    static class Log
    {
        static readonly object lk = new object();
        public static void Info(string m) { Write("INFO ", m); }
        public static void Warn(string m) { Write("WARN ", m); }
        public static void Error(string m) { Write("ERROR", m); }
        static void Write(string lvl, string m)
        {
            try
            {
                lock (lk) File.AppendAllText(Path.Combine(App.DataDir, "logs", "app-" + DateTime.Now.ToString("yyyyMMdd") + ".log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + lvl + " " + m + Environment.NewLine);
            }
            catch { }
        }
    }

    static class U
    {
        public static Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }
        public static string S(IDictionary<string, object> d, string k)
        {
            object v; return d != null && d.TryGetValue(k, out v) && v != null ? Convert.ToString(v) : "";
        }
        public static int I(IDictionary<string, object> d, string k, int def)
        {
            object v; int r;
            if (d != null && d.TryGetValue(k, out v) && v != null && int.TryParse(Convert.ToString(v), out r)) return r;
            return def;
        }
        public static bool B(IDictionary<string, object> d, string k)
        {
            object v; return d != null && d.TryGetValue(k, out v) && v is bool && (bool)v;
        }
        public static IEnumerable<Dictionary<string, object>> L(IDictionary<string, object> d, string k)
        {
            object v;
            if (d == null || !d.TryGetValue(k, out v) || v == null) yield break;
            var e = v as IEnumerable;
            if (e == null) yield break;
            foreach (object o in e) { var x = o as Dictionary<string, object>; if (x != null) yield return x; }
        }
        public static List<string> L2(IDictionary<string, object> d, string k)
        {
            var r = new List<string>(); object v;
            if (d == null || !d.TryGetValue(k, out v) || v == null || v is string) return r;
            var e = v as IEnumerable; if (e == null) return r;
            foreach (object o in e) if (o != null) r.Add(o.ToString().Trim());
            return r;
        }
        public static string SafeName(string s)
        {
            s = Regex.Replace(s ?? "", @"[^\w\-. ]", "_").Trim(' ', '.');
            return s == "" ? "unknown" : s;
        }
    }

    // ------------------------------------------------------------------ read-only guard
    static class ReadOnlyGuard
    {
        static readonly Regex[] Allow = {
            new Regex(@"^show(\s+[A-Za-z0-9_\-./:,]+)*$", RegexOptions.IgnoreCase),
            new Regex(@"^get\s+(system\s+status|switch(\s+[a-z0-9\-]+){1,3}|router\s+info\s+routing-table\s+all)$", RegexOptions.IgnoreCase),
            new Regex(@"^diagnose\s+stp\s+instance\s+list$", RegexOptions.IgnoreCase),
            new Regex(@"^terminal\s+(length|width)\s+\d{1,3}$", RegexOptions.IgnoreCase),
            new Regex(@"^no\s+page$", RegexOptions.IgnoreCase),
            new Regex(@"^enable$", RegexOptions.IgnoreCase),
        };
        static readonly Regex Deny = new Regex(@"[|;<>&`$\r\n\t]|\b(redirect|append|tee|write|copy|erase|delete|reload|configure|conf|set|unset|execute|clear|boot|format|debug|reset|shutdown|save)\b", RegexOptions.IgnoreCase);

        public static readonly string[] Description = {
            "Only these command forms can ever be sent to a switch:",
            "  show <words>                 (no pipes, no redirects)",
            "  get system status | get switch <words> | get router info routing-table all   (FortiSwitch)",
            "  diagnose stp instance list   (FortiSwitch)",
            "  terminal length|width <n>, no page   (paging off for this session only)",
            "  enable                       (privileged EXEC, not configuration mode)",
            "Blocked anywhere in a command: | ; < > & ` $ and the words redirect, append, tee, write, copy, erase, delete, reload, configure, conf, set, unset, execute, clear, boot, format, debug, reset, shutdown, save.",
            "Sessions are ended by closing the SSH connection - no logout or save prompts are answered.",
        };

        public static void Check(string cmd)
        {
            string c = (cmd ?? "").Trim();
            bool ok = c != "" && !Deny.IsMatch(cmd) && Allow.Any(r => r.IsMatch(c));
            if (!ok)
            {
                Log.Warn("BLOCKED non-read-only command: " + cmd);
                throw new InvalidOperationException("Blocked by read-only guard: " + cmd);
            }
        }
    }

    static class Profiles
    {
        public static readonly Dictionary<string, string[]> Paging = new Dictionary<string, string[]> {
            { "cisco", new[] { "terminal length 0", "terminal width 511" } },
            { "aruba", new[] { "no page" } },
            { "arubacx", new[] { "no page" } },
            { "fortinet", new string[0] },
        };
        public static readonly Dictionary<string, string[]> Commands = new Dictionary<string, string[]> {
            { "cisco", new[] { "show version", "show running-config", "show startup-config", "show spanning-tree", "show spanning-tree detail", "show spanning-tree summary",
                               "show lldp neighbors detail", "show cdp neighbors detail", "show etherchannel summary", "show interfaces status",
                               "show ip interface brief", "show ip route", "show interfaces", "show interfaces transceiver", "show clock", "show ntp status", "show switch",
                               "show ip ospf neighbor", "show ip bgp summary", "show standby brief", "show vrrp brief" } },
            { "aruba", new[] { "show system", "show running-config", "show config", "show spanning-tree", "show spanning-tree detail", "show spanning-tree mst-config",
                               "show lldp info remote-device", "show trunks", "show interfaces brief", "show interfaces transceivers detail", "show ip route", "show time", "show ntp status", "show sntp", "show vsf", "show stacking",
                               "show ip ospf neighbor", "show vrrp" } },
            { "arubacx", new[] { "show system", "show running-config", "show startup-config", "show spanning-tree", "show spanning-tree detail", "show spanning-tree summary root",
                                 "show spanning-tree mst-config", "show spanning-tree mst", "show spanning-tree inconsistent-ports", "show lldp neighbor-info",
                                 "show lldp neighbor-info detail", "show lacp aggregates", "show interface brief", "show interface", "show interface transceiver detail",
                                 "show ip interface brief", "show ip route", "show ip route all-vrfs", "show clock", "show ntp status", "show vsf", "show vsx status",
                                 "show ip ospf neighbors all-vrfs", "show bgp all summary", "show vrrp brief" } },
            { "fortinet", new[] { "get system status", "show", "get switch stp settings", "diagnose stp instance list",
                                  "get switch lldp neighbors-summary", "get switch lldp neighbors-detail", "get switch trunk", "get switch modules detail", "get router info routing-table all" } },
        };
        static Profiles()
        {   // fail fast if someone edits a profile into something that is not read-only
            foreach (var kv in Paging) foreach (var c in kv.Value) ReadOnlyGuard.Check(c);
            foreach (var kv in Commands) foreach (var c in kv.Value) ReadOnlyGuard.Check(c);
        }
    }

    // ------------------------------------------------------------------ pseudo console (ConPTY)
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct COORD { public short X; public short Y; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct STARTUPINFO
        {
            public int cb; public string lpReserved; public string lpDesktop; public string lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }
        [StructLayout(LayoutKind.Sequential)]
        public struct STARTUPINFOEX { public STARTUPINFO StartupInfo; public IntPtr lpAttributeList; }
        [StructLayout(LayoutKind.Sequential)]
        public struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }

        public const uint EXTENDED_STARTUPINFO_PRESENT = 0x00080000;
        public static readonly IntPtr PROC_THREAD_ATTRIBUTE_PSEUDOCONSOLE = (IntPtr)0x00020016;

        [DllImport("kernel32.dll", SetLastError = true)] public static extern int CreatePseudoConsole(COORD size, SafeFileHandle hInput, SafeFileHandle hOutput, uint dwFlags, out IntPtr phPC);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern void ClosePseudoConsole(IntPtr hPC);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool CreatePipe(out SafeFileHandle hReadPipe, out SafeFileHandle hWritePipe, IntPtr lpPipeAttributes, int nSize);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool InitializeProcThreadAttributeList(IntPtr lpAttributeList, int dwAttributeCount, int dwFlags, ref IntPtr lpSize);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool UpdateProcThreadAttribute(IntPtr lpAttributeList, uint dwFlags, IntPtr attribute, IntPtr lpValue, IntPtr cbSize, IntPtr lpPreviousValue, IntPtr lpReturnSize);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern void DeleteProcThreadAttributeList(IntPtr lpAttributeList);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool CreateProcessW(string lpApplicationName, StringBuilder lpCommandLine, IntPtr lpProcessAttributes, IntPtr lpThreadAttributes,
            bool bInheritHandles, uint dwCreationFlags, IntPtr lpEnvironment, string lpCurrentDirectory, ref STARTUPINFOEX lpStartupInfo, out PROCESS_INFORMATION lpProcessInformation);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern uint WaitForSingleObject(IntPtr h, uint ms);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool TerminateProcess(IntPtr h, uint code);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool GetExitCodeProcess(IntPtr h, out uint code);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] public static extern IntPtr GetProcAddress(IntPtr hModule, string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandleW(string name);

        public static bool ConPtySupported()
        {
            try { return GetProcAddress(GetModuleHandleW("kernel32.dll"), "CreatePseudoConsole") != IntPtr.Zero; } catch { return false; }
        }
    }

    /// <summary>A CLI session to a switch: ssh.exe in a pseudo console, or (only if the user allowed it) telnet.</summary>
    interface ICliSession : IDisposable
    {
        int Length { get; }
        string TextFrom(int pos);
        bool Exited { get; }
        string ExitCode { get; }
        void SendCommand(string cmd);
        void SendSecret(string s);
        void SendKey(char k);
    }

    /// <summary>Minimal telnet client (RFC 854): refuses every option except echo / suppress-go-ahead from the switch.
    /// Used only when the user ticked "Try telnet if SSH fails". Commands pass the same read-only guard as SSH.</summary>
    sealed class TelnetSession : ICliSession
    {
        readonly TcpClient tcp; readonly NetworkStream ns; readonly Thread reader;
        readonly StringBuilder raw = new StringBuilder(); readonly object lk = new object(), wlk = new object();
        volatile bool closed; bool disposed;
        public TelnetSession(string host, int port, int timeoutMs)
        {
            tcp = new TcpClient();
            var ar = tcp.BeginConnect(host, port, null, null);
            if (!ar.AsyncWaitHandle.WaitOne(timeoutMs)) { try { tcp.Close(); } catch { } throw new CollectFailed("telnet: connection timed out (port " + port + ")"); }
            try { tcp.EndConnect(ar); }
            catch (SocketException e) { try { tcp.Close(); } catch { } throw new CollectFailed("telnet: " + (e.SocketErrorCode == SocketError.ConnectionRefused ? "connection refused - telnet is not enabled on the switch" : e.Message)); }
            tcp.NoDelay = true;
            ns = tcp.GetStream();
            reader = new Thread(Read) { IsBackground = true, Name = "telnet " + host };
            reader.Start();
        }
        void Read()
        {
            var buf = new byte[8192]; var text = new List<byte>();
            int state = 0; byte verb = 0;   // 0 data, 1 after IAC, 2 after IAC verb, 3 in SB, 4 IAC in SB
            try
            {
                while (true)
                {
                    int n = ns.Read(buf, 0, buf.Length);
                    if (n <= 0) break;
                    text.Clear();
                    for (int i = 0; i < n; i++)
                    {
                        byte b = buf[i];
                        switch (state)
                        {
                            case 0: if (b == 255) state = 1; else if (b != 0) text.Add(b); break;
                            case 1:
                                if (b == 255) { text.Add(255); state = 0; }
                                else if (b == 250) state = 3;
                                else if (b >= 251 && b <= 254) { verb = b; state = 2; }
                                else state = 0;
                                break;
                            case 2:
                                // WILL echo / suppress-go-ahead: accept; anything else: refuse
                                if (verb == 251) Send(new byte[] { 255, (byte)((b == 1 || b == 3) ? 253 : 254), b });
                                else if (verb == 253) Send(new byte[] { 255, (byte)(b == 3 ? 251 : 252), b });
                                state = 0; break;
                            case 3: if (b == 255) state = 4; break;
                            case 4: state = b == 240 ? 0 : 3; break;
                        }
                    }
                    if (text.Count > 0) { string t = Encoding.UTF8.GetString(text.ToArray()); lock (lk) raw.Append(t); }
                }
            }
            catch { }
            closed = true;
        }
        void Send(byte[] b) { lock (wlk) { try { ns.Write(b, 0, b.Length); ns.Flush(); } catch { closed = true; } } }
        void Write(string s)
        {
            var o = new List<byte>();
            foreach (byte b in Encoding.UTF8.GetBytes(s)) { o.Add(b); if (b == 255) o.Add(255); }
            Send(o.ToArray());
        }
        public int Length { get { lock (lk) return raw.Length; } }
        public string TextFrom(int pos) { lock (lk) { if (pos < 0) pos = 0; if (pos > raw.Length) pos = raw.Length; return raw.ToString(pos, raw.Length - pos); } }
        public bool Exited { get { return closed; } }
        public string ExitCode { get { return closed ? "closed" : "open"; } }
        public void SendCommand(string cmd) { ReadOnlyGuard.Check(cmd); Write(cmd + "\r\n"); }
        public void SendSecret(string s) { if (s.IndexOf('\r') >= 0 || s.IndexOf('\n') >= 0) throw new InvalidOperationException("invalid secret"); Write(s + "\r\n"); }
        public void SendKey(char k) { if (k != '\r' && k != ' ') throw new InvalidOperationException("key not allowed"); Write(k == '\r' ? "\r\n" : " "); }
        public void Dispose()
        {
            if (disposed) return; disposed = true; closed = true;
            try { ns.Close(); } catch { }
            try { tcp.Close(); } catch { }
        }
    }

    sealed class PtySession : ICliSession
    {
        IntPtr hPC = IntPtr.Zero, attrList = IntPtr.Zero;
        Native.PROCESS_INFORMATION pi;
        FileStream input, output;
        Thread reader;
        readonly StringBuilder raw = new StringBuilder();
        readonly object lk = new object();
        bool disposed;

        public PtySession(string exe, string args, short cols, short rows)
        {
            SafeFileHandle inRead = null, inWrite = null, outRead = null, outWrite = null;
            try
            {
                if (!Native.CreatePipe(out inRead, out inWrite, IntPtr.Zero, 0)) throw new Win32Exception();
                if (!Native.CreatePipe(out outRead, out outWrite, IntPtr.Zero, 0)) throw new Win32Exception();
                var size = new Native.COORD { X = cols, Y = rows };
                int hr = Native.CreatePseudoConsole(size, inRead, outWrite, 0, out hPC);
                if (hr != 0) throw new Exception("CreatePseudoConsole failed (0x" + hr.ToString("X8") + ")");

                IntPtr lpSize = IntPtr.Zero;
                Native.InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref lpSize);
                attrList = Marshal.AllocHGlobal(lpSize);
                if (!Native.InitializeProcThreadAttributeList(attrList, 1, 0, ref lpSize)) throw new Win32Exception();
                if (!Native.UpdateProcThreadAttribute(attrList, 0, Native.PROC_THREAD_ATTRIBUTE_PSEUDOCONSOLE, hPC, (IntPtr)IntPtr.Size, IntPtr.Zero, IntPtr.Zero))
                    throw new Win32Exception();

                var si = new Native.STARTUPINFOEX();
                si.StartupInfo.cb = Marshal.SizeOf(typeof(Native.STARTUPINFOEX));
                si.lpAttributeList = attrList;
                var cmd = new StringBuilder("\"" + exe + "\" " + args);
                if (!Native.CreateProcessW(null, cmd, IntPtr.Zero, IntPtr.Zero, false, Native.EXTENDED_STARTUPINFO_PRESENT, IntPtr.Zero, null, ref si, out pi))
                    throw new Win32Exception();

                inRead.Dispose(); inRead = null;      // the pseudo console owns its ends now
                outWrite.Dispose(); outWrite = null;
                input = new FileStream(inWrite, FileAccess.Write, 1);
                output = new FileStream(outRead, FileAccess.Read, 1);
                reader = new Thread(ReadLoop) { IsBackground = true, Name = "pty-reader" };
                reader.Start();
            }
            catch
            {
                if (inRead != null) inRead.Dispose();
                if (outWrite != null) outWrite.Dispose();
                if (input == null && inWrite != null) inWrite.Dispose();
                if (output == null && outRead != null) outRead.Dispose();
                Dispose();
                throw;
            }
        }

        void ReadLoop()
        {
            var buf = new byte[16384];
            var dec = Encoding.UTF8.GetDecoder();
            var chars = new char[16384 + 16];
            while (true)
            {
                int n;
                try { n = output.Read(buf, 0, buf.Length); } catch { break; }
                if (n <= 0) break;
                int c = dec.GetChars(buf, 0, n, chars, 0);
                lock (lk) raw.Append(chars, 0, c);
            }
        }

        public int Length { get { lock (lk) return raw.Length; } }
        public string TextFrom(int pos)
        {
            lock (lk)
            {
                if (pos < 0) pos = 0;
                if (pos > raw.Length) pos = raw.Length;
                return raw.ToString(pos, raw.Length - pos);
            }
        }
        public bool Exited { get { return pi.hProcess == IntPtr.Zero || Native.WaitForSingleObject(pi.hProcess, 0) == 0; } }
        public string ExitCode { get { uint c; return pi.hProcess != IntPtr.Zero && Native.GetExitCodeProcess(pi.hProcess, out c) ? c.ToString() : "?"; } }

        void Write(string s)
        {
            byte[] b = Encoding.UTF8.GetBytes(s);
            input.Write(b, 0, b.Length);
            input.Flush();
        }
        /// <summary>Send a command line. Every command passes the read-only guard.</summary>
        public void SendCommand(string cmd) { ReadOnlyGuard.Check(cmd); Write(cmd + "\r"); }
        /// <summary>Answer a login / enable prompt (username or password). Never logged.</summary>
        public void SendSecret(string s) { if (s.IndexOf('\r') >= 0 || s.IndexOf('\n') >= 0) throw new InvalidOperationException("invalid secret"); Write(s + "\r"); }
        /// <summary>Only Enter and Space can be sent as keys (prompt refresh / pager).</summary>
        public void SendKey(char k) { if (k != '\r' && k != ' ') throw new InvalidOperationException("key not allowed"); Write(k.ToString()); }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try { if (pi.hProcess != IntPtr.Zero && !Exited) Native.TerminateProcess(pi.hProcess, 0); } catch { }
            IntPtr pc = hPC; hPC = IntPtr.Zero;
            if (pc != IntPtr.Zero)
            {
                var t = new Thread(delegate () { try { Native.ClosePseudoConsole(pc); } catch { } }) { IsBackground = true };
                t.Start(); t.Join(4000);
            }
            try { if (input != null) input.Dispose(); } catch { }
            try { if (reader != null) reader.Join(2000); } catch { }
            try { if (output != null) output.Dispose(); } catch { }
            if (pi.hProcess != IntPtr.Zero) { Native.CloseHandle(pi.hProcess); pi.hProcess = IntPtr.Zero; }
            if (pi.hThread != IntPtr.Zero) { Native.CloseHandle(pi.hThread); pi.hThread = IntPtr.Zero; }
            if (attrList != IntPtr.Zero) { try { Native.DeleteProcThreadAttributeList(attrList); } catch { } Marshal.FreeHGlobal(attrList); attrList = IntPtr.Zero; }
        }
    }

    static class Vt
    {
        static readonly Regex Osc = new Regex(@"\x1b\][^\x07\x1b]*(\x07|\x1b\\)");
        static readonly Regex CsiC = new Regex(@"\x1b\[(\d*)C");
        static readonly Regex Cup = new Regex(@"\x1b\[\d*(;\d*)?[Hf]");
        static readonly Regex Csi = new Regex(@"\x1b\[[0-9;?]*[ -/]*[@-~]");
        static readonly Regex Esc2 = new Regex(@"\x1b[()][0-9A-Za-z]|\x1b[=>78DEHMNOZc]");
        static readonly Regex Pager = new Regex(@"^[ \t]*(-+ ?more ?-+.*|<-+ more -+>.*|press any key to continue.*)$", RegexOptions.IgnoreCase | RegexOptions.Multiline);

        public static string Clean(string s)
        {
            s = Osc.Replace(s, "");
            s = CsiC.Replace(s, m => new string(' ', m.Groups[1].Value == "" ? 1 : Math.Min(2000, int.Parse(m.Groups[1].Value))));
            s = Cup.Replace(s, "\n");
            s = Csi.Replace(s, "");
            s = Esc2.Replace(s, "");
            s = Regex.Replace(s, "\r+\n", "\n").Replace('\r', '\n');
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (c == '\b') { if (sb.Length > 0 && sb[sb.Length - 1] != '\n') sb.Length--; }
                else if (c == '\0' || c == '\x07' || c == '\x1b') { }
                else sb.Append(c);
            }
            return sb.ToString();
        }
        public static string StripPager(string s) { return Pager.Replace(s, ""); }
        public static string LastLine(string s)
        {
            var lines = s.Split('\n');
            for (int i = lines.Length - 1; i >= 0; i--) if (lines[i].Trim() != "") return lines[i].Trim();
            return "";
        }
    }

    // ------------------------------------------------------------------ jobs
    sealed class Job
    {
        public string Id, Type, SiteId, SiteName;
        public volatile string State = "running";
        public volatile bool Cancel;
        public int Total, Done;
        public readonly List<Dictionary<string, object>> Items = new List<Dictionary<string, object>>();
        public readonly List<string> Log = new List<string>();
        public readonly List<Dictionary<string, object>> Outputs = new List<Dictionary<string, object>>();
        public readonly object Lk = new object();
        public string ResultFile = "";
        public bool Scheduled;
        /// <summary>collect: every switch logs in at once; this limits how many run their commands at the same time ("Parallel sessions")</summary>
        public SemaphoreSlim Gate;
        public const int MaxLogins = 48;

        public void AddLog(string m)
        {
            lock (Lk) Log.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + m);
            NetCollect.Log.Info("[" + Type + " " + Id + "] " + m);
        }
        public void Set(Dictionary<string, object> item, string status, string msg)
        {
            lock (Lk) { item["status"] = status; item["msg"] = msg; }
        }
        public Dictionary<string, object> Snapshot(int outSince, int logSince)
        {
            lock (Lk)
            {
                return U.D("id", Id, "type", Type, "state", State, "total", Total, "done", Done, "siteId", SiteId,
                    "items", Items.Select(i => new Dictionary<string, object>(i)).ToList(),
                    "log", Log.Skip(Math.Max(0, logSince)).ToList(), "logCount", Log.Count,
                    "outputs", Outputs.Skip(Math.Max(0, outSince)).ToList(), "outCount", Outputs.Count, "resultFile", ResultFile);
            }
        }
    }

    static class Jobs
    {
        static readonly Dictionary<string, Job> all = new Dictionary<string, Job>();
        public static Job Create(string type, string siteId, string siteName)
        {
            var j = new Job { Id = Guid.NewGuid().ToString("N").Substring(0, 10), Type = type, SiteId = siteId, SiteName = siteName };
            lock (all) all[j.Id] = j;
            return j;
        }
        public static Job Get(string id) { Job j; lock (all) all.TryGetValue(id ?? "", out j); return j; }
        public static void CancelAll() { lock (all) foreach (var j in all.Values) j.Cancel = true; }
        public static bool AnyRunning(string type) { lock (all) return all.Values.Any(j => j.Type == type && j.State == "running"); }
        public static void Start(Job j, ThreadStart work)
        {
            var t = new Thread(delegate ()
            {
                try { work(); if (j.State == "running") j.State = j.Cancel ? "cancelled" : "done"; }
                catch (Exception e) { j.AddLog("ERROR: " + e.Message); NetCollect.Log.Error(e.ToString()); j.State = "failed"; }
            }) { IsBackground = true, Name = j.Type + "-" + j.Id };
            t.Start();
        }
        public static void Parallel<T>(IList<T> list, int workers, Action<T> act, Job job)
        {
            int idx = -1;
            var threads = new List<Thread>();
            for (int w = 0; w < Math.Max(1, Math.Min(workers, list.Count)); w++)
            {
                var t = new Thread(delegate ()
                {
                    int i;
                    while ((i = Interlocked.Increment(ref idx)) < list.Count && !job.Cancel)
                    {
                        try { act(list[i]); } catch (Exception e) { NetCollect.Log.Error(e.ToString()); }
                    }
                }) { IsBackground = true };
                threads.Add(t); t.Start();
            }
            foreach (var t in threads) t.Join();
        }
    }

    // ------------------------------------------------------------------ network scan
    static class Scanner
    {
        public static List<string> Expand(string spec, List<string> notes)
        {
            var res = new List<string>();
            foreach (string raw in Regex.Split(spec ?? "", @"[\s,;]+"))
            {
                string t = raw.Trim(); if (t == "") continue;
                Match m;
                if ((m = Regex.Match(t, @"^(\d+\.\d+\.\d+\.)(\d+)-(\d+)$")).Success)
                {
                    int a = int.Parse(m.Groups[2].Value), b = int.Parse(m.Groups[3].Value);
                    for (int i = a; i <= b && i <= 255; i++) res.Add(m.Groups[1].Value + i);
                }
                else if ((m = Regex.Match(t, @"^(\d+\.\d+\.\d+\.\d+)/(\d+)$")).Success)
                {
                    IPAddress ip; int bits = int.Parse(m.Groups[2].Value);
                    if (!IPAddress.TryParse(m.Groups[1].Value, out ip) || bits < 16 || bits > 32) { notes.Add("skipped " + t + " (use /16 to /32)"); continue; }
                    byte[] bb = ip.GetAddressBytes();
                    uint n = ((uint)bb[0] << 24) | ((uint)bb[1] << 16) | ((uint)bb[2] << 8) | bb[3];
                    uint mask = 0xFFFFFFFFu << (32 - bits);
                    uint net = n & mask, count = 1u << (32 - bits);
                    uint first = bits >= 31 ? 0u : 1u, last = bits >= 31 ? count - 1 : count - 2;
                    for (uint i = first; i <= last; i++)
                    {
                        uint v = net + i;
                        res.Add(((v >> 24) & 255) + "." + ((v >> 16) & 255) + "." + ((v >> 8) & 255) + "." + (v & 255));
                    }
                }
                else if (Regex.IsMatch(t, @"^\d+\.\d+\.\d+\.\d+$")) res.Add(t);
                else notes.Add("not understood: " + t);
            }
            return res.Distinct().ToList();
        }

        static HashSet<string> PingAlive(Job job, List<string> ips, int timeoutMs)
        {
            var alive = new HashSet<string>();
            Jobs.Parallel(ips, 32, ip =>
            {
                try { using (var pg = new System.Net.NetworkInformation.Ping()) if (pg.Send(ip, timeoutMs).Status == System.Net.NetworkInformation.IPStatus.Success) lock (alive) alive.Add(ip); }
                catch { }
            }, job);
            return alive;
        }

        static List<string> Sweep(Job job, List<string> ips, int port, int timeoutMs, int chunkSize = 200, bool progress = true, int staggerMs = 0)
        {
            var open = new List<string>();
            for (int i = 0; i < ips.Count && !job.Cancel; i += chunkSize)
            {
                var chunk = ips.Skip(i).Take(chunkSize).ToList();
                var socks = new List<Tuple<string, Socket, IAsyncResult>>();
                foreach (var ip in chunk)
                {
                    try
                    {
                        var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                        socks.Add(Tuple.Create(ip, s, s.BeginConnect(IPAddress.Parse(ip), port, null, null)));
                        if (staggerMs > 0) Thread.Sleep(staggerMs);
                    }
                    catch { }
                }
                DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
                foreach (var t in socks)
                {
                    int left = (int)(deadline - DateTime.UtcNow).TotalMilliseconds;
                    if (left > 0) t.Item3.AsyncWaitHandle.WaitOne(left);
                }
                foreach (var t in socks)
                {
                    try { if (t.Item3.IsCompleted) { t.Item2.EndConnect(t.Item3); if (t.Item2.Connected) open.Add(t.Item1); } } catch { }
                    try { t.Item2.Close(); } catch { }
                }
                if (progress) lock (job.Lk) job.Done = Math.Min(ips.Count, i + chunk.Count);
            }
            return open;
        }

        static Dictionary<string, string> ArpTable()
        {
            var r = new Dictionary<string, string>();
            try
            {
                var psi = new ProcessStartInfo("arp", "-a") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
                using (var p = Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(5000);
                    foreach (Match m in Regex.Matches(o, @"(\d+\.\d+\.\d+\.\d+)\s+([0-9a-fA-F]{2}(?:-[0-9a-fA-F]{2}){5})"))
                        r[m.Groups[1].Value] = m.Groups[2].Value.Replace('-', ':').ToUpperInvariant();
                }
            }
            catch { }
            return r;
        }

        static string Banner(string ip)
        {
            try
            {
                using (var c = new TcpClient())
                {
                    var ar = c.BeginConnect(ip, 22, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(1500)) return "";
                    c.EndConnect(ar);
                    c.ReceiveTimeout = 2500;
                    var buf = new byte[256];
                    int n = c.GetStream().Read(buf, 0, buf.Length);
                    return Encoding.ASCII.GetString(buf, 0, n).Trim();
                }
            }
            catch { return ""; }
        }

        static string Dns(string ip)
        {
            try
            {
                var ar = System.Net.Dns.BeginGetHostEntry(ip, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(1500)) return "";
                string h = System.Net.Dns.EndGetHostEntry(ar).HostName;
                return h == ip ? "" : h;
            }
            catch { return ""; }
        }

        static void Tlv(List<byte> l, byte type, byte[] v)
        {
            l.Add(type);
            int n = v.Length;
            if (n < 128) l.Add((byte)n);
            else if (n < 256) { l.Add(0x81); l.Add((byte)n); }
            else { l.Add(0x82); l.Add((byte)(n >> 8)); l.Add((byte)(n & 255)); }
            l.AddRange(v);
        }

        static Dictionary<string, string> Snmp(string ip, string community)
        {
            var res = new Dictionary<string, string>();
            if (string.IsNullOrEmpty(community)) return res;
            byte[][] oids = { new byte[] { 0x2B, 6, 1, 2, 1, 1, 1, 0 }, new byte[] { 0x2B, 6, 1, 2, 1, 1, 5, 0 } };
            string[] keys = { "descr", "name" };
            var vbl = new List<byte>();
            foreach (var o in oids) { var vb = new List<byte>(); Tlv(vb, 0x06, o); vb.Add(0x05); vb.Add(0x00); Tlv(vbl, 0x30, vb.ToArray()); }
            var pdu = new List<byte>();
            Tlv(pdu, 0x02, new byte[] { 0x12, 0x34 }); Tlv(pdu, 0x02, new byte[] { 0 }); Tlv(pdu, 0x02, new byte[] { 0 }); Tlv(pdu, 0x30, vbl.ToArray());
            var msg = new List<byte>();
            Tlv(msg, 0x02, new byte[] { 1 }); Tlv(msg, 0x04, Encoding.ASCII.GetBytes(community)); Tlv(msg, 0xA0, pdu.ToArray());
            var pkt = new List<byte>(); Tlv(pkt, 0x30, msg.ToArray());
            byte[] p = pkt.ToArray(), r;
            try
            {
                using (var u = new UdpClient())
                {
                    u.Client.ReceiveTimeout = 1500;
                    u.Send(p, p.Length, ip, 161);
                    var ep = new IPEndPoint(IPAddress.Any, 0);
                    r = u.Receive(ref ep);
                }
            }
            catch { return res; }
            for (int k = 0; k < 2; k++)
            {
                byte[] o = oids[k];
                for (int i = 0; i + o.Length + 3 < r.Length; i++)
                {
                    if (r[i] != 0x06 || r[i + 1] != o.Length) continue;
                    bool hit = true;
                    for (int j = 0; j < o.Length; j++) if (r[i + 2 + j] != o[j]) { hit = false; break; }
                    if (!hit) continue;
                    int q = i + 2 + o.Length;
                    if (r[q] == 0x04)
                    {
                        int len = r[q + 1], st = q + 2;
                        if (len == 0x81) { len = r[q + 2]; st = q + 3; } else if (len == 0x82) { len = r[q + 2] * 256 + r[q + 3]; st = q + 4; }
                        if (st + len <= r.Length) res[keys[k]] = Encoding.UTF8.GetString(r, st, len).Replace("\r", " ").Replace("\n", " ").Trim();
                    }
                    break;
                }
            }
            return res;
        }

        static readonly string[] HpeOui = { "00:0B:86", "00:1A:1E", "00:24:6C", "04:BD:88", "18:64:72", "20:4C:03", "24:DE:C6", "34:FC:B9", "40:E3:D6", "6C:F3:7F",
            "70:3A:0E", "84:D4:7E", "88:3A:30", "94:B4:0F", "9C:1C:12", "AC:A3:1E", "B4:5D:50", "D0:15:A6", "F0:5C:19", "00:1C:2E", "00:21:F7", "00:26:F1",
            "10:4F:58", "1C:98:EC", "38:21:C7", "3C:A8:2A", "40:B9:3C", "54:80:28", "64:E8:81", "68:CC:AE", "7C:A8:EC", "98:F2:B3", "B0:B8:67", "B8:D4:E7",
            "E0:07:1B", "EC:EB:B8", "EC:9B:8B", "F4:03:43", "F8:60:F0", "08:F1:EA", "3C:4A:92", "94:57:A5", "A0:D3:C1", "D4:C9:EF" };
        static readonly string[] FortiOui = { "00:09:0F", "04:D5:90", "08:5B:0E", "70:4C:A5", "90:6C:AC", "94:F3:92", "E0:23:FF", "E8:1C:BA", "00:0E:B6" };

        public static string Guess(string banner, string descr, string mac, out string how)
        {
            string t = banner + " " + descr;
            how = descr != "" ? "SNMP" : "SSH banner";
            if (Regex.IsMatch(t, @"ArubaOS-CX|AOS-CX|\b(PL|FL|LL|GL|XL|TL|DL|ML|RL)\.10\.", RegexOptions.IgnoreCase)) return "arubacx";
            if (Regex.IsMatch(t, @"Cisco", RegexOptions.IgnoreCase)) return "cisco";
            if (Regex.IsMatch(t, @"FortiSwitch|FortiSSH|Fortinet|FortiGate", RegexOptions.IgnoreCase)) return "fortinet";
            if (Regex.IsMatch(t, @"ProCurve|ArubaOS|Aruba JL|HP J\d|Mocana|\b(WC|KB|YA|YB|WB|RA|KA|YC)\.1\d\.", RegexOptions.IgnoreCase)) return "aruba";
            string oui = (mac ?? "").Length >= 8 ? mac.Substring(0, 8) : "";
            if (oui != "")
            {
                how = "MAC vendor";
                if (FortiOui.Contains(oui)) return "fortinet";
                if (HpeOui.Contains(oui)) return Regex.IsMatch(banner, "OpenSSH", RegexOptions.IgnoreCase) ? "arubacx" : "aruba";
            }
            how = "";
            return "";
        }

        public static void Run(Job job, string subnets, string community, Action<Dictionary<string, object>> onFound = null, bool telnetToo = false)
        {
            var notes = new List<string>();
            var ips = Expand(subnets, notes);
            foreach (var n in notes) job.AddLog("Note: " + n);
            if (ips.Count > 65536) { job.AddLog("Too many addresses (" + ips.Count + "). Use smaller ranges."); job.State = "failed"; return; }
            job.Total = ips.Count;
            job.AddLog("Sweeping " + ips.Count + " address(es) for SSH on TCP/22" + (telnetToo ? " and telnet on TCP/23" : "") + ": 32 at a time - ping first, then SSH with 3 s timeout and a second try (6 s for hosts that answer ping) ...");
            var arp = ArpTable();
            int found = 0;
            for (int c = 0; c < ips.Count && !job.Cancel; c += 32)
            {
                var chunk = ips.Skip(c).Take(32).ToList();
                // careful sweep, 32 addresses at a time:
                // 1. ping them (fills the ARP cache, so the TCP connects that follow are not lost while ARP resolves)
                var alive = PingAlive(job, chunk, 1500);
                // 2. TCP/22, 3 s, connects started 10 ms apart
                var open = Sweep(job, chunk, 22, 3000, 16, false, 10);
                // 3. a host that answers ping but not yet SSH gets a slow second try (6 s), the rest a second try (4 s)
                var slow = chunk.Except(open).Where(alive.Contains).ToList();
                if (slow.Count > 0 && !job.Cancel) open.AddRange(Sweep(job, slow, 22, 6000, 8, false, 20));
                var again = chunk.Except(open).Except(slow).ToList();
                if (again.Count > 0 && !job.Cancel) open.AddRange(Sweep(job, again, 22, 4000, 16, false, 10));
                var tel = new List<string>();
                if (telnetToo && !job.Cancel) { var rest = chunk.Except(open).ToList(); if (rest.Count > 0) tel = Sweep(job, rest, 23, 3000, 16, false, 10); }
                lock (job.Lk) job.Done = Math.Min(ips.Count, c + chunk.Count);
                if (open.Count + tel.Count > 0) { found += open.Count + tel.Count; job.AddLog("found " + string.Join(", ", open.Concat(tel)) + " - identifying" + (onFound != null ? " and collecting" : "")); arp = ArpTable(); }
                var tlist = new HashSet<string>(tel);
                Jobs.Parallel(open.Concat(tel).ToList(), 24, ip => Identify(job, ip, community, arp, tlist.Contains(ip), onFound), job);
            }
            job.AddLog(found + " host(s) answer on SSH" + (telnetToo ? " / telnet" : "") + ".");
            FinishScan(job);
        }

        static void Identify(Job job, string ip, string community, Dictionary<string, string> arp, bool telnetOnly, Action<Dictionary<string, object>> onFound)
        {
            {
                string banner = telnetOnly ? "" : Banner(ip);
                var snmp = Snmp(ip, community);
                string dns = Dns(ip), mac;
                arp.TryGetValue(ip, out mac);
                string descr = snmp.ContainsKey("descr") ? snmp["descr"] : "";
                string name = snmp.ContainsKey("name") && snmp["name"] != "" ? snmp["name"] : dns != "" ? dns.Split('.')[0] : "";
                string how;
                string vendor = Guess(banner, descr, mac ?? "", out how);
                var item = U.D("ip", ip, "hostname", name, "vendor", vendor, "how", how + (telnetOnly ? (how != "" ? ", " : "") + "telnet only" : ""), "banner", banner, "sysdescr", descr, "mac", mac ?? "", "dns", dns);
                lock (job.Lk) job.Items.Add(item);
                if (onFound != null) { try { onFound(item); } catch (Exception e) { NetCollect.Log.Error(e.ToString()); } }
            }
        }

        static void FinishScan(Job job)
        {
            List<Dictionary<string, object>> items;
            lock (job.Lk) { items = job.Items.OrderBy(i => IpKey(U.S(i, "ip"))).ToList(); job.Items.Clear(); job.Items.AddRange(items); }
            string file = Path.Combine(App.DataDir, "scans", "scan-" + U.SafeName(job.SiteName) + "-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".csv");
            var sb = new StringBuilder("site,hostname,ip,vendor,how,banner,sysdescr,mac,dns\r\n");
            foreach (var i in items)
                sb.Append(string.Join(",", new[] { job.SiteName, U.S(i, "hostname"), U.S(i, "ip"), U.S(i, "vendor"), U.S(i, "how"), U.S(i, "banner"), U.S(i, "sysdescr"), U.S(i, "mac"), U.S(i, "dns") }
                    .Select(v => "\"" + (v ?? "").Replace("\"", "\"\"") + "\"")) + "\r\n");
            File.WriteAllText(file, sb.ToString(), new UTF8Encoding(true));
            job.ResultFile = file;
            job.AddLog("Done. " + items.Count(i => U.S(i, "vendor") != "") + " look like switches. Saved " + Path.GetFileName(file));
        }

        public static string IpKey(string ip)
        {
            return string.Join(".", (ip ?? "").Split('.').Select(p => p.PadLeft(3, '0')));
        }
    }

    // ------------------------------------------------------------------ collector
    class CollectFailed : Exception { public CollectFailed(string m) : base(m) { } }
    class LegacyNeeded : Exception { public LegacyNeeded(string m) : base(m) { } }

    sealed class Collector
    {
        readonly Job job; readonly Dictionary<string, object> item;
        readonly string ip, user, pw, enablePw, runDir, knownHosts;
        string vendor, prompt = "";
        bool legacy, telnet, telnetFallback;
        int userPrompts;   // how often the device asked for a username during login
        bool gated;        // holds one of the job's command slots
        ICliSession s;

        public Collector(Job job, Dictionary<string, object> item, string user, string pw, string enablePw, bool legacy, string runDir, bool telnetFallback = false)
        {
            this.job = job; this.item = item; this.user = user; this.pw = pw; this.enablePw = enablePw; this.legacy = legacy; this.runDir = runDir; this.telnetFallback = telnetFallback;
            ip = U.S(item, "ip"); vendor = U.S(item, "vendor");
            if (vendor == "unknown") vendor = "";
            knownHosts = KnownHostsPath();
        }

        public static string KnownHostsPath()
        {
            Directory.CreateDirectory(Creds.LocalDir);
            return Path.Combine(Creds.LocalDir, "known_hosts").Replace('\\', '/');
        }
        public static List<string> LegacyArgs()
        {
            var a = new List<string>();
            string kex = App.Legacy(App.SshKex, "diffie-hellman-group14-sha1", "diffie-hellman-group1-sha1", "diffie-hellman-group-exchange-sha1");
            string hk = App.Legacy(App.SshKeys, "ssh-rsa", "ssh-dss");
            string ci = App.Legacy(App.SshCiphers, "aes128-cbc", "aes192-cbc", "aes256-cbc", "3des-cbc");
            string mac = App.Legacy(App.SshMacs, "hmac-sha1", "hmac-sha1-96", "hmac-md5", "hmac-md5-96");
            if (kex != null) { a.Add("-o"); a.Add("KexAlgorithms=" + kex); }
            if (hk != null) { a.Add("-o"); a.Add("HostKeyAlgorithms=" + hk); }
            if (ci != null) { a.Add("-o"); a.Add("Ciphers=" + ci); }
            if (mac != null) { a.Add("-o"); a.Add("MACs=" + mac); }
            return a;
        }
        public static string KnownHostsArg(string kh)
        {
            return kh.IndexOf(' ') >= 0 ? "\"UserKnownHostsFile=\\\"" + kh + "\\\"\"" : "UserKnownHostsFile=" + kh;
        }

        void Status(string st, string msg) { job.Set(item, st, msg); }
        void CheckCancel() { if (job.Cancel) throw new OperationCanceledException(); }

        string SshArgs() { return SshArgs(false); }
        string SshArgs(bool batch)
        {
            string kh = KnownHostsArg(knownHosts);
            var a = new List<string> {
                "-F", "none",          // ignore system/user ssh_config so nothing removes the legacy algorithms
                "-o", "StrictHostKeyChecking=accept-new",
                "-o", kh,
                "-o", "PubkeyAuthentication=no", "-o", "GSSAPIAuthentication=no",
                "-o", batch ? "BatchMode=yes" : "PreferredAuthentications=keyboard-interactive,password",
                "-o", "NumberOfPasswordPrompts=1", "-o", "ConnectTimeout=10",   // all switches connect at once - give slow ones time
                "-o", "ServerAliveInterval=1", "-o", "ServerAliveCountMax=30" };
            if (legacy) a.AddRange(LegacyArgs());
            a.Add("-l"); a.Add("\"" + user.Replace("\"", "") + "\"");
            a.Add(ip);
            return string.Join(" ", a);
        }

        /// <summary>SSH could not connect or agree on algorithms (not a wrong password): telnet may help.</summary>
        static bool SshUnreachable(string m)
        {
            return Regex.IsMatch(m ?? "", @"connect to host|Connection (timed out|refused|reset|closed)|No route|Network is unreachable|kex_exchange_identification|ssh ended|no matching|Unable to negotiate|Bad SSH2|Could not resolve", RegexOptions.IgnoreCase)
                && !Regex.IsMatch(m ?? "", @"authentication failed|password|denied", RegexOptions.IgnoreCase);
        }
        public void Run()
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try { RunOnce(); return; }
                catch (LegacyNeeded e)
                {
                    if (legacy)
                    {
                        if (telnetFallback && !telnet) { telnet = true; job.AddLog(ip + ": SSH failed (" + e.Message + ") - trying telnet (unencrypted)"); continue; }
                        Status("failed", e.Message); job.AddLog(ip + ": " + e.Message); return;
                    }
                    legacy = true;
                    job.AddLog(ip + ": " + e.Message + " - retrying with legacy SSH algorithms");
                }
                catch (OperationCanceledException) { Status("cancelled", ""); return; }
                catch (Exception e)
                {
                    if (telnetFallback && !telnet && e is CollectFailed && SshUnreachable(e.Message))
                    {
                        telnet = true;
                        job.AddLog(ip + ": SSH failed (" + e.Message + ") - trying telnet (unencrypted)");
                        continue;
                    }
                    Status("failed", (telnet ? "telnet: " : "") + e.Message);
                    job.AddLog(ip + ": FAILED - " + e.Message);
                    if (!(e is CollectFailed)) NetCollect.Log.Error(ip + ": " + e);
                    return;
                }
            }
        }

        void RunOnce()
        {
            try { RunSession(); }
            finally { if (gated) { gated = false; job.Gate.Release(); } }
        }

        /// <summary>logged in: wait for a free command slot. An Enter every 45 s keeps the switch's exec-timeout from closing the session.</summary>
        void WaitForSlot(string hostname)
        {
            if (job.Gate == null || gated) return;
            if (!job.Gate.Wait(0))
            {
                Status("logged in", "waiting in the queue for a free session");
                job.AddLog(ip + " " + hostname + " \u203a logged in, waiting in the queue");
                var w = Stopwatch.StartNew(); long last = 0;
                while (!job.Gate.Wait(500))
                {
                    CheckCancel();
                    if (s.Exited) throw new CollectFailed("ssh ended while waiting in the queue");
                    if (w.ElapsedMilliseconds - last > 45000) { last = w.ElapsedMilliseconds; s.SendKey('\r'); Thread.Sleep(300); }
                }
            }
            gated = true;
        }

        void RunSession()
        {
            Status("connecting", telnet ? "telnet " + ip : "ssh " + user + "@" + ip);
            job.AddLog(ip + " \u203a " + (telnet ? "connecting with TELNET (unencrypted) - username only if the device asks" : "connecting as " + user) + " \u2026");
            if (telnet) NetCollect.Log.Warn(ip + ": telnet to port 23 (SSH failed, telnet fallback allowed for this site)");
            else NetCollect.Log.Info(ip + ": \"" + App.SshPath + "\" " + SshArgs());
            using (s = telnet ? (ICliSession)new TelnetSession(ip, 23, 10000) : new PtySession(App.SshPath, SshArgs(), 1000, 60))
            {
                var lw = Stopwatch.StartNew();
                Login();
                long loginMs = lw.ElapsedMilliseconds;
                string hostname = Regex.Replace(prompt, @"\s*(\([^)]*\))?\s*[#>]\s*$", "").Trim();
                if (hostname == "") hostname = ip;
                lock (job.Lk) item["hostname"] = hostname;
                if (prompt.TrimEnd().EndsWith(">") && vendor != "fortinet") Enable();
                if (!Profiles.Commands.ContainsKey(vendor)) { Status("detecting", "show version"); vendor = Detect(); }
                lock (job.Lk) item["vendor"] = vendor;
                job.AddLog(ip + " " + hostname + " \u203a logged in " + (telnet ? "with telnet" + (userPrompts > 0 ? " as " + user : " (password only)") : "as " + user) + " (" + vendor + ", " + (loginMs / 1000.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s)" + (legacy ? " using legacy SSH algorithms" : ""));
                foreach (string c in Profiles.Paging[vendor]) Run(c, 20000);
                WaitForSlot(hostname);

                string[] cmds = Profiles.Commands[vendor];
                var sb = new StringBuilder();
                sb.Append("#STPCOLLECT vendor=" + vendor + "\n#STPCOLLECT hostname=" + hostname + "\n#STPCOLLECT target=" + ip +
                          "\n#STPCOLLECT site=" + job.SiteName + "\n#STPCOLLECT collected=" + DateTime.Now.ToString("s") +
                          "\n#STPCOLLECT tool=NETCOLLECT " + App.Version + " (read-only)" + (telnet ? "\n#STPCOLLECT via=telnet" : "") + "\n\n");
                string failed = null;
                var todo = new List<string>(cmds);
                var timing = new StringBuilder();
                for (int i = 0; i < todo.Count; i++)
                {
                    string c = todo[i];
                    Status("collecting", (i + 1) + "/" + todo.Count + "  " + c);
                    var cw = Stopwatch.StartNew();
                    string who = ip + " " + hostname;
                    try
                    {
                        DateTimeOffset sent = DateTimeOffset.Now;
                        string o = Run(c, 150000);
                        sb.Append(prompt.TrimEnd() + " " + c + "\n" + o + "\n");
                        // clock check: remember this PC's time half-way through the command, to compare with the device clock
                        if (c == "show clock" || c == "show time" || c == "get system status")
                            sb.Append("#STPCOLLECT pctime=" + sent.AddMilliseconds(cw.ElapsedMilliseconds / 2.0).ToString("yyyy-MM-ddTHH:mm:sszzz", System.Globalization.CultureInfo.InvariantCulture) + "\n");
                        timing.Append(c + "=" + cw.ElapsedMilliseconds + "ms/" + o.Length + "b; ");
                        // ProVision: "show spanning-tree" only shows the CIST - add one command per configured MST instance (max 16)
                        if (vendor == "aruba" && c == "show spanning-tree mst-config")
                        {
                            var ids = new List<int>();
                            foreach (Match mi in Regex.Matches(o, @"^\s*(\d{1,2})\s+\d[\d,\- ]*\s*$", RegexOptions.Multiline))
                            { int id = int.Parse(mi.Groups[1].Value); if (id >= 1 && id <= 64 && !ids.Contains(id)) ids.Add(id); }
                            foreach (int id in ids.Take(16)) todo.Insert(i + 1, "show spanning-tree instance " + id);
                        }
                        job.AddLog(who + " \u203a " + c + " \u2026 done (" + (cw.ElapsedMilliseconds / 1000.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s, " + (o.Length >= 1024 ? (o.Length / 1024) + " KB" : o.Length + " B") + ")");
                        // ProVision: the summary truncates names - ask for details (names, management IPs) of the ports that have neighbours
                        if (vendor == "aruba" && c == "show lldp info remote-device")
                        {
                            var ports = Regex.Matches(o, @"^\s*([A-Za-z]?\d+[\w/]*)\s+\|", RegexOptions.Multiline).Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToList();
                            for (int k = 0; k < ports.Count; k += 24) todo.Insert(i + 1 + k / 24, "show lldp info remote-device " + string.Join(",", ports.Skip(k).Take(24)));
                        }
                        // ProVision: counters (bytes, FCS, drops) per port that is up
                        if (vendor == "aruba" && c == "show interfaces brief")
                        {
                            var up = Regex.Matches(o, @"^\s*([A-Za-z]?\d+[\w/]*)\s+\S+\s*\|\s*\S+\s+\S+\s+Up\b", RegexOptions.Multiline | RegexOptions.IgnoreCase).Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToList();
                            for (int k = 0; k < up.Count; k += 24) todo.Insert(i + 1 + k / 24, "show interfaces " + string.Join(",", up.Skip(k).Take(24)));
                        }
                    }
                    catch (CollectFailed e) { failed = e.Message; job.AddLog(who + " \u203a " + c + " \u2026 FAILED: " + e.Message); sb.Append(prompt.TrimEnd() + " " + c + "\n[collector: " + e.Message + "]\n"); break; }
                }
                NetCollect.Log.Info(ip + " timing: login=" + loginMs + "ms; " + timing);
                string text = sb.ToString();
                if (pw.Length >= 3) text = text.Replace(pw, "********");
                if (enablePw.Length >= 3) text = text.Replace(enablePw, "********");
                string file = Path.Combine(runDir, U.SafeName(hostname + "_" + ip) + ".txt");
                Vault.WriteText(file, text);     // contains the running-config - sealed, see Vault
                lock (job.Lk)
                {
                    item["file"] = file;
                    job.Outputs.Add(U.D("ip", ip, "hostname", hostname, "file", Path.GetFileName(file), "text", text));
                }
                if (failed != null) { Status("partial", failed); job.AddLog(ip + " " + hostname + " \u203a PARTIAL - " + failed + " - saved " + Path.GetFileName(file)); }
                else { Status("done", vendor + ", " + todo.Count + " commands" + (telnet ? " (via telnet)" : "")); job.AddLog(ip + " " + hostname + " \u203a all " + todo.Count + " commands done - saved " + Path.GetFileName(file)); }
            }
        }

        void Login()
        {
            var total = Stopwatch.StartNew();
            var quiet = Stopwatch.StartNew();
            int handled = 0, lastLen = 0, secrets = 0, pokes = 0; userPrompts = 0;
            bool authed = false;
            while (true)
            {
                CheckCancel();
                Thread.Sleep(40);
                int len = s.Length;
                if (len != lastLen) { lastLen = len; quiet.Restart(); }
                string fresh = Vt.Clean(s.TextFrom(handled));
                string all = Vt.Clean(s.TextFrom(0));

                if (Regex.IsMatch(fresh, @"no matching (key exchange|host key type|cipher|MAC)|Unable to negotiate", RegexOptions.IgnoreCase))
                    throw new LegacyNeeded(FirstLine(fresh, @"no matching|Unable to negotiate"));
                if (Regex.IsMatch(fresh, @"^\s*(\S+: )?(Permission denied|Authentication failed|Access denied|Login incorrect|Received disconnect.*Too many authentication failures)", RegexOptions.IgnoreCase | RegexOptions.Multiline))
                    throw new CollectFailed("authentication failed - check username/password");
                if (Regex.IsMatch(fresh, @"REMOTE HOST IDENTIFICATION HAS CHANGED|Host key verification failed", RegexOptions.IgnoreCase))
                    throw new CollectFailed("host key changed - if expected, delete the line for " + ip + " in known_hosts in the data folder");
                if (Regex.IsMatch(fresh, @"^\s*(ssh: )?(connect to host .*|Connection (timed out|refused|reset|closed).*|Connection to \S+ closed.*|Could not resolve.*|kex_exchange_identification.*|Bad SSH2.*|Bad key types.*|Bad protocol.*)$", RegexOptions.IgnoreCase | RegexOptions.Multiline))
                    throw new CollectFailed(FirstLine(fresh, @"Connection|Could not|No route|Network|kex_|Bad "));
                if (Regex.IsMatch(fresh, @"\(yes/no", RegexOptions.IgnoreCase))
                    throw new CollectFailed("unexpected host-key question");

                string tail = Vt.LastLine(fresh);
                if (Regex.IsMatch(tail, @"pass(word|code)[^:\n]*:\s*$", RegexOptions.IgnoreCase))
                {
                    if (secrets >= 2) throw new CollectFailed("authentication failed - password asked again");
                    Status("authenticating", "");
                    s.SendSecret(pw); secrets++; authed = true; handled = s.Length; continue;
                }
                if (Regex.IsMatch(tail, @"(user ?name|login)\s*:\s*$", RegexOptions.IgnoreCase))
                {
                    // the username is only sent when the device asks for it (telnet often asks for the password only)
                    if (++userPrompts > 3) throw new CollectFailed("username asked again - check the username");
                    s.SendSecret(user);
                    handled = s.Length; continue;
                }
                if (Regex.IsMatch(fresh, @"press any key|any key to continue", RegexOptions.IgnoreCase))
                {
                    s.SendKey(' '); handled = s.Length; authed = true; continue;
                }
                if (s.Exited)
                {
                    Thread.Sleep(1200);   // let the pseudo console flush what ssh printed
                    string tr = Vt.Clean(s.TextFrom(0));
                    string last = Vt.LastLine(tr);
                    string code = s.ExitCode;
                    NetCollect.Log.Warn(ip + ": ssh exited with code " + code + " after " + total.ElapsedMilliseconds + " ms. Raw bytes received: " + s.Length +
                        ". Transcript:\n----\n" + Scrub(tr.Length > 3000 ? tr.Substring(tr.Length - 3000) : tr) + "\n----");
                    string diag = telnet ? "" : Diagnose();
                    if (telnet) throw new CollectFailed("telnet connection closed" + (last != "" ? ": " + Trunc(last, 160) : ""));
                    var legacyRx = new Regex(@"no matching (key exchange|host key type|cipher|MAC)|Unable to negotiate", RegexOptions.IgnoreCase);
                    if (legacyRx.IsMatch(tr) || legacyRx.IsMatch(diag))
                        throw new LegacyNeeded(Trunc(legacyRx.IsMatch(diag) ? diag : last, 220));
                    throw new CollectFailed("ssh ended (exit " + code + ")" + (last != "" ? ": " + Trunc(last, 160) : ": no output") + (diag != "" ? "  |  direct ssh test: " + diag : ""));
                }
                if (authed || total.ElapsedMilliseconds > 8000)
                {
                    string lastLine = Vt.LastLine(all);
                    if (quiet.ElapsedMilliseconds > 500 && IsPrompt(lastLine) && (authed || pokes > 0))
                    {
                        // confirm: poke Enter and expect the same prompt again
                        int mark = s.Length;
                        s.SendKey('\r');
                        var w = Stopwatch.StartNew();
                        string again = "";
                        while (w.ElapsedMilliseconds < 4000)
                        {
                            Thread.Sleep(40);
                            again = Vt.LastLine(Vt.Clean(s.TextFrom(mark)));
                            if (again != "" && IsPrompt(again)) break;
                        }
                        if (again != "" && IsPrompt(again)) { prompt = again; Status("logged in", prompt); return; }
                        handled = mark; pokes++;
                    }
                    else if (quiet.ElapsedMilliseconds > 2500 && pokes < 4 && authed)
                    {
                        s.SendKey('\r'); pokes++; quiet.Restart();
                    }
                }
                if (total.ElapsedMilliseconds > 45000)
                    throw new CollectFailed("no CLI prompt within 45 s" + (Vt.LastLine(all) != "" ? " (last: " + Trunc(Vt.LastLine(all), 80) + ")" : ""));
            }
        }

        string Scrub(string t)
        {
            if (pw.Length >= 3) t = t.Replace(pw, "********");
            if (enablePw.Length >= 3) t = t.Replace(enablePw, "********");
            return t;
        }

        /// <summary>Run ssh once more without the pseudo console, in batch mode (no password, cannot log in),
        /// only to capture ssh's own error text for the log.</summary>
        string Diagnose()
        {
            try
            {
                var psi = new ProcessStartInfo(App.SshPath, SshArgs(true)) { UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardError = true, RedirectStandardOutput = true, RedirectStandardInput = true };
                using (var p = Process.Start(psi))
                {
                    p.StandardInput.Close();
                    var err = new StringBuilder();
                    p.ErrorDataReceived += (o, e) => { if (e.Data != null) lock (err) err.AppendLine(e.Data); };
                    p.BeginErrorReadLine();
                    if (!p.WaitForExit(20000)) { try { p.Kill(); } catch { } }
                    p.WaitForExit(2000);
                    string e2; lock (err) e2 = err.ToString().Trim();
                    NetCollect.Log.Warn(ip + ": direct ssh test (BatchMode, exit " + (p.HasExited ? p.ExitCode.ToString() : "killed") + "): " + e2);
                    var lines = e2.Split('\n').Select(l => l.Trim()).Where(l => l != "").ToList();
                    return lines.Count == 0 ? "no message" : Trunc(string.Join(" / ", lines.Skip(Math.Max(0, lines.Count - 2))), 220);
                }
            }
            catch (Exception ex) { return "could not run: " + ex.Message; }
        }

        static bool IsPrompt(string line)
        {
            line = (line ?? "").Trim();
            return line.Length > 1 && line.Length < 100 && Regex.IsMatch(line, @"^[A-Za-z0-9_.\-()/:@ ]+[#>]$") && !Regex.IsMatch(line, @"^\s*#");
        }
        static string FirstLine(string text, string pat)
        {
            foreach (var l in text.Split('\n')) if (Regex.IsMatch(l, pat, RegexOptions.IgnoreCase)) return Trunc(l.Trim(), 160);
            return Trunc(Vt.LastLine(text), 160);
        }
        static string Trunc(string s, int n) { return s.Length > n ? s.Substring(0, n) + "..." : s; }

        void Enable()
        {
            Status("enable", "");
            int start = s.Length;
            s.SendCommand("enable");
            var w = Stopwatch.StartNew();
            int secrets = 0, handled = start;
            while (w.ElapsedMilliseconds < 15000)
            {
                CheckCancel();
                Thread.Sleep(150);
                string tail = Vt.LastLine(Vt.Clean(s.TextFrom(handled)));
                if (Regex.IsMatch(tail, @"pass(word|code)[^:\n]*:\s*$", RegexOptions.IgnoreCase))
                {
                    if (secrets++ >= 1) break;
                    s.SendSecret(enablePw != "" ? enablePw : pw); handled = s.Length; continue;
                }
                if (Regex.IsMatch(tail, @"(user ?name|login)\s*:\s*$", RegexOptions.IgnoreCase)) { s.SendSecret(user); handled = s.Length; continue; }
                if (IsPrompt(tail) && tail.EndsWith("#")) { prompt = tail; return; }
                if (IsPrompt(tail) && tail.EndsWith(">") && w.ElapsedMilliseconds > 3000) break;
            }
            job.AddLog(ip + ": enable did not reach privileged mode - continuing at '>' (some output may be missing)");
            string t2 = Vt.LastLine(Vt.Clean(s.TextFrom(start)));
            if (IsPrompt(t2)) prompt = t2;
        }

        string Detect()
        {
            string o = Run("show version", 40000).ToLowerInvariant();
            if (Regex.IsMatch(o, @"arubaos-cx|aos-cx|\b(pl|fl|ll|gl|xl|tl|dl|ml|rl)\.10\.")) return "arubacx";
            if (o.Contains("cisco")) return "cisco";
            if (Regex.IsMatch(o, @"image stamp|procurve|\b(wc|kb|ya|yb|wb|ra|ka|yc)\.1\d\.")) return "aruba";
            if (Regex.IsMatch(o, @"fortiswitch|unknown action|command parse error|command fail")) return "fortinet";
            string st = Run("get system status", 30000).ToLowerInvariant();
            if (st.Contains("forti")) return "fortinet";
            return "cisco";
        }

        string Run(string cmd, int timeoutMs)
        {
            CheckCancel();
            int start = s.Length;
            s.SendCommand(cmd);                      // read-only guard is enforced inside
            string p = prompt.Trim();
            int pagerFrom = start;
            var w = Stopwatch.StartNew();
            int seen = -1;
            while (true)
            {
                CheckCancel();
                Thread.Sleep(25);
                int nowLen = s.Length;
                if (nowLen == seen)
                {
                    if (s.Exited) throw new CollectFailed("connection closed during '" + cmd + "'");
                    if (w.ElapsedMilliseconds > timeoutMs) throw new CollectFailed("timeout waiting for '" + cmd + "'");
                    continue;
                }
                seen = nowLen;
                string tailRaw = s.TextFrom(Math.Max(start, nowLen - 400));
                string tailClean = Vt.LastLine(Vt.Clean(tailRaw));
                bool maybeDone = Regex.Replace(tailClean, @"\s+", " ") == Regex.Replace(p, @"\s+", " ") || Regex.IsMatch(tailClean, @"-+ ?more ?-+|<-+ more -+>|press any key", RegexOptions.IgnoreCase);
                if (!maybeDone) { if (w.ElapsedMilliseconds > timeoutMs) throw new CollectFailed("timeout waiting for '" + cmd + "'"); continue; }
                string t = Vt.Clean(s.TextFrom(start));
                string pt = Vt.Clean(s.TextFrom(pagerFrom));
                string ptail = Vt.LastLine(pt);
                if (Regex.IsMatch(ptail, @"-+ ?more ?-+|<-+ more -+>|press any key", RegexOptions.IgnoreCase))
                {
                    s.SendKey(' '); pagerFrom = s.Length; w.Restart(); continue;
                }
                var lines = t.Split('\n').Select(l => l.TrimEnd()).ToList();
                int lastIdx = lines.FindLastIndex(l => l.Trim() != "");
                if (lastIdx > 0 && Regex.Replace(lines[lastIdx].Trim(), @"\s+", " ") == Regex.Replace(p, @"\s+", " "))
                {
                    var body = lines.Skip(1).Take(lastIdx - 1);
                    return Vt.StripPager(string.Join("\n", body)).TrimEnd('\n') + "\n";
                }
                if (s.Exited) throw new CollectFailed("connection closed during '" + cmd + "'");
                if (w.ElapsedMilliseconds > timeoutMs) throw new CollectFailed("timeout waiting for '" + cmd + "'");
            }
        }

        public static void RunJob(Job job, List<Dictionary<string, object>> hosts, string user, string pw, string enablePw, bool legacy, int parallel, string siteKey = null, bool telnetFallback = false)
        {
            string runDir = Path.Combine(App.DataDir, "collected", U.SafeName(job.SiteName), DateTime.Now.ToString("yyyy-MM-dd_HHmmss"));
            Directory.CreateDirectory(runDir);
            job.ResultFile = runDir;
            job.Total = hosts.Count;
            job.Gate = new SemaphoreSlim(Math.Max(1, parallel));
            job.AddLog("Collecting from " + hosts.Count + " switch(es): all log in at once, commands run on " + parallel + " at a time. Output: " + runDir);
            Jobs.Parallel(hosts, Math.Max(parallel, Job.MaxLogins), h => CollectOne(job, h, user, pw, enablePw, legacy, runDir, siteKey, telnetFallback), job);
            WriteSummary(job, runDir);
        }

        static void CollectOne(Job job, Dictionary<string, object> h, string user, string pw, string enablePw, bool legacy, string runDir, string siteKey, bool telnetFallback)
        {
            // per-switch login > login typed for this run > saved default login of the site
            string u = user, p = pw, e = enablePw, hu, hp, he;
            if (Creds.Get(U.S(h, "ip"), out hu, out hp, out he) && hp != "") { u = hu; p = hp; e = he; }
            else if (p == "" && Creds.Get(siteKey ?? "", out hu, out hp, out he)) { u = hu; p = hp; e = he; }
            if (u == "" || p == "") { job.Set(h, "failed", "no login - enter one on the Collect tab or set a login for this switch"); lock (job.Lk) job.Done++; return; }
            new Collector(job, h, u, p, e, legacy, runDir, telnetFallback).Run();
            lock (job.Lk) job.Done++;
        }

        /// <summary>Scan &amp; collect: switches are collected while the scan is still running - each one as soon as it
        /// has been found and identified. The job ends when the scan has finished and every switch is done.</summary>
        public static void RunStreaming(Job job, Job scanJob, BlockingCollection<Dictionary<string, object>> queue, string user, string pw, string enablePw, bool legacy, int parallel, string siteKey, bool telnetFallback)
        {
            string runDir = Path.Combine(App.DataDir, "collected", U.SafeName(job.SiteName), DateTime.Now.ToString("yyyy-MM-dd_HHmmss"));
            Directory.CreateDirectory(runDir);
            job.ResultFile = runDir;
            job.Gate = new SemaphoreSlim(Math.Max(1, parallel));
            job.AddLog("Scan & collect: each switch logs in as soon as the scan finds it, commands run on " + parallel + " at a time. Output: " + runDir);
            var workers = new List<Thread>();
            for (int w = 0; w < Math.Max(parallel, Job.MaxLogins); w++)
            {
                var t = new Thread(delegate ()
                {
                    try
                    {
                        foreach (var h in queue.GetConsumingEnumerable())
                        {
                            if (job.Cancel) { job.Set(h, "cancelled", ""); lock (job.Lk) job.Done++; continue; }
                            try { CollectOne(job, h, user, pw, enablePw, legacy, runDir, siteKey, telnetFallback); } catch (Exception e) { NetCollect.Log.Error(e.ToString()); }
                        }
                    }
                    catch (Exception e) { NetCollect.Log.Error(e.ToString()); }
                }) { IsBackground = true, Name = "collect-" + w };
                workers.Add(t); t.Start();
            }
            // cancelling the collection also stops the scan
            new Thread(delegate () { while (scanJob.State == "running") { if (job.Cancel) scanJob.Cancel = true; Thread.Sleep(300); } }) { IsBackground = true }.Start();
            foreach (var t in workers) t.Join();
            WriteSummary(job, runDir);
        }

        static void WriteSummary(Job job, string runDir)
        {
            var sb = new StringBuilder("ip,hostname,vendor,status,message,file\r\n");
            lock (job.Lk)
                foreach (var h in job.Items)
                    sb.Append(string.Join(",", new[] { "ip", "hostname", "vendor", "status", "msg", "file" }.Select(k => "\"" + U.S(h, k).Replace("\"", "\"\"") + "\"")) + "\r\n");
            File.WriteAllText(Path.Combine(runDir, "_summary.csv"), sb.ToString(), new UTF8Encoding(true));
            int ok, bad;
            lock (job.Lk) { ok = job.Items.Count(i => U.S(i, "status") == "done"); bad = job.Items.Count - ok; }
            job.AddLog("Finished: " + ok + " ok, " + bad + " not ok.");
        }
    }


    // ------------------------------------------------------------------ credentials (Windows DPAPI, current user)
    /// <summary>Logins are stored encrypted with Windows DPAPI (CurrentUser scope) in %LOCALAPPDATA%\STP-Topology\credentials.json.
    /// Only this Windows user on this PC can decrypt them. They are never sent back to the web page.</summary>
    // ------------------------------------------------------------------ local vault (logins, running-configs, collect output)
    /// <summary>
    /// Everything secret is sealed with one random 256-bit vault key: AES-256-CBC, then HMAC-SHA-512 over the result
    /// (encrypt-then-MAC). Only symmetric cryptography is used, which is what is considered safe against quantum computers.
    /// The vault key itself is wrapped either by Windows DPAPI (default; on a domain PC Windows also keeps an RSA-protected
    /// backup of the DPAPI master key) or - when the user sets a passphrase - only by the passphrase (PBKDF2-HMAC-SHA-512),
    /// so no asymmetric key is involved at all. Nothing here ever leaves the computer.
    /// </summary>
    static class Vault
    {
        static readonly object lk = new object();
        static byte[] key;                                  // null while locked
        static readonly byte[] DpEntropy = Encoding.UTF8.GetBytes("NETCOLLECT/vault/v1");
        const int Iter = 310000;
        static string KeyFile { get { return Path.Combine(Creds.LocalDir, "vault.key"); } }
        static readonly byte[] Magic = { (byte)'N', (byte)'C', (byte)'V', 1 };

        public static bool Unlocked { get { lock (lk) return key != null; } }
        public static bool HasPassphrase { get { var d = Read(); return d != null && d.ContainsKey("pass"); } }

        static Dictionary<string, object> Read()
        {
            try { return File.Exists(KeyFile) ? App.Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(KeyFile)) : null; }
            catch (Exception e) { Log.Error("vault: " + e.Message); return null; }
        }
        static void Write(Dictionary<string, object> d)
        {
            Directory.CreateDirectory(Creds.LocalDir);
            string tmp = KeyFile + ".tmp";
            File.WriteAllText(tmp, App.Json.Serialize(d), new UTF8Encoding(false));
            if (File.Exists(KeyFile)) File.Replace(tmp, KeyFile, KeyFile + ".bak"); else File.Move(tmp, KeyFile);
        }
        static byte[] Rnd(int n) { var b = new byte[n]; using (var r = new RNGCryptoServiceProvider()) r.GetBytes(b); return b; }
        static byte[] PassKey(string pass, byte[] salt)
        {
            using (var kdf = new Rfc2898DeriveBytes(pass, salt, Iter, HashAlgorithmName.SHA512)) return kdf.GetBytes(32);
        }

        /// <summary>at start-up: open the vault with DPAPI, or create it. With a passphrase it stays locked until Unlock.</summary>
        public static void Init()
        {
            lock (lk)
            {
                var d = Read();
                if (d == null)
                {
                    key = Rnd(32);
                    Write(U.D("v", 1, "created", DateTime.Now.ToString("s"), "dpapi", Convert.ToBase64String(ProtectedData.Protect(key, DpEntropy, DataProtectionScope.CurrentUser))));
                    Log.Info("vault created (AES-256 + HMAC-SHA-512, key wrapped by Windows DPAPI)");
                    return;
                }
                if (d.ContainsKey("dpapi"))
                {
                    try { key = ProtectedData.Unprotect(Convert.FromBase64String(U.S(d, "dpapi")), DpEntropy, DataProtectionScope.CurrentUser); }
                    catch (Exception e) { Log.Error("vault: cannot open with this Windows account: " + e.Message); }
                }
            }
        }
        public static bool Unlock(string pass)
        {
            lock (lk)
            {
                var d = Read(); object po = null; if (d != null) d.TryGetValue("pass", out po); var p = po as Dictionary<string, object>;
                if (p == null) return key != null;
                try { key = Open(PassKey(pass, Convert.FromBase64String(U.S(p, "salt"))), Convert.FromBase64String(U.S(p, "key"))); Log.Info("vault unlocked"); return true; }
                catch { Log.Info("vault: wrong passphrase"); return false; }
            }
        }
        /// <summary>pass "" removes the passphrase again (key wrapped by DPAPI only)</summary>
        public static void SetPassphrase(string pass)
        {
            lock (lk)
            {
                if (key == null) throw new Exception("the vault is locked");
                var d = Read() ?? U.D("v", 1);
                if (pass == "")
                {
                    d.Remove("pass");
                    d["dpapi"] = Convert.ToBase64String(ProtectedData.Protect(key, DpEntropy, DataProtectionScope.CurrentUser));
                    Log.Info("vault passphrase removed - key wrapped by Windows DPAPI");
                }
                else
                {
                    if (pass.Length < 12) throw new Exception("use at least 12 characters");
                    byte[] salt = Rnd(32);
                    d["pass"] = U.D("kdf", "PBKDF2-HMAC-SHA512", "iter", Iter, "salt", Convert.ToBase64String(salt), "key", Convert.ToBase64String(Seal(PassKey(pass, salt), key)));
                    d.Remove("dpapi");
                    Log.Info("vault passphrase set - key wrapped by the passphrase only");
                }
                Write(d);
            }
        }
        public static void Lock() { lock (lk) { if (HasPassphrase && key != null) { Array.Clear(key, 0, key.Length); key = null; } } }

        static void Keys(byte[] k, out byte[] enc, out byte[] mac)
        {
            using (var h = new HMACSHA512(k)) { enc = h.ComputeHash(Encoding.ASCII.GetBytes("enc")).Take(32).ToArray(); mac = h.ComputeHash(Encoding.ASCII.GetBytes("mac")); }
        }
        static byte[] Seal(byte[] k, byte[] plain)
        {
            byte[] enc, mac; Keys(k, out enc, out mac);
            byte[] iv = Rnd(16), ct;
            using (var a = Aes.Create()) { a.KeySize = 256; a.Mode = CipherMode.CBC; a.Padding = PaddingMode.PKCS7; a.Key = enc; a.IV = iv; using (var t = a.CreateEncryptor()) ct = t.TransformFinalBlock(plain, 0, plain.Length); }
            var body = Magic.Concat(iv).Concat(ct).ToArray();
            byte[] tag; using (var h = new HMACSHA512(mac)) tag = h.ComputeHash(body);
            return body.Concat(tag).ToArray();
        }
        static byte[] Open(byte[] k, byte[] box)
        {
            if (box.Length < 4 + 16 + 16 + 64 || !box.Take(4).SequenceEqual(Magic)) throw new CryptographicException("not a vault item");
            byte[] enc, mac; Keys(k, out enc, out mac);
            byte[] tag; using (var h = new HMACSHA512(mac)) tag = h.ComputeHash(box, 0, box.Length - 64);
            int diff = 0; for (int i = 0; i < 64; i++) diff |= tag[i] ^ box[box.Length - 64 + i];
            if (diff != 0) throw new CryptographicException("vault item damaged or wrong key");
            using (var a = Aes.Create()) { a.KeySize = 256; a.Mode = CipherMode.CBC; a.Padding = PaddingMode.PKCS7; a.Key = enc; a.IV = box.Skip(4).Take(16).ToArray(); using (var t = a.CreateDecryptor()) return t.TransformFinalBlock(box, 20, box.Length - 20 - 64); }
        }
        static byte[] K() { lock (lk) { if (key == null) throw new Exception("the vault is locked - unlock it with your passphrase"); return key; } }

        public static byte[] SealBytes(byte[] plain) { return Seal(K(), plain); }
        public static byte[] OpenBytes(byte[] box) { return Open(K(), box); }
        public static bool IsSealed(byte[] b) { return b.Length >= 4 && b.Take(4).SequenceEqual(Magic); }
        public static string SealString(string s) { return "nc2:" + Convert.ToBase64String(Seal(K(), Encoding.UTF8.GetBytes(s))); }
        public static string OpenString(string s) { return Encoding.UTF8.GetString(Open(K(), Convert.FromBase64String(s.Substring(4)))); }

        /// <summary>sealed text file (collect output, running-config); plain files from older versions are still read</summary>
        public static void WriteText(string file, string text) { File.WriteAllBytes(file, SealBytes(Encoding.UTF8.GetBytes(text))); }
        public static string ReadText(string file)
        {
            byte[] b = File.ReadAllBytes(file);
            return IsSealed(b) ? Encoding.UTF8.GetString(OpenBytes(b)) : new UTF8Encoding(false).GetString(b).TrimStart('\uFEFF');
        }

        /// <summary>seals the plain files that older versions left (collect output, saved configs)</summary>
        public static int SealOldFiles()
        {
            if (!Unlocked) return 0;
            int n = 0;
            foreach (var sub in new[] { "collected", "configs" })
            {
                string dir = Path.Combine(App.DataDir, sub); if (!Directory.Exists(dir)) continue;
                foreach (var f in Directory.GetFiles(dir, "*.txt", SearchOption.AllDirectories))
                {
                    try { byte[] b = File.ReadAllBytes(f); if (IsSealed(b)) continue; File.WriteAllBytes(f, SealBytes(b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF ? b.Skip(3).ToArray() : b)); n++; }
                    catch (Exception e) { Log.Error("seal " + f + ": " + e.Message); }
                }
            }
            if (n > 0) Log.Info("vault: sealed " + n + " older collect/config files");
            return n;
        }
    }

    static class Creds
    {
        public static readonly string LocalDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NETCOLLECT");
        static readonly byte[] Entropy = Encoding.UTF8.GetBytes("STP-Topology/credentials/v1");
        public static readonly byte[] AskpassEntropy = Encoding.UTF8.GetBytes("STP-Topology/askpass/v1");
        static readonly object lk = new object();
        static string FilePath { get { return Path.Combine(LocalDir, "credentials.json"); } }

        public static string Protect(string s, byte[] entropy)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(s), entropy, DataProtectionScope.CurrentUser));
        }
        static string Unprotect(string b)
        {
            if (string.IsNullOrEmpty(b)) return "";
            if (b.StartsWith("nc2:")) { try { return Vault.OpenString(b); } catch (Exception e) { Log.Error("login: " + e.Message); return ""; } }
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(b), Entropy, DataProtectionScope.CurrentUser)); }
            catch { return ""; }
        }
        static Dictionary<string, object> Load()
        {
            try { if (File.Exists(FilePath)) return App.Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(FilePath)) ?? new Dictionary<string, object>(); }
            catch (Exception e) { Log.Error("credentials: " + e.Message); }
            return new Dictionary<string, object>();
        }
        static void Save(Dictionary<string, object> d)
        {
            Directory.CreateDirectory(LocalDir);
            File.WriteAllText(FilePath, App.Json.Serialize(d), new UTF8Encoding(false));
        }
        static string K(string key) { return (key ?? "").Trim().ToLowerInvariant(); }
        static string Find(Dictionary<string, object> d, string key)
        {
            string k = K(key);
            if (d.ContainsKey(k)) return k;
            foreach (var x in d.Keys) if (K(x) == k) return x;
            return null;
        }
        /// <summary>key "" = default login for all switches, otherwise an IP address.</summary>
        public static void Set(string key, string user, string pw, string en, bool keepSecrets)
        {
            lock (lk)
            {
                var d = Load();
                string fk = Find(d, key);
                if (fk != null && fk != K(key)) { d[K(key)] = d[fk]; d.Remove(fk); }
                key = K(key);
                object old; d.TryGetValue(key, out old);
                var o = old as Dictionary<string, object> ?? new Dictionary<string, object>();
                o["user"] = user;
                if (!(keepSecrets && pw == "")) o["pw"] = pw == "" ? "" : Vault.SealString(pw);
                if (!(keepSecrets && en == "")) o["en"] = en == "" ? "" : Vault.SealString(en);
                o["updated"] = DateTime.Now.ToString("s");
                d[key] = o;
                Save(d);
            }
            Log.Info("login saved for " + (key == "" ? "default" : key) + " (user " + user + ")");
        }
        public static bool Has(string key) { lock (lk) return Find(Load(), key) != null; }
        public static void Remove(string key) { lock (lk) { var d = Load(); string fk = Find(d, key); if (fk != null && d.Remove(fk)) Save(d); } Log.Info("login removed for " + (key == "" ? "default" : key)); }
        public static bool Get(string key, out string user, out string pw, out string en)
        {
            user = pw = en = "";
            lock (lk)
            {
                object o; var d = Load(); string fk = Find(d, key);
                var x = fk != null && d.TryGetValue(fk, out o) ? o as Dictionary<string, object> : null;
                if (x == null) return false;
                user = U.S(x, "user"); pw = Unprotect(U.S(x, "pw")); en = Unprotect(U.S(x, "en"));
                return user != "" || pw != "";
            }
        }
        /// <summary>re-seals logins saved by older versions (DPAPI only) with the vault key</summary>
        public static int Upgrade()
        {
            if (!Vault.Unlocked) return 0;
            int n = 0;
            lock (lk)
            {
                var d = Load();
                foreach (var x in d.Values.OfType<Dictionary<string, object>>())
                    foreach (var f in new[] { "pw", "en" })
                    {
                        string v = U.S(x, f);
                        if (v == "" || v.StartsWith("nc2:")) continue;
                        string plain = Unprotect(v); if (plain == "") continue;
                        x[f] = Vault.SealString(plain); n++;
                    }
                if (n > 0) { Save(d); Log.Info("vault: re-sealed " + n + " saved passwords"); }
            }
            return n;
        }
        public static object List()
        {
            lock (lk)
            {
                var d = Load();
                return d.Select(kv =>
                {
                    var x = kv.Value as Dictionary<string, object>;
                    return U.D("key", kv.Key, "user", U.S(x, "user"), "hasPassword", U.S(x, "pw") != "", "hasEnable", U.S(x, "en") != "", "updated", U.S(x, "updated"));
                }).ToList();
            }
        }
    }

    // ------------------------------------------------------------------ interactive SSH (double-click on a switch)
    static class Terminal
    {
        public static string FindSecureCrt()
        {
            foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"C:\Program Files" })
            {
                string f = Path.Combine(root ?? "", @"VanDyke Software\SecureCRT\SecureCRT.exe");
                if (File.Exists(f)) return f;
            }
            return null;
        }

        /// <summary>Windows command-line quoting (backslashes before a quote are doubled, the quote escaped).</summary>
        public static string Q(string a)
        {
            if (a == null) a = "";
            var sb = new StringBuilder("\"");
            int bs = 0;
            foreach (char c in a)
            {
                if (c == '\\') { bs++; continue; }
                if (c == '"') { sb.Append('\\', bs * 2 + 1); sb.Append('"'); bs = 0; continue; }
                if (bs > 0) { sb.Append('\\', bs); bs = 0; }
                sb.Append(c);
            }
            sb.Append('\\', bs * 2); sb.Append('"');
            return sb.ToString();
        }

        /// <summary>Same order as collecting: the device's own login, otherwise the default login.</summary>
        public static void LoginFor(string ip, string siteKey, out string user, out string pw, out string which)
        {
            string en, hu, hp, he;
            user = pw = ""; which = "none";
            if (Creds.Get(ip, out hu, out hp, out he)) { user = hu; pw = hp; which = "own"; }
            if (pw == "" && Creds.Get(siteKey ?? "", out hu, out hp, out he))
            {
                if (which == "own" && user != "" && hu != user) { which = "own-user"; pw = ""; }   // own username without a saved password: ask for it
                else { if (user == "") user = hu; pw = hp; which = which == "own" ? "own+default-password" : "default"; }
            }
            en = null;
        }

        public static string Open(string ip, string client, string siteKey, out string who)
        {
            if (!Regex.IsMatch(ip ?? "", @"^[A-Za-z0-9][A-Za-z0-9.\-]*$")) throw new Exception("invalid address");
            if (siteKey != "" && !Regex.IsMatch(siteKey ?? "", @"^site-[A-Za-z0-9\-]+$")) siteKey = "";
            string user, pw, which;
            LoginFor(ip, siteKey, out user, out pw, out which);
            who = which + "|" + user;
            string crt = FindSecureCrt();
            if (client == "securecrt" && crt == null) throw new Exception("SecureCRT was not found");
            if (crt != null && (client == "securecrt" || client == "auto" || client == ""))
            {
                var a = new StringBuilder("/T /SSH2 /ACCEPTHOSTKEYS ");
                if (user != "") a.Append("/L " + Q(user) + " ");
                if (pw != "") a.Append("/PASSWORD " + Q(pw) + " /AUTH password,keyboard-interactive ");
                a.Append(ip);
                Process.Start(new ProcessStartInfo(crt, a.ToString()) { UseShellExecute = false });
                Log.Info("SSH session opened in SecureCRT to " + ip + " as " + (user == "" ? "(ask)" : user));
                return "SecureCRT";
            }
            if (App.SshPath == null) throw new Exception("Windows OpenSSH client not found");
            var args = new List<string> { "-F", "none", "-o", "StrictHostKeyChecking=accept-new", "-o", Collector.KnownHostsArg(Collector.KnownHostsPath()),
                "-o", "NumberOfPasswordPrompts=" + (pw != "" ? "1" : "3"), "-o", "ConnectTimeout=5" };
            args.AddRange(Collector.LegacyArgs());
            if (user != "") { args.Add("-l"); args.Add(Q(user)); }
            args.Add(ip);
            var psi = new ProcessStartInfo(App.SshPath, string.Join(" ", args)) { UseShellExecute = false, CreateNoWindow = false };
            string askpass = Path.Combine(App.ProgramDir, "NETCOLLECT-Askpass.exe");
            if (pw != "" && File.Exists(askpass))
            {
                psi.EnvironmentVariables["SSH_ASKPASS"] = askpass;
                psi.EnvironmentVariables["SSH_ASKPASS_REQUIRE"] = "force";
                psi.EnvironmentVariables["DISPLAY"] = "localhost:0";
                psi.EnvironmentVariables["STP_ASKPASS"] = Creds.Protect(pw, Creds.AskpassEntropy);
            }
            Process.Start(psi);
            Log.Info("SSH session opened in a console window to " + ip + " as " + (user == "" ? "(ask)" : user));
            return "OpenSSH";
        }
    }


    // ------------------------------------------------------------------ scheduled collection (runs while the program is in the tray)

    /// <summary>Continuous ping (ICMP echo) for troubleshooting. Read-only: only echo requests are sent. Results are kept in memory.</summary>
    static class PingMonitor
    {
        class PStat
        {
            public string Ip;
            public long Sent, Ok, Fail, LastMs = -1, MinMs = -1, MaxMs = -1;
            public double SumMs;
            public int Ttl = -1, ConsecFail, MaxConsecFail;
            public string LastStatus = "";
            public DateTime LastOk = DateTime.MinValue, LastTime = DateTime.MinValue, LastFail = DateTime.MinValue;
        }
        static readonly object Gate = new object();
        static Dictionary<string, PStat> stats = new Dictionary<string, PStat>();
        static List<string> order = new List<string>();
        static volatile bool running;
        static int runId, intervalMs = 1000, timeoutMs = 1000, size = 32;
        static long count = 1000;
        static DateTime started = DateTime.MinValue, stopped = DateTime.MinValue;

        public static void Start(List<string> ips, double intervalSec, long total, int timeout, int bytes)
        {
            lock (Gate)
            {
                running = false; runId++;
                intervalMs = Math.Max(200, (int)(intervalSec * 1000));
                timeoutMs = Math.Max(200, Math.Min(10000, timeout));
                size = Math.Max(0, Math.Min(1472, bytes));
                count = Math.Max(0, total);
                stats = new Dictionary<string, PStat>(); order = new List<string>();
                foreach (string ip in ips) if (!stats.ContainsKey(ip) && order.Count < MaxDevices) { stats[ip] = new PStat { Ip = ip }; order.Add(ip); }
                started = DateTime.Now; stopped = DateTime.MinValue; running = true;
            }
            int my = runId;
            var t = new Thread(() => Loop(my)) { IsBackground = true, Name = "ping" };
            t.Start();
        }
        public static void Stop() { lock (Gate) { if (running) { running = false; runId++; stopped = DateTime.Now; } } }
        public static void Reset() { lock (Gate) { running = false; runId++; stats = new Dictionary<string, PStat>(); order = new List<string>(); started = stopped = DateTime.MinValue; } }

        // Limits that keep a large run light: at most MaxDevices targets, MaxInFlight echo requests at the same time,
        // and at most MaxPerSecond pings per second in total (the interval is stretched if needed).
        // Statistics are counters per device - memory stays the same whether a run has 10 or unlimited pings.
        public const int MaxDevices = 1024, MaxInFlight = 64, MaxPerSecond = 400;

        static void Loop(int my)
        {
            byte[] buf = new byte[size];
            for (int i = 0; i < buf.Length; i++) buf[i] = (byte)('a' + i % 23);
            List<PStat> list;
            lock (Gate) { list = order.Select(ip => stats[ip]).ToList(); }
            // one reusable Ping object per device (a device is never pinged twice at the same time)
            var pingers = list.Select(x => new System.Net.NetworkInformation.Ping()).ToArray();
            var gate = new SemaphoreSlim(MaxInFlight);
            var opts = new System.Net.NetworkInformation.PingOptions(128, true);
            int iv = Math.Max(intervalMs, (int)Math.Ceiling(list.Count * 1000.0 / MaxPerSecond));
            lock (Gate) { if (my == runId) intervalMs = iv; }
            long round = 0;
            try
            {
                while (true)
                {
                    lock (Gate) { if (!running || my != runId) return; }
                    if (count > 0 && round >= count) { lock (Gate) { if (my == runId) { running = false; stopped = DateTime.Now; } } return; }
                    round++;
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    using (var done = new CountdownEvent(list.Count))
                    {
                        for (int k = 0; k < list.Count; k++)
                        {
                            PStat st = list[k]; var pinger = pingers[k];
                            gate.Wait();
                            System.Threading.Tasks.Task<System.Net.NetworkInformation.PingReply> task;
                            try { task = pinger.SendPingAsync(st.Ip, timeoutMs, buf, opts); }
                            catch (Exception ex) { Record(my, st, null, ex.GetBaseException().Message); gate.Release(); done.Signal(); continue; }
                            task.ContinueWith(t => {
                                try
                                {
                                    System.Net.NetworkInformation.PingReply r = null; string err = null;
                                    try { r = t.Result; } catch (Exception ex) { err = ex.GetBaseException().Message; }
                                    Record(my, st, r, err);
                                }
                                finally { gate.Release(); done.Signal(); }
                            });
                        }
                        done.Wait(timeoutMs + 3000);
                    }
                    int wait = iv - (int)sw.ElapsedMilliseconds;
                    // sleep in small steps so Stop() takes effect quickly
                    while (wait > 0) { lock (Gate) { if (!running || my != runId) return; } Thread.Sleep(Math.Min(wait, 100)); wait -= 100; }
                }
            }
            finally
            {
                // wait for replies still in flight before the Ping objects are disposed
                for (int i = 0; i < MaxInFlight; i++) gate.Wait(timeoutMs + 3000);
                foreach (var p in pingers) { try { p.Dispose(); } catch { } }
            }
        }
        static void Record(int my, PStat st, System.Net.NetworkInformation.PingReply r, string err)
        {
            DateTime now = DateTime.Now;
            lock (Gate)
            {
                if (my != runId && running) return;
                st.Sent++; st.LastTime = now;
                if (r != null && r.Status == System.Net.NetworkInformation.IPStatus.Success)
                {
                    st.Ok++; st.LastOk = now; st.LastMs = r.RoundtripTime; st.SumMs += r.RoundtripTime;
                    if (st.MinMs < 0 || r.RoundtripTime < st.MinMs) st.MinMs = r.RoundtripTime;
                    if (r.RoundtripTime > st.MaxMs) st.MaxMs = r.RoundtripTime;
                    if (r.Options != null) st.Ttl = r.Options.Ttl;
                    st.ConsecFail = 0; st.LastStatus = "Success";
                }
                else
                {
                    st.Fail++; st.LastFail = now; st.ConsecFail++; st.LastMs = -1;
                    if (st.ConsecFail > st.MaxConsecFail) st.MaxConsecFail = st.ConsecFail;
                    st.LastStatus = r != null ? r.Status.ToString() : (err ?? "Error");
                }
            }
        }
        static object T(DateTime d) { return d == DateTime.MinValue ? null : (object)d.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz", System.Globalization.CultureInfo.InvariantCulture); }
        public static Dictionary<string, object> Status()
        {
            lock (Gate)
            {
                var rows = order.Select(ip => {
                    var s = stats[ip];
                    return (object)U.D("ip", s.Ip, "sent", s.Sent, "ok", s.Ok, "fail", s.Fail, "lastMs", s.LastMs, "minMs", s.MinMs, "maxMs", s.MaxMs,
                        "avgMs", s.Ok > 0 ? Math.Round(s.SumMs / s.Ok, 1) : -1.0, "ttl", s.Ttl, "status", s.LastStatus, "consecFail", s.ConsecFail,
                        "maxConsecFail", s.MaxConsecFail, "lastOk", T(s.LastOk), "lastTime", T(s.LastTime), "lastFail", T(s.LastFail));
                }).ToList();
                return U.D("running", running, "intervalMs", intervalMs, "count", count, "timeoutMs", timeoutMs, "size", size,
                    "started", T(started), "stopped", T(stopped), "now", T(DateTime.Now), "maxDevices", MaxDevices, "maxInFlight", MaxInFlight, "maxPerSecond", MaxPerSecond, "rows", rows);
            }
        }
    }


    /// <summary>
    /// Removes the local files that belong to deleted devices or sites: collected output, run summaries, scan rows,
    /// scheduled-run results, the schedule, saved logins and log lines. Only files inside the data folder are touched,
    /// and nothing that still belongs to a device with the same IP elsewhere in the project (keepIps).
    /// Project backups (backups\, rotated after 4 days) are left so a mistake can be undone.
    /// </summary>
    static class Cleanup
    {
        static string Root { get { return Path.GetFullPath(App.DataDir).TrimEnd('\\'); } }
        static bool Inside(string path) { string f = Path.GetFullPath(path); return f.StartsWith(Root + "\\", StringComparison.OrdinalIgnoreCase); }
        static Regex IpRx(string ip) { return new Regex(@"(?<![\d.])" + Regex.Escape(ip) + @"(?![\d.])"); }

        public static Dictionary<string, object> Run(IDictionary<string, object> b)
        {
            int files = 0, dirs = 0, lines = 0, logins = 0;
            string siteName = U.S(b, "siteName"), siteId = U.S(b, "siteId");
            bool site = U.B(b, "deleteSite");
            var keep = new HashSet<string>(U.L2(b, "keepIps"));
            var ips = new List<string>(); var names = new List<string>();
            object dv;
            if (b.TryGetValue("devices", out dv) && dv is IEnumerable)
                foreach (object o in (IEnumerable)dv)
                {
                    var d = o as IDictionary<string, object>; if (d == null) continue;
                    string ip = U.S(d, "ip").Trim(), hn = U.S(d, "hostname").Trim();
                    if (Regex.IsMatch(ip, @"^\d{1,3}(\.\d{1,3}){3}$") && !keep.Contains(ip)) ips.Add(ip);
                    else if (ip == "" && hn != "") names.Add(U.SafeName(hn) + "_");
                }
            string collected = Path.Combine(App.DataDir, "collected"), scans = Path.Combine(App.DataDir, "scans");

            // 1. a deleted site: its whole collected folder and its scan files
            if (site && siteName != "")
            {
                string sd = Path.Combine(collected, U.SafeName(siteName));
                // another site whose name gives the same folder name keeps the folder
                bool shared = U.L2(b, "keepSites").Any(x => U.SafeName(x).Equals(U.SafeName(siteName), StringComparison.OrdinalIgnoreCase));
                if (!shared && Directory.Exists(sd) && Inside(sd)) { files += Directory.GetFiles(sd, "*", SearchOption.AllDirectories).Length; Directory.Delete(sd, true); dirs++; }
                if (Directory.Exists(scans))
                    foreach (var f in new DirectoryInfo(scans).GetFiles("scan-" + U.SafeName(siteName) + "-*.csv")) { try { f.Delete(); files++; } catch { } }
            }
            // 2. collected output of the devices (in every site folder - sites may have been renamed)
            if (Directory.Exists(collected) && (ips.Count > 0 || names.Count > 0))
                foreach (var run in new DirectoryInfo(collected).GetDirectories().SelectMany(x => x.GetDirectories()))
                {
                    if (!Inside(run.FullName)) continue;
                    int hits = 0;
                    foreach (var f in run.GetFiles("*.txt"))
                    {
                        string n = f.Name;
                        bool hit = ips.Any(ip => n.EndsWith("_" + U.SafeName(ip) + ".txt", StringComparison.OrdinalIgnoreCase) || n.Equals(U.SafeName(ip) + ".txt", StringComparison.OrdinalIgnoreCase))
                                || names.Any(p => n.StartsWith(p, StringComparison.OrdinalIgnoreCase) && n.EndsWith("_.txt"));
                        if (hit) { try { f.Delete(); files++; hits++; } catch { } }
                    }
                    string sum = Path.Combine(run.FullName, "_summary.csv");
                    if (File.Exists(sum) && ips.Count > 0) lines += Strip(sum, ips, true);
                    // a run folder is removed only when this clean-up deleted its last device file
                    if (hits > 0 && run.GetFiles("*.txt").Length == 0) { try { run.Delete(true); dirs++; } catch { } }
                }
            // empty site folders
            if (Directory.Exists(collected))
                foreach (var sd in new DirectoryInfo(collected).GetDirectories()) if (sd.GetFileSystemInfos().Length == 0) { try { sd.Delete(); dirs++; } catch { } }
            // 3. scan results: rows of the devices
            if (Directory.Exists(scans) && ips.Count > 0)
                foreach (var f in new DirectoryInfo(scans).GetFiles("*.csv")) lines += Strip(f.FullName, ips, true);
            // 4. log lines that mention the devices
            string logs = Path.Combine(App.DataDir, "logs");
            if (Directory.Exists(logs) && ips.Count > 0)
                foreach (var f in new DirectoryInfo(logs).GetFiles("*.log")) { try { lines += Strip(f.FullName, ips, false); } catch { } }
            // 5. saved logins of the devices
            foreach (string ip in ips) if (Creds.Has(ip)) { Creds.Remove(ip); logins++; }
            // 6. schedule and scheduled-run results
            if (site && siteId != "") { try { Scheduler.Save(U.D("siteId", siteId, "remove", true)); } catch { } }
            Scheduler.DropPending(siteId, site);
            Log.Info("cleanup: " + (site ? "site " + siteName : ips.Count + " device(s)") + " - " + files + " file(s), " + dirs + " folder(s), " + lines + " line(s), " + logins + " login(s)");
            return U.D("files", files, "folders", dirs, "lines", lines, "logins", logins);
        }

        /// <summary>removes the lines that mention one of the IPs; a CSV that is left with only its header is deleted</summary>
        static int Strip(string file, List<string> ips, bool csv)
        {
            if (!Inside(file)) return 0;
            var rx = ips.Select(IpRx).ToList();
            bool sealedFile = !csv && Vault.IsSealed(File.ReadAllBytes(file));
            var all = sealedFile ? Vault.ReadText(file).Split('\n').Select(l => l.TrimEnd('\r')).ToArray() : File.ReadAllLines(file, Encoding.UTF8);
            var keepLines = new List<string>(); int n = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if ((!csv || i > 0) && rx.Any(r => r.IsMatch(all[i]))) { n++; continue; }
                keepLines.Add(all[i]);
            }
            if (n == 0) return 0;
            if (csv && keepLines.Count <= 1) File.Delete(file);
            else if (sealedFile) Vault.WriteText(file, string.Join("\r\n", keepLines));
            else File.WriteAllLines(file, keepLines, new UTF8Encoding(csv));
            return n;
        }
    }

    static class Scheduler
    {
        static readonly object lk = new object();
        static string FilePath { get { return Path.Combine(App.DataDir, "schedule.json"); } }
        static string PendingPath { get { return Path.Combine(App.DataDir, "schedule-results.json"); } }
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        static Dictionary<string, object> Load(string f)
        {
            try { if (File.Exists(f)) return App.Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(f)) ?? new Dictionary<string, object>(); }
            catch (Exception e) { Log.Error("schedule: " + e.Message); }
            return new Dictionary<string, object>();
        }
        static void Store(string f, Dictionary<string, object> d) { File.WriteAllText(f, App.Json.Serialize(d), new UTF8Encoding(false)); }

        public static void Start()
        {
            var t = new Thread(delegate ()
            {
                Thread.Sleep(20000);
                while (true)
                {
                    try { Tick(); } catch (Exception e) { Log.Error("scheduler: " + e); }
                    Thread.Sleep(30000);
                }
            }) { IsBackground = true, Name = "scheduler" };
            t.Start();
        }

        public static object List() { lock (lk) return Load(FilePath).Values.ToList(); }

        /// <summary>drops scheduled-run results of a deleted site, and results whose collected folder no longer exists</summary>
        public static void DropPending(string siteId, bool site)
        {
            lock (lk)
            {
                var d = Load(PendingPath); bool changed = false;
                foreach (string k in d.Keys.ToList())
                {
                    var o = d[k] as Dictionary<string, object>; if (o == null) continue;
                    string rel = U.S(o, "path");
                    bool gone = (site && U.S(o, "siteId") == siteId) || (rel != "" && !Directory.Exists(Path.Combine(App.DataDir, "collected", rel)));
                    if (gone) { d.Remove(k); changed = true; }
                }
                if (changed) Store(PendingPath, d);
            }
        }

        public static void Save(Dictionary<string, object> b)
        {
            string siteId = U.S(b, "siteId");
            if (siteId == "") throw new Exception("siteId missing");
            lock (lk)
            {
                var d = Load(FilePath);
                if (U.B(b, "remove")) { d.Remove(siteId); Store(FilePath, d); return; }
                object old; d.TryGetValue(siteId, out old);
                var o = old as Dictionary<string, object> ?? new Dictionary<string, object>();
                o["siteId"] = siteId; o["siteName"] = U.S(b, "siteName");
                o["enabled"] = U.B(b, "enabled");
                o["mode"] = U.S(b, "mode") == "daily" ? "daily" : "interval";
                o["every"] = Math.Max(1, Math.Min(168, U.I(b, "every", 24)));
                o["at"] = Regex.IsMatch(U.S(b, "at"), @"^\d{1,2}:\d{2}$") ? U.S(b, "at") : "06:00";
                var days = new List<int>(); foreach (object x in (b.ContainsKey("days") && b["days"] is IEnumerable ? (IEnumerable)b["days"] : new object[0])) { int v; if (int.TryParse(Convert.ToString(x), out v) && v >= 0 && v <= 6) days.Add(v); }
                o["days"] = days;
                o["legacy"] = U.B(b, "legacy");
                o["parallel"] = Math.Max(1, Math.Min(16, U.I(b, "parallel", 6)));
                o["next"] = NextRun(o, DateTime.Now).ToString("s");
                d[siteId] = o;
                Store(FilePath, d);
                Log.Info("schedule saved for site " + U.S(o, "siteName") + ": " + (U.B(o, "enabled") ? U.S(o, "mode") + ", next " + U.S(o, "next") : "disabled"));
            }
        }

        static DateTime NextRun(Dictionary<string, object> o, DateTime from)
        {
            if (U.S(o, "mode") == "daily")
            {
                var parts = U.S(o, "at").Split(':');
                int h = int.Parse(parts[0]), m = int.Parse(parts[1]);
                var days = new HashSet<int>(); object dv; if (o.TryGetValue("days", out dv) && dv is IEnumerable) foreach (object x in (IEnumerable)dv) days.Add(Convert.ToInt32(x));
                for (int i = 0; i < 8; i++)
                {
                    var c = from.Date.AddDays(i).AddHours(h).AddMinutes(m);
                    if (c > from && (days.Count == 0 || days.Contains((int)c.DayOfWeek))) return c;
                }
                return from.AddDays(1);
            }
            return from.AddHours(U.I(o, "every", 24));
        }

        static void Tick()
        {
            List<Dictionary<string, object>> due;
            lock (lk)
            {
                var d = Load(FilePath);
                due = d.Values.OfType<Dictionary<string, object>>().Where(o => U.B(o, "enabled") && U.S(o, "next") != "" && DateTime.Parse(U.S(o, "next")) <= DateTime.Now).ToList();
            }
            foreach (var o in due)
            {
                if (Jobs.AnyRunning("collect")) return;   // try again in 30 s
                RunSite(U.S(o, "siteId"), true);
            }
        }

        public static void RunNow(string siteId)
        {
            if (Jobs.AnyRunning("collect")) throw new Exception("a collection is already running");
            var t = new Thread(delegate () { try { RunSite(siteId, false); } catch (Exception e) { Log.Error("run now: " + e); } }) { IsBackground = true };
            t.Start();
        }

        /// <summary>Collect all switches of a site, taken from the saved project. Uses the saved (encrypted) logins only.</summary>
        static void RunSite(string siteId, bool scheduled)
        {
            Dictionary<string, object> o;
            lock (lk)
            {
                var d = Load(FilePath); object x;
                o = d.TryGetValue(siteId, out x) ? x as Dictionary<string, object> : null;
                if (o == null) o = U.D("siteId", siteId, "siteName", siteId, "legacy", true, "parallel", 6);
                if (scheduled) { o["next"] = NextRun(o, DateTime.Now).ToString("s"); d[siteId] = o; Store(FilePath, d); }
            }
            string projFile = Path.Combine(App.DataDir, "project.json");
            var hosts = new List<Dictionary<string, object>>();
            string siteName = U.S(o, "siteName");
            bool stel = false;   // telnet fallback allowed for this site
            string skey = "";   // the site's default login ("" = shared default of older sites)
            if (File.Exists(projFile))
            {
                var proj = App.Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(projFile, Encoding.UTF8));
                foreach (var site in U.L(proj, "sites")) if (U.S(site, "id") == siteId) { siteName = U.S(site, "name"); skey = U.S(site, "loginKey"); stel = U.B(site, "telnetFallback"); }
                foreach (var sw in U.L(proj, "switches"))
                {
                    string kind = U.S(sw, "kind");
                    if (U.S(sw, "siteId") != siteId || U.S(sw, "ip") == "" || (kind != "" && kind != "switch")) continue;
                    hosts.Add(U.D("ip", U.S(sw, "ip"), "hostname", U.S(sw, "hostname"), "vendor", U.S(sw, "vendor") == "unknown" ? "" : U.S(sw, "vendor"), "status", "queued", "msg", "", "file", ""));
                }
            }
            if (hosts.Count == 0) { Log.Warn("scheduled collect for " + siteName + ": no switches with an IP"); return; }
            if (App.SshPath == null || !Native.ConPtySupported()) { Log.Warn("scheduled collect skipped: ssh/ConPTY missing"); return; }
            var job = Jobs.Create("collect", siteId, siteName);
            lock (job.Lk) job.Items.AddRange(hosts);
            job.AddLog((scheduled ? "Scheduled" : "Collect all") + " run for site " + siteName + " (" + hosts.Count + " switches, saved logins)");
            job.Scheduled = true;
            if (!Vault.Unlocked) { job.AddLog("Skipped: the vault is locked (passphrase not entered since NETCOLLECT started)"); job.State = "failed"; }
            else try { Collector.RunJob(job, hosts, "", "", "", U.B(o, "legacy"), Math.Max(1, U.I(o, "parallel", 6)), skey, stel); job.State = "done"; }
            catch (Exception e) { job.AddLog("ERROR: " + e.Message); job.State = "failed"; }
            lock (lk)
            {
                var d = Load(FilePath); object x;
                if (d.TryGetValue(siteId, out x) && x is Dictionary<string, object>)
                {
                    var so = (Dictionary<string, object>)x;
                    lock (job.Lk) { so["lastRun"] = DateTime.Now.ToString("s"); so["lastResult"] = job.Items.Count(i => U.S(i, "status") == "done") + " ok / " + job.Items.Count + " switches"; }
                    Store(FilePath, d);
                }
                // results wait here until the window imports them (also after a restart)
                var pend = Load(PendingPath);
                string root = Path.GetFullPath(Path.Combine(App.DataDir, "collected"));
                string rel = job.ResultFile.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? job.ResultFile.Substring(root.Length).TrimStart('\\') : job.ResultFile;
                lock (job.Lk) pend[job.Id] = U.D("id", job.Id, "siteId", siteId, "siteName", siteName, "path", rel, "time", DateTime.Now.ToString("s"),
                    "log", job.Log.ToList(), "items", job.Items.Select(i => new Dictionary<string, object>(i)).ToList());
                Store(PendingPath, pend);
            }
        }

        public static object Pending() { lock (lk) return Load(PendingPath).Values.ToList(); }
        public static void Ack(string id) { lock (lk) { var p = Load(PendingPath); if (p.Remove(id ?? "")) Store(PendingPath, p); } }

        public static bool GetAutostart()
        {
            try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("NETCOLLECT") != null; } catch { return false; }
        }
        /// <summary>Moves the "start with Windows" entry of versions 1-2 (STP-Topology) to NETCOLLECT.</summary>
        public static void MigrateAutostart()
        {
            try
            {
                bool had;
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    had = k.GetValue("STP-Topology") != null;
                    if (had) k.DeleteValue("STP-Topology");
                }
                if (had) SetAutostart(true);
            }
            catch { }
        }
        public static void SetAutostart(bool on)
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue("NETCOLLECT", "\"" + Path.Combine(App.ProgramDir, "NETCOLLECT.exe") + "\" --background");
                else if (k.GetValue("NETCOLLECT") != null) k.DeleteValue("NETCOLLECT");
            }
            Log.Info("start with Windows: " + on);
        }
    }

    // ------------------------------------------------------------------ HTTP server
    sealed class HttpServer
    {
        TcpListener listener;
        volatile bool running;

        public int Start()
        {
            for (int p = 47800; p < 47850; p++)
            {
                try
                {
                    var l = new TcpListener(IPAddress.Loopback, p);
                    l.Start();
                    listener = l; running = true;
                    new Thread(Loop) { IsBackground = true, Name = "http" }.Start();
                    return p;
                }
                catch (SocketException) { }
            }
            throw new Exception("no free port between 47800 and 47849");
        }
        public void Stop() { running = false; try { listener.Stop(); } catch { } }

        void Loop()
        {
            while (running)
            {
                try { var c = listener.AcceptTcpClient(); ThreadPool.QueueUserWorkItem(Handle, c); }
                catch { if (!running) return; Thread.Sleep(50); }
            }
        }

        static void Handle(object o)
        {
            var client = (TcpClient)o;
            try
            {
                client.ReceiveTimeout = 60000; client.SendTimeout = 60000;
                var ns = client.GetStream();
                var hdr = new MemoryStream();
                while (true)
                {
                    int b = ns.ReadByte();
                    if (b < 0) return;
                    hdr.WriteByte((byte)b);
                    long L = hdr.Length;
                    if (L > 65536) return;
                    if (L >= 4) { byte[] x = hdr.GetBuffer(); if (x[L - 4] == 13 && x[L - 3] == 10 && x[L - 2] == 13 && x[L - 1] == 10) break; }
                }
                string head = Encoding.ASCII.GetString(hdr.GetBuffer(), 0, (int)hdr.Length);
                string[] lines = head.Split(new[] { "\r\n" }, StringSplitOptions.None);
                string[] rl = lines[0].Split(' ');
                if (rl.Length < 2) return;
                var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 1; i < lines.Length; i++) { int c = lines[i].IndexOf(':'); if (c > 0) headers[lines[i].Substring(0, c).Trim()] = lines[i].Substring(c + 1).Trim(); }
                int len = 0; string cl;
                if (headers.TryGetValue("Content-Length", out cl)) int.TryParse(cl, out len);
                if (len < 0 || len > 400 * 1024 * 1024) { Send(ns, 413, "text/plain", Encoding.UTF8.GetBytes("too large")); return; }
                byte[] body = new byte[len]; int got = 0;
                while (got < len) { int n = ns.Read(body, got, len - got); if (n <= 0) break; got += n; }
                string target = rl[1], path = target, query = "";
                int qi = target.IndexOf('?');
                if (qi >= 0) { path = target.Substring(0, qi); query = target.Substring(qi + 1); }
                var q = new Dictionary<string, string>();
                foreach (string kv in query.Split('&'))
                {
                    if (kv == "") continue;
                    int e = kv.IndexOf('=');
                    if (e < 0) q[Uri.UnescapeDataString(kv)] = ""; else q[Uri.UnescapeDataString(kv.Substring(0, e))] = Uri.UnescapeDataString(kv.Substring(e + 1).Replace('+', ' '));
                }
                Api.Handle(rl[0].ToUpperInvariant(), path, q, headers, Encoding.UTF8.GetString(body, 0, got), ns);
            }
            catch (Exception e) { Log.Error("http: " + e.Message); }
            finally { try { client.Close(); } catch { } }
        }

        public static void Send(Stream s, int code, string ctype, byte[] data)
        {
            string status = code == 200 ? "OK" : code == 403 ? "Forbidden" : code == 404 ? "Not Found" : code == 400 ? "Bad Request" : code == 413 ? "Payload Too Large" : "Error";
            string h = "HTTP/1.1 " + code + " " + status + "\r\nContent-Type: " + ctype + "\r\nContent-Length: " + data.Length +
                       "\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nConnection: close\r\n\r\n";
            byte[] hb = Encoding.ASCII.GetBytes(h);
            s.Write(hb, 0, hb.Length);
            s.Write(data, 0, data.Length);
            s.Flush();
        }
        public static void SendJson(Stream s, object o, int code = 200)
        {
            Send(s, code, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(App.Json.Serialize(o)));
        }
    }

    // ------------------------------------------------------------------ API
    static class Api
    {
        static string ProjectFile { get { return Path.Combine(App.DataDir, "project.json"); } }
        static readonly object saveLock = new object();

        public static void Handle(string method, string path, Dictionary<string, string> q, Dictionary<string, string> headers, string body, Stream s)
        {
            string host;
            headers.TryGetValue("Host", out host);
            if (host != "127.0.0.1:" + App.Port && host != "localhost:" + App.Port) { HttpServer.Send(s, 403, "text/plain", Encoding.UTF8.GetBytes("forbidden")); return; }

            if (method == "GET" && (path == "/" || path == "/index.html"))
            {
                string f = Path.Combine(App.ProgramDir, "app", "index.html");
                string html = File.Exists(f) ? File.ReadAllText(f, Encoding.UTF8) : "<h1>index.html missing - reinstall</h1>";
                string cfg = "window.__APP__ = " + App.Json.Serialize(U.D("token", App.Token, "version", App.Version, "dataDir", App.DataDir, "port", App.Port)) + ";";
                html = html.Replace("/*APPCONFIG*/", cfg);
                HttpServer.Send(s, 200, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(html));
                return;
            }
            if (method == "GET" && path == "/favicon.ico")
            {
                string f = Path.Combine(App.ProgramDir, "NETCOLLECT.ico");
                HttpServer.Send(s, File.Exists(f) ? 200 : 404, "image/x-icon", File.Exists(f) ? File.ReadAllBytes(f) : new byte[0]);
                return;
            }
            if (!path.StartsWith("/api/")) { HttpServer.Send(s, 404, "text/plain", Encoding.UTF8.GetBytes("not found")); return; }
            string tok;
            headers.TryGetValue("X-STP-Token", out tok);
            if (tok != App.Token) { HttpServer.Send(s, 403, "text/plain", Encoding.UTF8.GetBytes("bad token")); return; }

            try
            {
                Dictionary<string, object> b = null;
                if (method == "POST" && path != "/api/state" && body.Trim() != "") b = App.Json.Deserialize<Dictionary<string, object>>(body);
                switch (path)
                {
                    case "/api/cfgstore":
                        {
                            // running-configs are kept next to the project, one file per device, never in the project file itself
                            if (b == null) throw new Exception("missing body");
                            string id = U.S(b, "id");
                            if (!Regex.IsMatch(id, @"^[A-Za-z0-9\-]{8,64}$")) throw new Exception("invalid id");
                            string dir = Path.Combine(App.DataDir, "configs"); Directory.CreateDirectory(dir);
                            string file = Path.Combine(dir, id + ".txt");
                            if (U.B(b, "remove")) { try { File.Delete(file); } catch { } HttpServer.SendJson(s, U.D("ok", true)); return; }
                            if (b.ContainsKey("text"))
                            {
                                string text = U.S(b, "text"); if (text.Length > 8 * 1024 * 1024) throw new Exception("configuration too large");
                                Vault.WriteText(file, text);
                                HttpServer.SendJson(s, U.D("ok", true)); return;
                            }
                            HttpServer.SendJson(s, U.D("text", File.Exists(file) ? Vault.ReadText(file) : null));
                            return;
                        }
                    case "/api/vault":
                        {
                            string act = b == null ? "" : U.S(b, "action");
                            if (act == "unlock")
                            {
                                if (!Vault.Unlock(U.S(b, "passphrase"))) { HttpServer.SendJson(s, U.D("ok", false, "error", "Wrong passphrase")); return; }
                                ThreadPool.QueueUserWorkItem(_ => { Creds.Upgrade(); Vault.SealOldFiles(); });
                            }
                            else if (act == "setpass") Vault.SetPassphrase(U.S(b, "passphrase"));
                            else if (act == "lock") Vault.Lock();
                            HttpServer.SendJson(s, U.D("ok", true, "unlocked", Vault.Unlocked, "passphrase", Vault.HasPassphrase,
                                "cipher", "AES-256-CBC + HMAC-SHA-512", "kdf", Vault.HasPassphrase ? "PBKDF2-HMAC-SHA-512" : "Windows DPAPI"));
                            return;
                        }
                    case "/api/info":
                        HttpServer.SendJson(s, U.D("version", App.Version, "dataDir", App.DataDir, "programDir", App.ProgramDir, "ssh", App.SshPath,
                            "sshVersion", App.SshVersion, "conpty", Native.ConPtySupported(), "user", Environment.UserName, "machine", Environment.MachineName));
                        return;
                    case "/api/profiles":
                        HttpServer.SendJson(s, U.D("guard", ReadOnlyGuard.Description, "paging", Profiles.Paging, "commands", Profiles.Commands));
                        return;
                    case "/api/state":
                        if (method == "GET")
                        {
                            string t = File.Exists(ProjectFile) ? File.ReadAllText(ProjectFile, Encoding.UTF8) : "null";
                            HttpServer.Send(s, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(t));
                        }
                        else { SaveState(body); HttpServer.SendJson(s, U.D("ok", true, "file", ProjectFile)); }
                        return;
                    case "/api/scan":
                        {
                            if (Jobs.AnyRunning("scan")) throw new Exception("a scan is already running");
                            string subnets = U.S(b, "subnets"), comm = U.S(b, "community");
                            bool tel = U.B(b, "telnet");
                            if (!U.B(b, "andCollect"))
                            {
                                var sj = Jobs.Create("scan", U.S(b, "siteId"), U.S(b, "siteName"));
                                Jobs.Start(sj, delegate { Scanner.Run(sj, subnets, comm, null, tel); });
                                HttpServer.SendJson(s, U.D("id", sj.Id));
                                return;
                            }
                            // scan & collect: every switch is collected as soon as it has been found
                            if (App.SshPath == null) throw new Exception("Windows OpenSSH client (ssh.exe) not found. Add it under Settings > System > Optional features > OpenSSH Client.");
                            if (!Native.ConPtySupported()) throw new Exception("This Windows version has no pseudo console (needs Windows 10 1809 or newer).");
                            if (Jobs.AnyRunning("collect")) throw new Exception("a collection is already running");
                            if (!Vault.Unlocked) throw new Exception("The vault is locked - unlock it with your passphrase first (Settings).");
                            string user = U.S(b, "username"), pw = U.S(b, "password"), loginKey = U.S(b, "loginKey").Trim(), en = U.S(b, "enable");
                            if (loginKey != "" && !Regex.IsMatch(loginKey, @"^site-[A-Za-z0-9\-]+$")) throw new Exception("invalid login key");
                            if (pw != "" && U.B(b, "save")) Creds.Set(loginKey, user, pw, en, false);
                            bool legacy = U.B(b, "legacy"), tryUnknown = U.B(b, "tryUnknown");
                            int par = Math.Max(1, Math.Min(16, U.I(b, "parallel", 6)));
                            var scanJob = Jobs.Create("scan", U.S(b, "siteId"), U.S(b, "siteName"));
                            var cj = Jobs.Create("collect", U.S(b, "siteId"), U.S(b, "siteName"));
                            var queue = new BlockingCollection<Dictionary<string, object>>();
                            Action<Dictionary<string, object>> onFound = it =>
                            {
                                if (U.S(it, "vendor") == "" && !tryUnknown) return;
                                var h = U.D("ip", U.S(it, "ip"), "hostname", U.S(it, "hostname"), "vendor", U.S(it, "vendor"), "status", "queued", "msg", "", "file", "");
                                lock (cj.Lk) { cj.Items.Add(h); cj.Total++; }
                                cj.AddLog(U.S(it, "ip") + " found (" + (U.S(it, "vendor") == "" ? "vendor unknown" : U.S(it, "vendor")) + ") - collecting");
                                queue.Add(h);
                            };
                            Jobs.Start(scanJob, delegate { try { Scanner.Run(scanJob, subnets, comm, onFound, tel); } finally { queue.CompleteAdding(); } });
                            if (tel) cj.AddLog("Telnet fallback is allowed for this site.");
                            Jobs.Start(cj, delegate { Collector.RunStreaming(cj, scanJob, queue, user, pw, en, legacy, par, loginKey, tel); });
                            HttpServer.SendJson(s, U.D("id", scanJob.Id, "collectId", cj.Id));
                            return;
                        }
                    case "/api/collect":
                        {
                            if (App.SshPath == null) throw new Exception("Windows OpenSSH client (ssh.exe) not found. Add it under Settings > System > Optional features > OpenSSH Client.");
                            if (!Native.ConPtySupported()) throw new Exception("This Windows version has no pseudo console (needs Windows 10 1809 or newer).");
                            if (Jobs.AnyRunning("collect")) throw new Exception("a collection is already running");
                            if (!Vault.Unlocked) throw new Exception("The vault is locked - unlock it with your passphrase first (Settings).");
                            string user = U.S(b, "username"), pw = U.S(b, "password"), loginKey = U.S(b, "loginKey").Trim();
                            if (loginKey != "" && !Regex.IsMatch(loginKey, @"^site-[A-Za-z0-9\-]+$")) throw new Exception("invalid login key");
                            if (pw != "" && U.B(b, "save")) Creds.Set(loginKey, user, pw, U.S(b, "enable"), false);
                            var job = Jobs.Create("collect", U.S(b, "siteId"), U.S(b, "siteName"));
                            var hosts = new List<Dictionary<string, object>>();
                            foreach (var h in U.L(b, "hosts"))
                            {
                                string ip = U.S(h, "ip").Trim();
                                if (!Regex.IsMatch(ip, @"^\d{1,3}(\.\d{1,3}){3}$") && !Regex.IsMatch(ip, @"^[A-Za-z0-9][A-Za-z0-9.\-]*$")) continue;
                                var it = U.D("ip", ip, "hostname", U.S(h, "hostname"), "vendor", U.S(h, "vendor"), "status", "queued", "msg", "", "file", "");
                                hosts.Add(it);
                            }
                            lock (job.Lk) job.Items.AddRange(hosts);
                            string en = U.S(b, "enable");
                            bool legacy = U.B(b, "legacy");
                            int par = Math.Max(1, Math.Min(16, U.I(b, "parallel", 6)));
                            bool tel = U.B(b, "telnet");
                            if (tel) job.AddLog("Telnet fallback is allowed for this site: a switch that cannot be reached with SSH is tried with telnet (unencrypted).");
                            Jobs.Start(job, delegate { Collector.RunJob(job, hosts, user, pw, en, legacy, par, loginKey, tel); });
                            HttpServer.SendJson(s, U.D("id", job.Id));
                            return;
                        }
                    case "/api/job":
                        {
                            string id; q.TryGetValue("id", out id);
                            var job = Jobs.Get(id);
                            if (job == null) { HttpServer.SendJson(s, U.D("error", "unknown job"), 404); return; }
                            string a, c; q.TryGetValue("since", out a); q.TryGetValue("logSince", out c);
                            int since, logSince; int.TryParse(a, out since); int.TryParse(c, out logSince);
                            HttpServer.SendJson(s, job.Snapshot(since, logSince));
                            return;
                        }
                    case "/api/cancel":
                        {
                            var job = Jobs.Get(U.S(b, "id"));
                            if (job != null) { job.Cancel = true; job.AddLog("Cancel requested"); }
                            HttpServer.SendJson(s, U.D("ok", true));
                            return;
                        }
                    case "/api/runs":
                        HttpServer.SendJson(s, Runs());
                        return;
                    case "/api/run/load":
                        HttpServer.SendJson(s, LoadRun(U.S(b, "path")));
                        return;
                    case "/api/open":
                        {
                            string what = U.S(b, "what");
                            string dir = what == "collected" ? Path.Combine(App.DataDir, "collected") : what == "scans" ? Path.Combine(App.DataDir, "scans") :
                                         what == "logs" ? Path.Combine(App.DataDir, "logs") : App.DataDir;
                            string sub = U.S(b, "path");
                            if (sub != "")
                            {
                                string full = Path.GetFullPath(Path.Combine(App.DataDir, "collected", sub));
                                if (full.StartsWith(Path.GetFullPath(App.DataDir), StringComparison.OrdinalIgnoreCase) && Directory.Exists(full)) dir = full;
                            }
                            App.OpenFolder(dir);
                            HttpServer.SendJson(s, U.D("ok", true));
                            return;
                        }
                    case "/api/creds":
                        if (method == "POST")
                        {
                            string key = U.S(b, "key").Trim();
                            if (key != "" && !Regex.IsMatch(key, @"^[A-Za-z0-9][A-Za-z0-9.\-]*$")) throw new Exception("invalid key");
                            if (U.B(b, "remove")) Creds.Remove(key);
                            else Creds.Set(key, U.S(b, "username").Trim(), U.S(b, "password"), U.S(b, "enable"), U.B(b, "keep"));
                        }
                        HttpServer.SendJson(s, Creds.List());
                        return;
                    case "/api/ssh":
                        {
                            string who; string cl = Terminal.Open(U.S(b, "ip").Trim(), U.S(b, "client"), U.S(b, "loginKey").Trim(), out who);
                            int bar = who.IndexOf('|');
                            HttpServer.SendJson(s, U.D("client", cl, "login", who.Substring(0, bar), "user", who.Substring(bar + 1)));
                        }
                        return;
                    case "/api/schedule":
                        if (method == "POST") Scheduler.Save(b);
                        HttpServer.SendJson(s, Scheduler.List());
                        return;
                    case "/api/schedule/run":
                        Scheduler.RunNow(U.S(b, "siteId"));
                        HttpServer.SendJson(s, U.D("ok", true));
                        return;
                    case "/api/schedule/pending":
                        HttpServer.SendJson(s, Scheduler.Pending());
                        return;
                    case "/api/schedule/ack":
                        Scheduler.Ack(U.S(b, "id"));
                        HttpServer.SendJson(s, U.D("ok", true));
                        return;
                    case "/api/cleanup":
                        HttpServer.SendJson(s, Cleanup.Run(b));
                        return;
                    case "/api/ping/start":
                        {
                            var ips = U.L2(b, "ips").Where(x => Regex.IsMatch(x, @"^\d{1,3}(\.\d{1,3}){3}$")).Distinct().Take(PingMonitor.MaxDevices).ToList();
                            double iv = 1; try { iv = Convert.ToDouble(b.ContainsKey("interval") ? b["interval"] : 1, System.Globalization.CultureInfo.InvariantCulture); } catch { }
                            long total = 1000; try { total = Convert.ToInt64(b.ContainsKey("count") ? b["count"] : 1000); } catch { }
                            PingMonitor.Start(ips, iv, total, U.I(b, "timeout", 1000), U.I(b, "size", 32));
                            HttpServer.SendJson(s, PingMonitor.Status());
                            return;
                        }
                    case "/api/ping/stop": PingMonitor.Stop(); HttpServer.SendJson(s, PingMonitor.Status()); return;
                    case "/api/ping/reset": PingMonitor.Reset(); HttpServer.SendJson(s, PingMonitor.Status()); return;
                    case "/api/ping/status": HttpServer.SendJson(s, PingMonitor.Status()); return;
                    case "/api/ping":
                        {
                            // ICMP echo from this PC - read-only, nothing is sent to the devices except echo requests
                            var ips = U.L2(b, "ips").Where(x => Regex.IsMatch(x, @"^\d{1,3}(\.\d{1,3}){3}$")).Distinct().Take(1024).ToList();
                            var res = new Dictionary<string, object>();
                            var tasks = ips.Select(ip => new System.Net.NetworkInformation.Ping().SendPingAsync(ip, 1200).ContinueWith(t => {
                                long ms = -1;
                                try { if (!t.IsFaulted && t.Result.Status == System.Net.NetworkInformation.IPStatus.Success) ms = t.Result.RoundtripTime; } catch { }
                                lock (res) res[ip] = ms;
                            })).ToArray();
                            System.Threading.Tasks.Task.WaitAll(tasks, 5000);
                            lock (res) foreach (string ip in ips) if (!res.ContainsKey(ip)) res[ip] = -1L;
                            HttpServer.SendJson(s, U.D("results", res));
                            return;
                        }
                    case "/api/autostart":
                        if (method == "POST") Scheduler.SetAutostart(U.B(b, "on"));
                        HttpServer.SendJson(s, U.D("on", Scheduler.GetAutostart()));
                        return;
                    case "/api/quit":
                        HttpServer.SendJson(s, U.D("ok", true));
                        App.Quit();
                        return;
                }
                HttpServer.SendJson(s, U.D("error", "unknown endpoint"), 404);
            }
            catch (Exception e)
            {
                Log.Error(path + ": " + e.Message);
                HttpServer.SendJson(s, U.D("error", e.Message), 500);
            }
        }

        static void SaveState(string body)
        {
            if (!body.TrimStart().StartsWith("{")) throw new Exception("not a project");
            lock (saveLock)
            {
                string tmp = ProjectFile + ".tmp";
                File.WriteAllText(tmp, body, new UTF8Encoding(false));
                if (File.Exists(ProjectFile)) File.Replace(tmp, ProjectFile, null); else File.Move(tmp, ProjectFile);
                string bdir = Path.Combine(App.DataDir, "backups");
                string bk = Path.Combine(bdir, "project-" + DateTime.Now.ToString("yyyyMMdd-HH") + ".json");
                if (!File.Exists(bk)) File.Copy(ProjectFile, bk);
                foreach (var old in new DirectoryInfo(bdir).GetFiles("project-*.json").OrderByDescending(f => f.Name).Skip(96)) { try { old.Delete(); } catch { } }
            }
        }

        static List<Dictionary<string, object>> Runs()
        {
            var res = new List<Dictionary<string, object>>();
            string root = Path.Combine(App.DataDir, "collected");
            foreach (var sd in new DirectoryInfo(root).GetDirectories())
                foreach (var rd in sd.GetDirectories())
                    res.Add(U.D("site", sd.Name, "run", rd.Name, "path", sd.Name + "\\" + rd.Name, "files", rd.GetFiles("*.txt").Length, "time", rd.LastWriteTime.ToString("s")));
            return res.OrderByDescending(r => (string)r["time"]).Take(60).ToList();
        }

        static List<Dictionary<string, object>> LoadRun(string rel)
        {
            string root = Path.GetFullPath(Path.Combine(App.DataDir, "collected"));
            string full = Path.GetFullPath(Path.Combine(root, rel ?? ""));
            if (!full.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase) || !Directory.Exists(full)) throw new Exception("run not found");
            return new DirectoryInfo(full).GetFiles("*.txt").Select(f => U.D("file", f.Name, "text", Vault.ReadText(f.FullName))).ToList();
        }
    }
}
