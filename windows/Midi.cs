using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;

sealed class Pedal
{
    public readonly HashSet<int> Held = new HashSet<int>(), Sustained = new HashSet<int>();
    public bool On;
    public IEnumerable<int> Active { get { return Held.Union(Sustained); } }

    public bool Apply(int packed)
    {
        int kind = packed & 240, key = (packed >> 8) & 127, value = (packed >> 16) & 127;
        if (kind == 0x90 && value > 0) return Held.Add(key) | Sustained.Remove(key);
        if (kind == 0x80 || kind == 0x90)
        {
            if (!On) return Held.Remove(key) | Sustained.Remove(key);
            if (!Held.Remove(key)) return false;
            Sustained.Add(key);
            return true;
        }
        if (kind != 0xB0) return false;
        if (key == 64)
        {
            bool old = On;
            On = value >= 64;
            if (!On) Sustained.Clear();
            return old != On;
        }
        if (key != 120 && key != 123) return false;
        bool any = Held.Count + Sustained.Count > 0;
        Held.Clear(); Sustained.Clear();
        return any;
    }
}

sealed class Model
{
    public readonly HashSet<int> Mouse = new HashSet<int>();
    // A note-off or pedal change must only affect its own port and MIDI channel.
    readonly Dictionary<Tuple<IntPtr,int>,Pedal> channels = new Dictionary<Tuple<IntPtr,int>,Pedal>();
    public bool Multi, No5;
    public IntPtr Selected;
    public int DemoIndex;
    public Result Current { get { return Core.Recognize(Mouse.Union(channels.Values.SelectMany(p => p.Active)),No5); } }

    public bool Receive(IntPtr port, int data)
    {
        if (Selected != IntPtr.Zero && port != Selected) return false;
        int kind = data & 240;
        if (kind != 0x80 && kind != 0x90 && kind != 0xB0) return false;
        var id = Tuple.Create(port,data & 15);
        Pedal pedal;
        if (!channels.TryGetValue(id,out pedal)) channels[id] = pedal = new Pedal();
        return pedal.Apply(data);
    }
    public void Select(IntPtr port) { Selected = port; channels.Clear(); }
    public void Clear() { Mouse.Clear(); foreach (var pedal in channels.Values) pedal.Apply(0x7bb0); }
    public void Tap(int m, bool modifier)
    {
        if (Multi || modifier) { if (!Mouse.Add(m)) Mouse.Remove(m); }
        else if (Mouse.Count == 1 && Mouse.Contains(m)) Mouse.Clear();
        else Set(new[]{m});
    }
    public void Set(IEnumerable<int> notes) { Mouse.Clear(); Mouse.UnionWith(notes); }
    public void Demo()
    {
        Set(Core.Ascending(Data.Demos[DemoIndex]));
        DemoIndex = (DemoIndex + 1) % Data.Demos.Length;
    }
}

// CALLBACK_WINDOW keeps WinMM messages, hotplug refresh and all model updates on the UI thread.
sealed class Midi : IDisposable
{
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    struct Caps
    {
        public ushort Manufacturer, Product;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string Name;
        public uint Support;
    }
    [DllImport("winmm.dll")] static extern uint midiInGetNumDevs();
    [DllImport("winmm.dll")] static extern uint midiInGetDevCapsW(UIntPtr id, out Caps caps, uint size);
    [DllImport("winmm.dll")] static extern uint midiInOpen(out IntPtr handle, uint id, IntPtr window, IntPtr instance, uint flags);
    [DllImport("winmm.dll")] static extern uint midiInStart(IntPtr handle);
    [DllImport("winmm.dll")] static extern uint midiInStop(IntPtr handle);
    [DllImport("winmm.dll")] static extern uint midiInReset(IntPtr handle);
    [DllImport("winmm.dll")] static extern uint midiInClose(IntPtr handle);

    public readonly List<IntPtr> Handles = new List<IntPtr>();
    public readonly List<string> Names = new List<string>();
    readonly HwndSource source;
    readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
    readonly Model model;
    readonly Action render;
    readonly Action<string[],string> status;
    string[] devices;
    public const int DataMessage = 0x3C3;

    public Midi(HwndSource src, Model state, Action update, Action<string[],string> notify)
    {
        source = src; model = state; render = update; status = notify;
        source.AddHook(Hook);
        timer.Tick += delegate { Refresh(false); };
    }

    public void Refresh(bool force)
    {
        var ports = new List<string>();
        uint count = midiInGetNumDevs();
        for (uint id=0; id<count; id++)
        {
            Caps caps;
            ports.Add(midiInGetDevCapsW((UIntPtr)id,out caps,(uint)Marshal.SizeOf(typeof(Caps))) == 0
                ? caps.Name : "MIDI " + (id+1));
        }
        if (!force && devices != null && ports.SequenceEqual(devices)) return;
        int old = Handles.IndexOf(model.Selected);
        string selected = old >= 0 ? Names[old] : null;
        ClosePorts();
        devices = ports.ToArray();
        for (uint id=0; id<count; id++)
        {
            IntPtr handle;
            if (midiInOpen(out handle,id,source.Handle,IntPtr.Zero,0x10000) != 0) continue;
            if (midiInStart(handle) != 0) { midiInClose(handle); continue; }
            Handles.Add(handle); Names.Add(ports[(int)id]);
        }
        int index = Names.IndexOf(selected);
        model.Select(index >= 0 ? Handles[index] : IntPtr.Zero);
        string warning = ports.Count == 0 ? View.NoDevice :
            Handles.Count < ports.Count ? "有 MIDI 输入设备无法打开，请检查设备是否被占用，再点右上角重试。" : "";
        status(Names.ToArray(),warning);
        render();
        timer.Start();
    }

    public IntPtr Hook(IntPtr hwnd, int msg, IntPtr port, IntPtr param, ref bool handled)
    {
        if ((msg == DataMessage || msg == 0x3CC) && Handles.Contains(port))
        {
            handled = true;
            if (model.Receive(port,unchecked((int)param.ToInt64()))) render();
        }
        return IntPtr.Zero;
    }

    void ClosePorts()
    {
        foreach (IntPtr h in Handles) { midiInStop(h); midiInReset(h); midiInClose(h); }
        Handles.Clear(); Names.Clear();
    }
    public void Dispose() { timer.Stop(); source.RemoveHook(Hook); ClosePorts(); }
}
