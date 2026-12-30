using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Runtime.InteropServices;

static class Tests
{
    static readonly List<string> lines = new List<string>();
    static int failed;
    static void Check(string label, bool ok)
    {
        if (!ok) failed++;
        lines.Add((ok ? "PASS " : "FAIL ")+label);
    }
    static Result Rec(string input, bool no5=true, string spelling="auto")
    { return Core.Recognize(Core.Parse(input),no5,spelling); }
    static void Name(string input,string expected,string mode="auto")
    {
        string got = Rec(input,true,mode).Name;
        Check(input+" → "+expected+" ["+got+"]",got==expected);
    }
    static void Spell(string notes,string expected=null)
    {
        Check("拼写 "+notes,string.Join(" ",Rec(notes).Positions.Select(p=>p.Name))==(expected ?? notes));
    }
    static void Alias(string input,params string[] names)
    {
        var r=Rec(input);
        Check("候选 "+input+" → "+string.Join(", ",names),names.All(r.Candidates.Contains));
    }
    static void Detail(string input,string name,string description)
    {
        var r=Rec(input);
        Check(name+" "+description,r.Name==name && r.Detail==description);
    }
    static void Scale(string notes,string names)
    {
        var scales=Rec(notes).Scales;
        Check(notes+" 音阶 "+names,string.Join("|",scales)==names);
    }
    static string Segments(string name)
    { return string.Join(" ",Core.Split(name).Select(p=>p.Role+":"+p.Text)); }

