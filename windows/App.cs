using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: AssemblyTitle("Chord Namer")]
[assembly: AssemblyProduct("Chord Namer")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

sealed class View
{
    public const string NoDevice = "未检测到 MIDI 输入设备。把 MODX M 用 USB 连上并开机后会自动识别；也可以直接用鼠标点琴键。";
    public readonly Model State = new Model();
    public readonly Grid Root;
    public readonly Piano Keys = new Piano();
    readonly Heading title = new Heading();
    readonly Staff staff = new Staff();
    public Midi Input;
    public Action SizeChanged;
    public double Height { get { return Get<StackPanel>("Status").Visibility==Visibility.Visible ? 604 : 572; } }
    public static Stream Resource(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }
    public static string ResourceText(string name) { using(var r = new StreamReader(Resource(name))) return r.ReadToEnd(); }
    public T Get<T>(string name) where T : class { return (T)Root.FindName(name); }

    public View()
    {
        using (var xaml = Resource("View.xaml")) Root = (Grid)XamlReader.Load(xaml);
        using (var stream = Resource("synth.png"))
        {
            var src = BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            var image = new CroppedBitmap(src,new Int32Rect(76,76,872,872));
            image.Freeze();
            Get<Border>("Logo").Background = new ImageBrush(image);
            RenderOptions.SetBitmapScalingMode(Get<Border>("Logo"),BitmapScalingMode.HighQuality);
        }
        Get<Grid>("StaffHost").Children.Add(staff);
        Get<Grid>("TitleHost").Children.Add(title);
        Get<Grid>("PianoHost").Children.Add(Keys);
        Root.SizeChanged += delegate {
            var hero = (Grid)Get<Grid>("StaffHost").Parent;
            hero.ColumnDefinitions[0].Width = new GridLength(Math.Min(297,Math.Max(220,hero.ActualWidth*.25)));
        };
        Keys.Tap = (m,modifier) => { State.Tap(m,modifier); Render(); };
        Get<CheckBox>("Multi").Click += delegate { State.Multi = Get<CheckBox>("Multi").IsChecked == true; };
        Get<CheckBox>("No5").Click += delegate { State.No5 = Get<CheckBox>("No5").IsChecked == true; Render(); };
        Get<Button>("Clear").Click += delegate { State.Clear(); Render(); };
        Get<Button>("Demo").Click += delegate { State.Demo(); Render(); };
        Get<Button>("Connect").Click += delegate { if (Input != null) Input.Refresh(true); };
        Get<ComboBox>("Devices").SelectionChanged += delegate {
            if (settingDevices || Input == null) return;
            int i = Get<ComboBox>("Devices").SelectedIndex - 1;
            State.Select(i < 0 ? IntPtr.Zero : Input.Handles[i]); Render();
        };
        Status(new string[0],NoDevice);
        Render();
    }

    bool settingDevices;
    public void Status(string[] names,string warning)
    {
        bool connected = names.Length != 0;
        var btn = Get<Button>("Connect");
        btn.Background = Graphic.Paint(connected ? "2E9D63" : "3F7FE8");
        btn.Content = connected ? "MIDI 已连接" : "连接 MIDI 键盘";
        var devices = Get<ComboBox>("Devices");
        settingDevices = true;
        devices.ItemsSource = new[]{"全部输入设备（"+names.Length+"）"}.Concat(names).ToArray();
        devices.SelectedIndex = Input == null ? 0 : Input.Handles.IndexOf(State.Selected)+1;
        devices.Visibility = connected ? Visibility.Visible : Visibility.Collapsed;
        settingDevices = false;
        Get<StackPanel>("Status").Visibility = warning.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Get<TextBlock>("Message").Text = warning;
        if (SizeChanged != null) SizeChanged();
    }

    static Border Chip(string text, bool note, bool bass, bool scale, bool compact)
    {
        double pad = note ? 6 : 8;
        return new Border {
            CornerRadius=new CornerRadius(note ? 7 : 14),
            Background=Graphic.Paint(bass ? "A9C7F5" : note ? "E4EFFF" : scale ? "EEF4FF" : "F7F7F7"),
            BorderBrush=Graphic.Paint(bass ? "6F96D8" : note ? "B3CBF0" : scale ? "B9CFF2" : "D4D4D4"),
            BorderThickness=new Thickness(1), Padding=new Thickness(compact ? 5 : note ? 8 : 10,0,compact ? 5 : note ? 8 : 10,0),
            Height=compact ? 22 : note ? 25 : 27, MinWidth=note ? (compact ? 42 : 56) : 0,
            Margin=new Thickness(0,0,pad,pad),
            Child=new TextBlock { Text=text, FontSize=compact ? 12 : note ? 13 : 13.5,
                HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Center,
                FontWeight=bass ? FontWeights.Bold : FontWeights.Normal,
                Foreground=Graphic.Paint(bass ? "08224F" : note ? "0B2A5B" : scale ? "123A75" : "222222") }
        };
    }

    public void Render()
    {
        var r = State.Current;
        title.Show(r); staff.Show(r); Keys.Show(r);
        AutomationProperties.SetName(title,r.Name);
        AutomationProperties.SetName(staff,r.Notes.Length==0 ? "空五线谱" : "五线谱："+string.Join(" ",r.Positions.Select(p=>p.Label)));
        Get<StackPanel>("Details").Visibility = r.Notes.Length==0 ? Visibility.Collapsed : Visibility.Visible;
        Get<TextBlock>("Detail").Text = r.Detail;
        Get<DockPanel>("Alternative").Visibility = r.Candidates.Count==0 ? Visibility.Collapsed : Visibility.Visible;
        var aliases = Get<WrapPanel>("Aliases").Children;
        var notes = Get<WrapPanel>("Chips").Children;
        aliases.Clear(); notes.Clear();
        bool compact = r.Candidates.Count >= 5 || r.Notes.Length >= 10;
        foreach (string name in r.Candidates)
        {
            bool scale = r.Scales.Contains(name);
            aliases.Add(Chip((scale ? "音阶：" : "")+name,false,false,scale,compact));
        }
        foreach (var p in r.Positions) notes.Add(Chip(p.Label,true,notes.Count==0,false,compact));
    }

    public void Capture(string path, double zoom)
    {
        Root.Measure(new Size(1220,Height)); Root.Arrange(new Rect(0,0,1220,Height)); Root.UpdateLayout();
        var bmp = new RenderTargetBitmap((int)(1220*zoom),(int)(Height*zoom),96*zoom,96*zoom,PixelFormats.Pbgra32);
        bmp.Render(Root);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        using (var stream = File.Create(path)) png.Save(stream);
    }
}

static class Program
{
    static string Arg(string[] args,string prefix)
    {
        string value = args.FirstOrDefault(a=>a.StartsWith(prefix,StringComparison.Ordinal));
        return value == null ? null : value.Substring(prefix.Length);
    }

    [STAThread]
    public static int Main(string[] args)
    {
        string report = Arg(args,"--report=");
        try
        {
            if (args.Contains("--selftest")) return Tests.Run(report,Arg(args,"--verify="));
            string icon = Arg(args,"--render-icon=");
            if (icon != null)
            {
                using(var src=View.Resource("synth.png")) using(var dst=File.Create(icon)) src.CopyTo(dst);
                return 0;
            }
            var app = new Application();
            var view = new View();
            string demo = Arg(args,"--demo="), demo2 = Arg(args,"--demo2="), capture = Arg(args,"--capture=");
            if (demo != null) { view.State.Set(Core.Parse(demo)); view.Render(); }
            if (capture != null)
            {
                var options = new HwndSourceParameters("Chord Namer capture") { ParentWindow=new IntPtr(-3), WindowStyle=0 };
                using (var source=new HwndSource(options))
                using (var midi=new Midi(source,view.State,view.Render,view.Status))
                {
                    view.Input = midi;
                    midi.Refresh(true);
                    if (demo2 != null) { view.State.Set(Core.Parse(demo2)); view.Render(); }
                    view.Capture(capture,2);
                    if (report != null) File.WriteAllText(report,"WinMM 成功打开的输入端口数 "+midi.Handles.Count+
                        "\r\n内容区 1220 × "+view.Height+"\r\n识别结果 "+view.State.Current.Name);
                }
                return 0;
            }
            var area = SystemParameters.WorkArea;
            double width = Math.Min(1220,area.Width-28);
            view.Root.Width = 1220;
            view.Root.Height = view.Height;
            var box = new Viewbox { Child=view.Root, Stretch=Stretch.Uniform, VerticalAlignment=VerticalAlignment.Top };
            var host = new Grid { Background=Graphic.Paint("F2F2F2"), Width=width };
            host.Children.Add(box);
            var window = new Window { Title="Chord Namer", Content=host, Background=host.Background,
                WindowStartupLocation=WindowStartupLocation.CenterScreen, SizeToContent=SizeToContent.WidthAndHeight,
                MinWidth=Math.Min(width,720), MinHeight=Math.Min(420,area.Height-30) };
            bool manual = false;
            view.SizeChanged = delegate {
                view.Root.Height = view.Height;
                if (!manual) host.Height = Math.Min(area.Height-52,width*view.Height/1220);
            };
            view.SizeChanged();
            window.SourceInitialized += delegate {
                var source = (HwndSource)PresentationSource.FromVisual(window);
                source.AddHook(delegate(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled) {
                    if ((msg == 0x231 || (msg == 5 && wp.ToInt32() == 2)) && !manual)
                    {
                        manual = true;
                        window.SizeToContent = SizeToContent.Manual;
                        host.Width = host.Height = double.NaN;
                    }
                    return IntPtr.Zero;
                });
                bool queued = false;
                view.Input = new Midi(source,view.State,delegate {
                    if (queued) return;
                    queued=true;
                    window.Dispatcher.BeginInvoke(DispatcherPriority.Render,new Action(delegate { queued=false; view.Render(); }));
                },view.Status);
                view.Input.Refresh(true);
            };
            window.Closed += delegate { if (view.Input != null) view.Input.Dispose(); };
            window.PreviewKeyDown += (s,e) => {
                if (Keyboard.Modifiers != ModifierKeys.Control) return;
                if (e.Key == Key.Q) window.Close();
                if (e.Key == Key.H) window.WindowState = WindowState.Minimized;
            };
            var menu = new ContextMenu();
            var about = new MenuItem { Header="关于 Chord Namer" };
            about.Click += delegate {
                var info = new Window { Title="关于 Chord Namer", Owner=window, Width=530, Height=400,
                    WindowStartupLocation=WindowStartupLocation.CenterOwner,
                    Content=new TextBox { IsReadOnly=true, TextWrapping=TextWrapping.Wrap, Padding=new Thickness(16),
                        VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                        Text="Chord Namer 1.0.0 · Windows x64\n\n按住 Ctrl 或 Shift 点琴键可叠加音符。\n\n"+View.ResourceText("Bravura.txt") } };
                info.ShowDialog();
            };
            menu.Items.Add(about);
            view.Get<Border>("Logo").ContextMenu=menu;
            if (demo2 != null)
            {
                var timer = new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(800) };
                timer.Tick += delegate { timer.Stop(); view.State.Set(Core.Parse(demo2)); view.Render(); };
                timer.Start();
            }
            return app.Run(window);
        }
        catch (Exception ex)
        {
            if (report != null) File.WriteAllText(report,ex.ToString());
            else if (args.Length == 0) MessageBox.Show("启动失败\n"+ex.Message,"Chord Namer");
            return 2;
        }
    }
}
