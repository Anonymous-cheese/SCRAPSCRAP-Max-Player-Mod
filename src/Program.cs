using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

[assembly: AssemblyTitle("SCRAPSCRAP Max Player Mod")]
[assembly: AssemblyProduct("SCRAPSCRAP Max Player Mod")]
[assembly: AssemblyVersion("1.2.1.0")]
[assembly: AssemblyFileVersion("1.2.1.0")]

namespace ScrapMoreSetup {
    internal sealed class Window : System.Windows.Window {
        readonly Border panel;
        readonly TextBox folder, customCount;
        readonly TextBlock found, who, hint, state, info;
        readonly Button install, remove, steam;
        readonly StackPanel customRow;
        readonly UniformGrid choices;
        readonly RadioButton custom;
        readonly DispatcherTimer watch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        readonly Brush accent, soft;
        static readonly Brush Warning = new SolidColorBrush(Color.FromRgb(255,203,128));
        string root;
        bool waiting, busy, installed;
        int count;
        T Part<T>(string name) where T : FrameworkElement { return (T)panel.FindName(name); }

        internal Window() {
            Title = "SCRAPSCRAP Max Player Mod";
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.CanMinimize;
            MaxHeight = SystemParameters.WorkArea.Height;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Panel.xaml"))
                panel = (Border)XamlReader.Load(stream);
            Background = panel.Background;
            Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            accent = (Brush)panel.FindResource("Accent"); soft = (Brush)panel.FindResource("Soft");
            folder = Part<TextBox>("Folder"); customCount = Part<TextBox>("CustomCount");
            found = Part<TextBlock>("Found"); who = Part<TextBlock>("Who"); hint = Part<TextBlock>("Hint");
            state = Part<TextBlock>("State"); info = Part<TextBlock>("Info");
            install = Part<Button>("Install"); remove = Part<Button>("Remove"); steam = Part<Button>("Steam");
            choices = Part<UniformGrid>("Choices"); customRow = Part<StackPanel>("CustomRow");
            foreach (int value in new[] {4,6,8,12,16}) {
                var button = NewChoice(value.ToString(CultureInfo.InvariantCulture));
                button.Tag = value;
                button.Checked += delegate { SetChoice(value); };
            }
            custom = NewChoice("Custom"); custom.FontSize = 14;
            custom.Checked += delegate {
                customRow.Visibility = Visibility.Visible;
                ReadCustom();
                customCount.Focus(); customCount.SelectAll();
            };
            customCount.TextChanged += delegate { if (custom.IsChecked == true) ReadCustom(); };
            Part<Button>("Browse").Click += delegate {
                var dialog = new OpenFileDialog { Filter = "SCRAPSCRAP|scrapscrap.exe", Title = "Select scrapscrap.exe" };
                if (root != null) dialog.InitialDirectory = root;
                if (dialog.ShowDialog(this) == true) LoadGame(Path.GetDirectoryName(dialog.FileName));
            };
            install.Click += async delegate { await Apply(); };
            remove.Click += async delegate {
                if (MessageBox.Show(this, "Remove ScrapMore.dll and keep the loader, settings and other plugins?",
                    Title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                    await Operate(delegate { Installer.Remove(root); }, delegate {
                        Status("Mod removed", "The loader, player setting and other plugins are still in the game folder.");
                    });
            };
            steam.Click += delegate {
                try { Process.Start(new ProcessStartInfo("steam://rungameid/5279840") { UseShellExecute = true }); }
                catch (Exception e) { Status("Open SCRAPSCRAP from Steam", e.Message, true); }
            };
            watch.Tick += async delegate { await CheckFirstLaunch(); };
            Closing += delegate(object s, System.ComponentModel.CancelEventArgs e) { if (busy) e.Cancel = true; };
            Loaded += delegate {
                try { LoadGame(Game.Find()); } catch (Exception e) { LoadGame(null); Status("Choose the game folder",e.Message,true); }
                watch.Start();
            };
            Closed += delegate { watch.Stop(); };
        }
        RadioButton NewChoice(string label) {
            var button = new RadioButton { Content = label, Margin = new Thickness(4,0,4,0) };
            choices.Children.Add(button); return button;
        }
        void SetChoice(int value) {
            customRow.Visibility = Visibility.Collapsed;
            customCount.Text = value.ToString(CultureInfo.InvariantCulture);
            ShowCount(value);
        }
        void ReadCustom() {
            int value;
            if (!Int32.TryParse(customCount.Text, NumberStyles.None, CultureInfo.InvariantCulture, out value)
                || value < 2 || value > 127) value = 0;
            ShowCount(value);
        }
        void ShowCount(int value) {
            count = value;
            who.Text = count == 0 ? "" : "1 host + " + (count - 1) + (count == 2 ? " guest" : " guests");
            hint.Text = count == 0 ? "Enter a whole number from 2 to 127." : "Eight is the default. Choose Custom for any count from 2 to 127.";
            hint.Foreground = count == 0 ? Warning : soft;
            install.IsEnabled = root != null && count != 0;
        }
        void SelectCount(int value) {
            foreach (RadioButton choice in choices.Children) {
                if (choice.Tag is int && (int)choice.Tag == value) {
                    choice.IsChecked = true; SetChoice(value); return;
                }
            }
            custom.IsChecked = true;
            customCount.Text = value.ToString(CultureInfo.InvariantCulture);
            ReadCustom();
        }
        void Status(string label, string detail, bool warn = false) {
            state.Text = label; info.Text = detail; state.Foreground = warn ? Warning : accent;
        }
        void LoadGame(string path) {
            waiting = false; root = null; installed = false;
            folder.Text = path ?? "Select scrapscrap.exe"; folder.ToolTip = path;
            SelectCount(8); UpdateActions();
            found.Foreground = soft;
            found.Text = "In Steam, choose Manage → Browse local files to find SCRAPSCRAP.";
            if (path == null) { Status("Choose the game folder","Click Browse and select scrapscrap.exe."); return; }
            try {
                Game.Validate(path);
                int saved = new Settings(Installer.ReadConfig(path)).Count;
                installed = Installer.KnownPlugin(Files.FileHash(Files.PathFor(path, Installer.Plugin)));
                root = path; SelectCount(saved); UpdateActions();
                found.Text = "SCRAPSCRAP game folder verified."; found.Foreground = accent;
                Status(installed ? "ScrapMore installed" : "Ready to install", installed ?
                    "Close the game and apply a player count for the next lobby." :
                    "Setup includes ScrapMore and BepInEx. Close the game before installing.");
            } catch (Exception e) { Status("Check the game folder", e.Message, true); }
        }
        void UpdateActions() {
            install.Content = waiting ? "_Check first launch" : installed ? "_Apply settings" : "_Install mod";
            install.IsEnabled = root != null && count != 0;
            steam.Visibility = waiting ? Visibility.Visible : Visibility.Collapsed;
            remove.Visibility = installed && !waiting ? Visibility.Visible : Visibility.Collapsed;
        }
        async Task CheckFirstLaunch() {
            if (!waiting || busy || count == 0) return;
            try { if (!Game.Running() && Installer.Ready(root)) await Apply(); }
            catch (Exception e) { waiting = false; UpdateActions(); Status("Setup paused", e.Message, true); }
        }
        async Task Apply() {
            int selected = count;
            if (selected == 0) return;
            bool firstLaunch = false;
            await Operate(delegate {
                if (Game.Running()) throw new IOException("Close SCRAPSCRAP before continuing.");
                Installer.InstallLoader(root);
                firstLaunch = !Installer.Ready(root);
                if (firstLaunch) Installer.SaveFirstLaunchCount(root, selected);
                else Installer.Apply(root, selected);
            }, delegate {
                waiting = firstLaunch;
                if (waiting) Status("Ready for first launch", selected + " slots saved. Open the game in Steam, wait for the title screen, then exit. Leave setup open to finish automatically or reopen it afterward.");
                else Status("Files verified  •  " + selected + " slots", "Start SCRAPSCRAP in Steam and host a new lobby.");
            });
        }
        async Task Operate(Action action, Action success) {
            if (busy || root == null) return;
            busy = true; panel.IsEnabled = false;
            Status("Checking game files…", "Keep setup open while it verifies the installation.");
            try {
                await Task.Run(action);
                installed = Installer.KnownPlugin(Files.FileHash(Files.PathFor(root, Installer.Plugin)));
                success(); UpdateActions();
            } catch (Exception e) { waiting = false; UpdateActions(); Status("Setup paused", e.Message, true); }
            finally { busy = false; panel.IsEnabled = true; }
        }
        [STAThread]
        internal static void Main() {
            bool owner;
            using (var guard = new Mutex(true, @"Local\ScrapMoreSetup", out owner)) {
                if (owner) new Application().Run(new Window()); else MessageBox.Show("SCRAPSCRAP Max Player Mod is already open.");
            }
        }
    }
}