    // Same cases and order as native/Sources/CoreSelfTest.swift.
    static void Regression()
    {
        foreach(var row in Data.required) Name(row[0],row[1]);
        Name("Bb D F Ab Cb","Bb7b9"); Name("Bb D F Ab C#","Bb7#9"); Name("C# F G# B E","C#7#9");
        Name("F# A# C# E C","F#7#11"); Name("F# A C E","F#m7b5"); Name("Bb D F A C","Bbmaj9");
        Spell("C E G Bb D#"); Spell("Bb D F Ab Cb"); Spell("Bb D F Ab C#"); Spell("C# F G# B E","C# E# G# B E"); Spell("C E G Bb Db Ab");
        Name("Bb D F A C","A#maj9","sharp"); Name("C# F G# B E","Db7#9","flat");
        Alias("C E G Bb D#","C7alt"); Alias("C E G Bb Db Ab","C7alt"); Alias("C E Gb Bb Db","C7alt");
        Check("C7b9 排除 alt",!Rec("C E G Bb Db").Candidates.Contains("C7alt"));
        Check("C9#11 排除 alt",!Rec("C E G Bb D F#").Candidates.Contains("C7alt"));
        Alias("C Eb Gb Bb","Cø7"); Alias("C E G B","CΔ7","CM7"); Alias("C Eb Gb A","C°7");
        Alias("C E G A D","C69"); Alias("C E G A","Am7/C"); Alias("C E G Bb D F A","Fmaj13/C","Gm13/C");
        var slash=Rec("E G B C");
        Check("斜线别名",slash.Name=="Cmaj7/E" && slash.Candidates.Contains("CΔ7/E") && slash.Candidates.Contains("CM7/E"));
        var off=Rec("C E B",false);
        Check("关闭 no5",off.Name=="Cmaj7" && !off.Candidates.Any(n=>n.Contains("(no5)")));
        Detail("C E G A","C6","原位（根音 C）"); Detail("E G B C","Cmaj7/E","第一转位（低音 E）");
        Detail("C Bb","C–Bb","小七度 · 暂不判定和弦性质");
        Detail("G C","G–C","强力和弦（G + C，纯四度）"); Detail("C G","C5","强力和弦（C + G，纯五度）");
        Check("小六度",Rec("E C").Detail.Contains("小六度") && !Rec("E C").Detail.Contains("转位"));
        Check("单音与空输入",Rec("E").Kind=="single" && Rec("E").Name=="E" && Rec("").Kind=="empty");
        foreach (var row in Data.splits)
        {
            var parts=Core.Split(row[0]);
            Func<string,string> extract = role => string.Concat(parts.Where(p=>p.Role==role).Select(p=>p.Text));
            Check("排版 "+row[0],extract("root")==row[1] && extract("quality")==row[2] &&
                extract("tensions")==row[3] && extract("bass")== (row[4]==null ? "" : "/"+row[4]) &&
                string.Concat(parts.Select(p=>p.Text))==row[0]);
        }
        Check("7alt 顺序",Segments("C7alt")=="root:C quality:7alt");
        Check("斜线顺序",Segments("Cmaj7(no5)/E")=="root:C quality:maj7 tensions:(no5) bass:/E");
        string major="C 伊奥尼亚 Ionian|C 大调音阶|A 自然小调";
        Scale("C D E F G A B",major);
        Scale("D E F G A B C","D 多利亚 Dorian|C 大调音阶|A 自然小调");
        Scale("E F G A B C D","E 弗里吉亚 Phrygian|C 大调音阶|A 自然小调");
        Scale("F G A B C D E","F 利底亚 Lydian|C 大调音阶|A 自然小调");
        Scale("G A B C D E F","G 混合利底亚 Mixolydian|C 大调音阶|A 自然小调");
        Scale("A B C D E F G","A 爱奥利亚 Aeolian|C 大调音阶|A 自然小调");
        Scale("B C D E F G A","B 洛克里亚 Locrian|C 大调音阶|A 自然小调");
        Scale("C D Eb F G A B","C 旋律小调");
        Scale("D Eb F G A B C","D Dorian b2|C 旋律小调");
        Scale("Eb F G A B C D","Eb Lydian augmented|C 旋律小调");
        Scale("F G A B C D Eb","F Lydian dominant（利底亚属）|C 旋律小调");
        Scale("G A B C D Eb F","G Mixolydian b6|C 旋律小调");
        Scale("A B C D Eb F G","A Locrian ♮2|C 旋律小调");
        Scale("B C D Eb F G A","B Alt 变化音阶|C 旋律小调");
        Scale("C Db Eb E F# Ab Bb","C Alt 变化音阶|C# 旋律小调");
        Scale("C Eb F F# G Bb","C 小调布鲁斯音阶|Eb 大调布鲁斯音阶");
        Scale("C D Eb E G A","C 大调布鲁斯音阶|A 小调布鲁斯音阶");
        Scale("C D E G A","C 大调五声音阶|A 小调五声音阶");
        Scale("A C D E G","A 小调五声音阶|C 大调五声音阶");
        Scale("C D E F# G# A#","C 全音音阶");
        Scale("C Db Eb E F# G A Bb","C 减音阶（半-全）"); Scale("C D Eb F Gb Ab A B","C 减音阶（全-半）");
        Scale("C D Eb F G Ab A B",""); Scale("C C# D D# E F F# G G# A A# B","C 半音阶");
        Scale("G Ab B C D Eb F","G 弗里吉亚属 Phrygian dominant|C 和声小调");
        Scale("C D E F G Ab B","C 和声大调"); Scale("C D E F G A Bb B","C Bebop dominant");
        Scale("C D E F G Ab A B","C Bebop major"); Scale("C E G",""); Scale("C E G A","");
        var sc=Rec("C D E F G A B");
        Check("音阶进入候选",string.Join("|",sc.Candidates.Where(sc.Scales.Contains))==major);
        PedalTests();
        StaffTests();
    }

