using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.Versioning;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;

[assembly: TargetFramework(".NETFramework,Version=v4.8")]
namespace CursorSwitch {
    internal sealed class Applet {
        readonly Window window;
        readonly Grid body;
        readonly TextBlock notice, current;
        readonly UniformGrid modes, files;
        bool busy, initialized;
        const string Filter = "Cursor Switch profile (*.cursorprofile)|*.cursorprofile";

        public Applet() {
            using (var xaml = Assembly.GetExecutingAssembly().GetManifestResourceStream("CursorSwitch.Window.xaml"))
                window = (Window)XamlReader.Load(xaml);
            var area = SystemParameters.WorkArea;
            window.MinWidth = Math.Min(310, area.Width);
            window.MinHeight = Math.Min(250, area.Height);
            window.Width = Math.Min(720, area.Width * .94);
            window.Height = Math.Min(590, area.Height * .92);
            body = Find<Grid>("Body"); current = Find<TextBlock>("Current"); notice = Find<TextBlock>("Notice");
            modes = Find<UniformGrid>("Modes"); files = Find<UniformGrid>("Files");
            body.SizeChanged += delegate {
                modes.Columns = body.ActualWidth < 380 ? 1 : 2;
                files.Columns = body.ActualWidth < 410 ? 1 : (body.ActualWidth < 590 ? 2 : 3);
            };
            On("Train", delegate { Apply("Training"); });
            On("Clean", delegate { Apply("Clean"); });
            On("Save", delegate {
                if (Confirm("Replace saved Training with the settings active right now?"))
                    Run(delegate { WindowsCursor.Capture().Save(WindowsCursor.Training); }, "Saved your current settings as Training.");
            });
            On("Export", Export);
            On("Import", Import);
            var menu = new ContextMenu { FontSize = 17 };
            AddItem(menu, "Mouse pointer settings", delegate { OpenSettings("ms-settings:easeofaccess-mousepointer"); });
            AddItem(menu, "Text cursor settings", delegate { OpenSettings("ms-settings:easeofaccess-cursor"); });
            menu.Items.Add(new Separator());
            var undo = AddItem(menu, "Undo last switch", delegate { Apply("Previous"); });
            AddItem(menu, "Restore this PC's original settings", delegate { Apply("Original"); });
            On("More", delegate {
                undo.IsEnabled = File.Exists(WindowsCursor.Previous);
                menu.PlacementTarget = Find<Button>("More"); menu.Placement = PlacementMode.Bottom; menu.IsOpen = true;
            });
            window.ContentRendered += delegate {
                if (initialized) return;
                initialized = true;
                Run(WindowsCursor.Initialize, "Training is ready. Choose a look before you share your screen.");
            };
            window.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e) { if (busy) e.Cancel = true; };
            window.Closed += delegate { WindowsCursor.CloseOwnedSettings(); };
        }
        T Find<T>(string name) where T : class { return (T)window.FindName(name); }
        void On(string name, Action handler) { Find<Button>(name).Click += delegate { handler(); }; }
        static MenuItem AddItem(ContextMenu menu, string title, Action handler) {
            var item = new MenuItem { Header = title };
            item.Click += delegate { handler(); }; menu.Items.Add(item); return item;
        }
        bool Confirm(string msg) {
            return MessageBox.Show(window, msg, window.Title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
        }
        static void OpenSettings(string uri) { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); }
        void Export() {
            var dialog = new SaveFileDialog { Filter = Filter, FileName = "Training.cursorprofile", DefaultExt = ".cursorprofile" };
            if (dialog.ShowDialog(window) == true)
                Run(delegate { Profile.Read(WindowsCursor.Training).Save(dialog.FileName); }, "Exported Training for another PC.");
        }
        void Import() {
            var dialog = new OpenFileDialog { Filter = Filter };
            if (dialog.ShowDialog(window) == true && Confirm("Replace saved Training with this file? You can apply it with Use Training."))
                Run(delegate { Profile.Read(dialog.FileName).Save(WindowsCursor.Training); }, "Imported. Select Use Training to apply it.");
        }
        void Apply(string choice) {
            Run(delegate {
                Profile p = choice == "Clean" ? Profile.Clean(WindowsCursor.Capture()) :
                    Profile.Read(choice == "Training" ? WindowsCursor.Training : choice == "Original" ? WindowsCursor.Original : WindowsCursor.Previous);
                WindowsCursor.Switch(p);
            }, choice == "Previous" ? "Undid the last switch." : choice + " settings are active.");
        }
        async void Run(Action work, string success) {
            if (busy) return;
            busy = true; body.IsEnabled = false; notice.Text = "Reading Windows settings...";
            try {
                current.Text = await Task.Run(delegate { work(); return WindowsCursor.Capture().Summary(); });
                notice.Text = success;
            } catch (Exception e) {
                notice.Text = "Could not finish. See the message for details.";
                MessageBox.Show(window, e.GetBaseException() is InvalidDataException ? e.GetBaseException().Message : e.Message,
                    window.Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            } finally { body.IsEnabled = true; busy = false; }
        }
        public void Show() { new Application().Run(window); }
    }
    internal static class Program {
        [STAThread] static int Main() {
            bool first;
            using (var gate = new Mutex(true, @"Local\Stringfest.CursorSwitch." + WindowsIdentity.GetCurrent().User.Value, out first)) {
                if (!first) { MessageBox.Show("Cursor Switch is already open.", "Cursor Switch"); return 1; }
                new Applet().Show();
            }
            return 0;
        }
    }
}
