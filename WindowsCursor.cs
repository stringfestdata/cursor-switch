using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;

namespace CursorSwitch {
    internal static class WindowsCursor {
        const string Cursors = @"Control Panel\Cursors";
        const string Access = @"Software\Microsoft\Accessibility";
        const string Indicator = Access + @"\CursorIndicator";
        const string AT = @"Software\Microsoft\Windows NT\CurrentVersion\Accessibility";
        static readonly string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        static readonly string windowsCursors = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Cursors");
        static readonly string generated = Path.Combine(local, @"Microsoft\Windows\Cursors");
        internal static readonly string Home = Path.Combine(local, @"Stringfest\CursorSwitch");
        internal static readonly string Training = Path.Combine(Home, "Training.cursorprofile");
        internal static readonly string Original = Path.Combine(Home, "Original.cursorprofile");
        internal static readonly string Previous = Path.Combine(Home, "Previous.cursorprofile");

        [DllImport("user32.dll", EntryPoint="SystemParametersInfoW", SetLastError=true)]
        static extern bool GetSPI(uint action, uint param, out int value, uint flags);
        [DllImport("user32.dll", EntryPoint="SystemParametersInfoW", SetLastError=true)]
        static extern bool SetSPI(uint action, uint param, IntPtr value, uint flags);
        static int Get(uint action) {
            int value;
            if (!GetSPI(action, 0, out value, 0)) throw new Win32Exception(Marshal.GetLastWin32Error());
            return value;
        }
        static void Set(uint action, int number, bool uiParam, uint flags) {
            if (!SetSPI(action, uiParam ? (uint)number : 0, uiParam ? IntPtr.Zero : new IntPtr(number), flags))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows could not apply setting 0x" + action.ToString("X") + ".");
        }
        static object Read(string key, string name) {
            using (var k = Registry.CurrentUser.OpenSubKey(key)) return k == null ? null : k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        }
        static void Write(string key, string name, object value, RegistryValueKind kind) {
            using (var k = Registry.CurrentUser.OpenSubKey(key)) {
                object old = k == null ? null : k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (Object.Equals(value, old) && (value == null || k.GetValueKind(name) == kind)) return;
            }
            using (var k = Registry.CurrentUser.CreateSubKey(key)) {
                if (value == null) k.DeleteValue(name, false); else k.SetValue(name, value, kind);
            }
        }
        static bool IndicatorOn() {
            return ((string)Read(AT, "Configuration") ?? "").Split(',').Any(x => String.Equals(x.Trim(), "cursorindicator", StringComparison.OrdinalIgnoreCase));
        }
        static int? Number(string key, string name) { return (int?)Read(key, name); }
        static bool SameDir(string a, string b) { return String.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
        static byte[] ReadImage(string path) {
            using (var f = File.OpenRead(path)) {
                if (f.Length > Profile.ImageLimit) throw new InvalidDataException("Cursor image exceeds 4 MB.");
                using (var reader = new BinaryReader(f)) return reader.ReadBytes((int)f.Length);
            }
        }
        internal static Profile Capture() {
            var p = new Profile { Version = 1, BaseSize = Number(Cursors,"CursorBaseSize"), PointerSize = Number(Access,"CursorSize"),
                Style = Number(Access,"CursorType"), Color = Number(Access,"CursorColor"), Scheme = (string)Read(Cursors,""),
                SchemeSource = Number(Cursors,"Scheme Source"), Indicator = IndicatorOn(), IndicatorSize = Number(Indicator,"IndicatorType"),
                IndicatorColor = Number(Indicator,"IndicatorColor"), CaretWidth = Get(0x2006), Trails = Get(0x5e), LocateOnCtrl = Get(0x101c) != 0 };
            using (var key = Registry.CurrentUser.OpenSubKey(Cursors)) {
                p.Roles = Profile.RoleNames.Select(name => {
                    string raw = key == null ? null : (string)key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    var role = new CursorRole { Name = name, Expand = raw != null && key.GetValueKind(name) == RegistryValueKind.ExpandString };
                    if (String.IsNullOrEmpty(raw)) { role.Source = raw == null ? "absent" : "empty"; return role; }
                    string path = Environment.ExpandEnvironmentVariables(raw);
                    if (!Path.IsPathRooted(path)) path = Path.Combine(windowsCursors, path);
                    path = Path.GetFullPath(path);
                    role.FileName = Path.GetFileName(path);
                    string dir = Path.GetDirectoryName(path);
                    if (SameDir(dir, windowsCursors)) role.Source = "windows";
                    else {
                        role.Source = SameDir(dir, generated) ? "generated" : "embedded";
                        role.Image = ReadImage(path);
                        if (role.Source == "embedded") role.FileName = name + Path.GetExtension(path);
                    }
                    return role;
                }).ToArray();
            }
            p.Validate();
            return p;
        }
        static string Resolve(CursorRole r) {
            if (r.Source == "absent") return null;
            if (r.Source == "empty") return "";
            string path;
            if (r.Source == "windows") {
                path = Path.Combine(windowsCursors, r.FileName);
                if (!File.Exists(path)) throw new FileNotFoundException("Missing Windows cursor " + r.FileName);
            } else {
                path = Path.Combine(generated, r.FileName);
                if (r.Source != "generated" || !File.Exists(path) || !ReadImage(path).SequenceEqual(r.Image)) {
                    // Keep imported artwork private to this app. Never overwrite Windows' generated cursor files.
                    string assets = Path.Combine(Home, "Images");
                    Directory.CreateDirectory(assets);
                    path = Path.Combine(assets, Profile.Hash(r.Image) + Path.GetExtension(r.FileName));
                    if (!File.Exists(path)) {
                        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                        try { File.WriteAllBytes(temp, r.Image); File.Move(temp, path); }
                        finally { if (File.Exists(temp)) File.Delete(temp); }
                    } else if (!ReadImage(path).SequenceEqual(r.Image)) throw new IOException("The cached cursor file is damaged.");
                }
            }
            string old = (string)Read(Cursors,r.Name);
            if (old != null && SameDir(Environment.ExpandEnvironmentVariables(old), path)) return old;
            return path;
        }

        // Use the Windows Settings toggle so the running text indicator and the sign-in preference
        // change together. Windows owns the list of enabled assistive technologies.
        static IntPtr ownedSettings;
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd, int command);
        static AutomationElement FindSwitch(IntPtr hwnd, Condition id) {
            try { return AutomationElement.FromHandle(hwnd).FindFirst(TreeScope.Descendants, id); }
            catch (ElementNotAvailableException) { return null; }
            catch (InvalidOperationException) { return null; }
        }
        internal static void CloseOwnedSettings() {
            if (SettingsWindows().Contains(ownedSettings) && IsIconic(ownedSettings))
                PostMessage(ownedSettings, 0x10, IntPtr.Zero, IntPtr.Zero);
            ownedSettings = IntPtr.Zero;
        }
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr w,IntPtr l);
        static void SetIndicator(bool on) {
            if (IndicatorOn() == on) return;
            var existing = SettingsWindows();
            IntPtr settings = IntPtr.Zero;
            try {
                var id = new PropertyCondition(AutomationElement.AutomationIdProperty,
                    "SystemSettings_Accessibility_CursorIndicator_IsEnabled_ToggleSwitch");
                var timer = Stopwatch.StartNew();
                long nextLaunch = 0;
                while (timer.ElapsedMilliseconds < 15000) {
                    foreach (var candidate in SettingsWindows()) {
                        var element = FindSwitch(candidate, id);
                        object pattern;
                        if (element != null && element.Current.IsEnabled && element.TryGetCurrentPattern(TogglePattern.Pattern, out pattern)) {
                            settings = candidate;
                            if (!existing.Contains(settings)) ownedSettings = settings;
                            var toggle = (TogglePattern)pattern;
                            if ((toggle.Current.ToggleState == ToggleState.On) != on) toggle.Toggle();
                            for (int i = 0; i < 60; i++) {
                                if (IndicatorOn() == on && (toggle.Current.ToggleState == ToggleState.On) == on) return;
                                Thread.Sleep(100);
                            }
                            throw new IOException("Windows did not confirm the text indicator change.");
                        }
                    }
                    if (timer.ElapsedMilliseconds >= nextLaunch) {
                        try { Process.Start(new ProcessStartInfo("ms-settings:easeofaccess-cursor") { UseShellExecute = true }); }
                        catch (Win32Exception) { /* Windows can still be closing an earlier Settings window. Retry. */ }
                        nextLaunch = timer.ElapsedMilliseconds + 3000;
                    }
                    Thread.Sleep(180);
                }
                throw new IOException("Windows did not confirm the Text cursor indicator switch. Check Settings > Accessibility > Text cursor.");
            } finally {
                if (ownedSettings != IntPtr.Zero && settings == ownedSettings)
                    ShowWindowAsync(ownedSettings, 6);
            }
        }
        delegate bool EnumWindowCallback(IntPtr window, IntPtr context);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowCallback callback, IntPtr context);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        static IntPtr[] SettingsWindows() {
            // UWP Settings can transfer its window to ApplicationFrameHost after launch.
            var hosts = new HashSet<int>();
            foreach (string name in new[] { "SystemSettings", "ApplicationFrameHost" })
                foreach (var process in Process.GetProcessesByName(name))
                    using (process) hosts.Add(process.Id);
            var result = new List<IntPtr>();
            EnumWindows(delegate(IntPtr hwnd, IntPtr context) {
                uint pid;
                GetWindowThreadProcessId(hwnd,out pid);
                if (hosts.Contains((int)pid) && IsWindowVisible(hwnd)) result.Add(hwnd);
                return true;
            }, IntPtr.Zero);
            return result.ToArray();
        }
        static Dictionary<string,string> Prepare(Profile p) {
            p.Validate();
            return p.Roles.ToDictionary(r => r.Name, Resolve);
        }
        static void Apply(Profile p, Dictionary<string,string> paths) {
            bool restyle = p.IndicatorSize != Number(Indicator,"IndicatorType") || p.IndicatorColor != Number(Indicator,"IndicatorColor");
            if (!p.Indicator || restyle) SetIndicator(false);
            Write(Indicator, "IndicatorType", p.IndicatorSize, RegistryValueKind.DWord);
            Write(Indicator, "IndicatorColor", p.IndicatorColor, RegistryValueKind.DWord);
            Write(Access, "CursorColor", p.Color, RegistryValueKind.DWord);
            Write(Access, "CursorType", p.Style, RegistryValueKind.DWord);
            Write(Access, "CursorSize", p.PointerSize, RegistryValueKind.DWord);
            Write(Cursors, "", p.Scheme, RegistryValueKind.String);
            Write(Cursors, "Scheme Source", p.SchemeSource, RegistryValueKind.DWord);
            foreach (var r in p.Roles) Write(Cursors, r.Name, paths[r.Name], r.Expand ? RegistryValueKind.ExpandString : RegistryValueKind.String);
            Write(Cursors, "CursorBaseSize", p.BaseSize, RegistryValueKind.DWord);
            Set(0x2029, p.BaseSize ?? 32, false, 2); // Live cursor base size on Windows 11.
            Set(0x57, 0, false, 2); // Reload desktop cursor images.
            if (Get(0x2006) != p.CaretWidth) Set(0x2007, p.CaretWidth, false, 3);
            if (Get(0x5e) != p.Trails) Set(0x5d, p.Trails, true, 3);
            if ((Get(0x101c) != 0) != p.LocateOnCtrl) Set(0x101d, p.LocateOnCtrl ? 1 : 0, false, 3);
            SetIndicator(p.Indicator);
            if (IndicatorOn() != p.Indicator || Get(0x2006) != p.CaretWidth || Get(0x5e) != p.Trails ||
                (Get(0x101c) != 0) != p.LocateOnCtrl || Number(Cursors,"CursorBaseSize") != p.BaseSize ||
                Number(Access,"CursorSize") != p.PointerSize || Number(Access,"CursorType") != p.Style ||
                Number(Access,"CursorColor") != p.Color ||
                p.Roles.Any(r => !Object.Equals(Read(Cursors,r.Name), paths[r.Name])))
                throw new IOException("Windows did not retain all requested settings.");
        }
        internal static void Initialize() {
            Directory.CreateDirectory(Home);
            if (!File.Exists(Original) || !File.Exists(Training)) {
                Profile first = Capture();
                if (!File.Exists(Original)) first.Save(Original);
                if (!File.Exists(Training)) first.Save(Training);
            }
        }
        internal static void Switch(Profile target) {
            var paths = Prepare(target);
            Profile before = Capture();
            var old = before.Roles.ToDictionary(r => r.Name, r => (string)Read(Cursors,r.Name));
            before.Save(Previous);
            try { Apply(target, paths); }
            catch (Exception failure) {
                try { Apply(before, old); }
                catch (Exception rollback) {
                    throw new IOException(failure.Message + "\nRecovery also needs attention: " + rollback.Message +
                        "\nYour pre-switch profile is saved at " + Previous, failure);
                }
                throw new IOException(failure.Message + "\nRestored the settings from before this switch.", failure);
            }
        }
    }
}