    static void PedalTests()
    {
        var p = new Pedal();
        Action<int,int,int> send = (s,n,v)=>p.Apply(s|(n<<8)|(v<<16));
        Action<int> pedal = v=>send(176,64,v);
        Action<int> on = n=>send(144,n,100), off = n=>send(128,n,0);
        Action<int> triad = n=>{ foreach (int key in new[]{n,n+4,n+7}) on(key); foreach (int key in new[]{n,n+4,n+7}) off(key); };
        Func<string> chord = ()=>Core.Recognize(p.Active).Name;
        pedal(63); Check("CC64 63",!p.On);
        pedal(64); Check("CC64 64",p.On);
        triad(60); Check("松键延音",chord()=="C" && p.Held.Count==0 && p.Sustained.SetEquals(new[]{60,64,67}));
        on(60); Check("重新按键",p.Held.Contains(60) && !p.Sustained.Contains(60));
        pedal(0); Check("抬踏板",!p.On && p.Sustained.Count==0 && chord()=="C");
        pedal(127); triad(60); on(62); off(62);
        Check("延音叠加",p.Sustained.Contains(62) && chord()=="Cadd9");
        send(176,123,0); Check("CC123",!p.Active.Any() && chord()=="");
        pedal(127); triad(60); string c=chord(); pedal(0); string empty=chord();
        pedal(127); triad(65); string f=chord(); pedal(0);
        Check("C 空 F 空",c=="C" && empty=="" && f=="F" && chord()=="");
        pedal(127); on(60); on(64); on(67); off(60); off(64); pedal(0);
        Check("保留 G",p.Held.SetEquals(new[]{67}) && p.Sustained.Count==0 && chord()=="G");
        send(176,120,0); Check("CC120",!p.Active.Any());
    }

    static void StaffTests()
    {
        var c=new Position(60,"C");
        Check("C4",c.Treble && c.Step==-2 && c.Ledgers.SequenceEqual(new[]{-2}));
        var g=new Position(67,"G"); Check("G4",g.Treble && g.Step==2);
        var b=new Position(58,"Bb"); Check("Bb3",!b.Treble && b.Acc==-1 && b.Step==9);
        var cb=new Position(71,"Cb"); Check("Cb5",cb.Treble && cb.Acc==-1 && cb.Octave==5 && cb.Step==5);
        var cs=new Position(73,"C#"); Check("C#5",cs.Treble && cs.Acc==1 && cs.Step==5);
        var es=new Position(53,"E#"); Check("E#3",!es.Treble && es.Acc==1 && es.Step==5);
        Check("谱表分界",!new Position(59,"B").Treble && c.Treble);
        Check("C2",new Position(36,"C").Ledgers.Count==2); Check("C6",new Position(84,"C").Ledgers.Count==2);
        Check("Dbb4",new Position(60,"Dbb").Acc==-2); Check("B##4",new Position(73,"B##").Acc==2);
        Func<string,Position[]> positions = s=>Rec(s).Positions.ToArray();
        Check("CEGA 偏移",Position.Offsets(positions("C4 E4 G4 A4")).SequenceEqual(new[]{0,0,0,12}));
        Check("CD 偏移",Position.Offsets(positions("C4 D4")).SequenceEqual(new[]{0,12}));
        Check("CDE 偏移",Position.Offsets(positions("C4 D4 E4")).SequenceEqual(new[]{0,12,0}));
        Check("符干向上",!Position.Down(positions("C4 E4 G4")));
        Check("符干向下",Position.Down(positions("C3 E3 G3 A3")));
    }

    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam);

    static void Verify(string folder)
    {
        var view = new View();
        var state = view.State;
        Action<string> snap = name=>view.Capture(Path.Combine(folder,name+".png"),1);
        Action<string> button = id=>view.Get<Button>(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Action<string> toggle = id=>{
            var cb = view.Get<CheckBox>(id);
            cb.IsChecked = !cb.IsChecked;
            cb.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
        };
        snap("empty");
        Check("空态及默认值",view.Height==604 && state.Current.Name=="" && !state.No5 && !state.Multi);
        var origin = view.Keys.TranslatePoint(new Point(),view.Root);
        Check("琴键尺寸",view.Keys.ActualWidth==1144 && view.Keys.ActualHeight==146 && Piano.Blacks.Length==36);
        for (int i=0;i<52;i++)
        {
            view.Keys.ClickAt(new Point(i*22+11,130),false);
            Check("白键 "+i,state.Mouse.SetEquals(new[]{Piano.Whites[i]}));
        }
        foreach(int m in Piano.Blacks)
        {
            view.Keys.ClickAt(new Point((Array.IndexOf(Piano.Whites,m-1)+1)*22,24),false);
            Check("黑键 "+m,state.Mouse.SetEquals(new[]{m}));
        }
        view.Keys.ClickAt(new Point(363,125),false);
        view.Keys.ClickAt(new Point(407,125),true);
        toggle("Multi"); view.Keys.ClickAt(new Point(451,125),false);
        Check("修饰键与多选",state.Current.Name=="C");
        view.Keys.ClickAt(new Point(451,125),false);
        view.Keys.ClickAt(new Point(495,125),false);
        toggle("No5"); Check("显示 no5",state.Current.Name=="Cmaj7(no5)");
        snap("no5"); toggle("No5"); toggle("Multi"); button("Clear");
        Check("清空",state.Current.Notes.Length==0);
        string[] demos={"C","C6","Cmaj7","C9","C11","C13","C7#9","C7b9b13","Cmaj9#11","Cm7b5","C/E","Cmaj7","C"};
        foreach (var name in demos)
        {
            button("Demo"); Check("演示 "+name,state.Current.Name==name);
            if (name=="C7b9b13" || name=="C13") snap(name);
        }
        Check("琴键位置固定",origin==view.Keys.TranslatePoint(new Point(),view.Root));
        button("Clear");
        var options = new HwndSourceParameters("Chord Namer tests") { ParentWindow=new IntPtr(-3),WindowStyle=0 };
        using (var source=new HwndSource(options))
        using (var midi=new Midi(source,state,view.Render,view.Status))
        {
            view.Input = midi;
            IntPtr a=new IntPtr(123), b=new IntPtr(456);
            midi.Handles.AddRange(new[]{a,b});
            try
            {
                view.Status(new[]{"模拟输入 A","模拟输入 B"},"");
                Action<IntPtr,int,int,int> send=(h,s,n,v)=>SendMessage(source.Handle,Midi.DataMessage,h,new IntPtr(s|(n<<8)|(v<<16)));
                foreach(int n in new[]{48,52,55,57}) send(a,144,n,100);
                Check("WinMM 消息窗口 C6",state.Current.Name=="C6" && view.Height==572);
                snap("C6-simulated");
                send(a,176,64,127);
                foreach(int n in new[]{48,52,55,57}) send(a,144,n,0);
                Check("Note On 零力度与延音",state.Current.Name=="C6");
                send(a,176,64,0); Check("踏板释放",state.Current.Name=="");
                send(a,144,60,80); send(b,144,60,80); send(a,128,60,0);
                Check("多设备同音",state.Current.Name=="C");
                view.Get<ComboBox>("Devices").SelectedIndex=1;
                send(b,144,62,90); Check("选择端口",state.Current.Name=="");
                send(a,145,64,90); send(a,144,64,90); send(a,129,64,0);
                Check("多通道同音",state.Current.Name=="E");
                button("Clear"); Check("清除 MIDI",state.Current.Name=="");
                view.Status(new string[0],View.NoDevice);
            }
            finally { midi.Handles.Clear(); }
        }
        state.Set(Core.Parse("C D E F G A B")); view.Render(); snap("scale");
        Check("音阶显示",view.Get<WrapPanel>("Aliases").Children.Count>=3);
        state.Set(new[]{21,108}); view.Render(); snap("range");
        Check("全键域",state.Current.Positions.Last().Label=="C8");
    }

    public static int Run(string report,string folder)
    {
        Regression();
        int count=lines.Count;
        if (count!=157) throw new InvalidOperationException("回归数量 "+count);
        string summary="原版回归 "+(count-failed)+"/"+count;
        int before=failed;
        if (folder!=null)
        {
            Verify(folder);
            int n=lines.Count-count;
            summary+="\r\nWindows 交互与消息测试 "+(n-failed+before)+"/"+n;
        }
        if (report!=null) File.WriteAllLines(report,new[]{summary}.Concat(lines));
        Console.WriteLine(summary);
        return failed==0 ? 0 : 1;
    }
}
