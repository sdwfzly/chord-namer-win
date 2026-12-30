using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Input;

abstract class Graphic : FrameworkElement
{
    protected Result result = new Result { Notes = new int[0] };
    public void Show(Result next) { result = next; InvalidateVisual(); }
    static readonly Dictionary<string,Brush> colors = new Dictionary<string,Brush>();
    public static Brush Paint(string hex)
    {
        Brush brush;
        if (!colors.TryGetValue(hex,out brush))
        {
            brush = (Brush)new BrushConverter().ConvertFromString("#"+hex);
            brush.Freeze();
            colors[hex] = brush;
        }
        return brush;
    }
    protected FormattedText Text(string text, double size, FontWeight weight, Brush brush)
    {
        var type = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal,weight,FontStretches.Normal);
        return new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,type,size,brush,
                                 VisualTreeHelper.GetDpi(this).PixelsPerDip);
    }
}

sealed class Heading : Graphic
{
    protected override void OnRender(DrawingContext dc)
    {
        if (result.Name.Length == 0) return;
        var parts = result.Kind == "chord" ? Core.Split(result.Name) : new List<Part>{new Part("plain",result.Name)};
        double size = 108;
        while (size > 32 && Text(result.Name,size,FontWeights.Black,Brushes.Black).Width > ActualWidth) size -= 2;
        var words = parts.Select(p => p.Role == "tensions"
            ? Text(p.Text,size*.6,FontWeights.Bold,Brushes.Black)
            : Text(p.Text,size,FontWeights.Black,Brushes.Black)).ToArray();
        double width = words.Sum(w => w.Width);
        double scale = Math.Min(1,ActualWidth / width);
        double horizontal = Math.Min(1.10,ActualWidth / width);
        dc.PushTransform(new TranslateTransform((ActualWidth-width*horizontal)/2,ActualHeight/2));
        dc.PushTransform(new ScaleTransform(horizontal,scale));
        double x = 0;
        for (int i=0; i<words.Length; i++)
        {
            double baseline = size * (parts[i].Role == "tensions" ? .12 : .38);
            dc.DrawText(words[i], new Point(x,baseline-words[i].Baseline));
            x += words[i].Width;
        }
        dc.Pop(); dc.Pop();
    }
}

sealed class Piano : Graphic
{
    public Action<int,bool> Tap;
    public static readonly int[] Whites = Enumerable.Range(21,88).Where(m => Core.Note(m).Length == 1).ToArray();
    public static readonly int[] Blacks = Enumerable.Range(21,88).Except(Whites).ToArray();

    Rect Black(int m)
    {
        double w = ActualWidth/52, boundary = Array.IndexOf(Whites,m-1)+1;
        return new Rect((boundary-.31)*w,0,.62*w,.61*ActualHeight);
    }
    public void ClickAt(Point point, bool modifier)
    {
        foreach (int m in Blacks)
            if (Black(m).Contains(point)) { Tap(m,modifier); return; }
        int i = (int)(point.X * 52 / ActualWidth);
        if (i>=0 && i<52) Tap(Whites[i],modifier);
    }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ClickAt(e.GetPosition(this),(Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) != 0);
        e.Handled = true;
    }
    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth/52, h = ActualHeight;
        double size = Math.Min(10.5,Math.Max(6.5,w*.42));
        var line = new Pen(Paint("B9B9B9"),1);
        for (int i=0;i<52;i++)
        {
            int m = Whites[i];
            bool down = result.Notes.Contains(m);
            double x = i*w;
            Brush fill = down ? Paint("A9C7F5") : Brushes.White;
            dc.DrawRoundedRectangle(fill,line,new Rect(x,0,w,h),4,4);
            dc.DrawRectangle(fill,null,new Rect(x,0,w,6));
            dc.DrawLine(line,new Point(x,0),new Point(x,6));
            string label = Core.Note(m) + (m%12 == 0 ? (m/12-1).ToString() : "");
            var text = Text(label,size,FontWeights.SemiBold,Paint(down ? "0B2A5B" : "444444"));
            dc.DrawText(text,new Point(x+(w-text.Width)/2,h-Math.Max(8,size*.85)-text.Height/2));
        }
        dc.DrawLine(line,new Point(0,0),new Point(ActualWidth,0));
        dc.DrawLine(line,new Point(ActualWidth,0),new Point(ActualWidth,6));
        foreach (int m in Blacks)
            dc.DrawRoundedRectangle(Paint(result.Notes.Contains(m) ? "4A86E8" : "222222"),
                                    new Pen(Brushes.Black,.8),Black(m),2.2,2.2);
    }
}

// The coordinates use the same 300 x 212 design space and 10-unit line spacing as staff.html.
sealed class Staff : Graphic
{
    static readonly Geometry[] symbols = View.ResourceText("symbols.txt").Trim().Split('\n').Select(s => {
        Geometry g = Geometry.Parse("F1 "+s.Trim());
        g.Freeze(); return g;
    }).ToArray();
    static readonly Geometry brace = Geometry.Parse("M26,49 C4,73 34,103 14,117 C34,131 4,160 26,185 L27,184 C8,160 39,132 16,117 C39,102 8,73 27,50 Z");
    static readonly Pen thin = new Pen(Brushes.Black,1);

    static void Symbol(DrawingContext dc, int id, double x, double y, Brush brush)
    {
        dc.PushTransform(new MatrixTransform(.04,0,0,-.04,x,y));
        dc.DrawGeometry(brush,null,symbols[id]);
        dc.Pop();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double top = 0, bottom = 212;
        foreach (var p in result.Positions)
        {
            top = Math.Min(top,90 - p.Step*5 - 18);
            bottom = Math.Max(bottom,184 - p.Step*5 + 16);
        }
        double scale = Math.Min(ActualWidth/300,ActualHeight/(bottom-top));
        dc.PushTransform(new MatrixTransform(scale,0,0,scale,(ActualWidth-300*scale)/2,
                                            (ActualHeight-(bottom-top)*scale)/2-top*scale));
        dc.DrawGeometry(Brushes.Black,null,brace);
        foreach (int x in new[]{28,290}) dc.DrawLine(thin,new Point(x,49),new Point(x,185));
        foreach (bool treble in new[]{true,false})
        {
            int y = treble ? 90 : 184;
            for (int i=0;i<5;i++) dc.DrawLine(thin,new Point(28,y-10*i),new Point(290,y-10*i));
            Symbol(dc,treble ? 0 : 1,32,treble ? 80 : 154,Brushes.Black);
            var notes = result.Positions.Where(p=>p.Treble == treble).OrderBy(p=>p.Step).ToArray();
            if (notes.Length != 0) DrawNotes(dc,notes,y);
        }
        dc.Pop();
    }

    void DrawNotes(DrawingContext dc, Position[] notes, double y)
    {
        bool down = Position.Down(notes);
        int[] offsets = Position.Offsets(notes);
        // With a downward stem the top note is on its right (VexFlow's autoStem).
        if (down)
        {
            Array.Clear(offsets,0,offsets.Length);
            for (int i=notes.Length-2;i>=0;i--)
                if (notes[i+1].Step - notes[i].Step <= 1 && offsets[i+1] == 0) offsets[i] = -12;
        }
        else for (int i=1;i<notes.Length;i++)
            if (notes[i].Step == notes[i-1].Step && offsets[i-1] == 0) offsets[i] = 12;
        double stem = down ? 148.5 : 156.5;
        double anchor = down ? stem-.55 : stem-11.25;
        double low = y-notes.First().Step*5, high = y-notes.Last().Step*5;
        foreach (int step in notes.SelectMany(n=>n.Ledgers).Distinct())
            dc.DrawLine(new Pen(Brushes.Black,1.3),new Point(anchor+offsets.Min()-4,y-step*5),
                        new Point(anchor+offsets.Max()+16,y-step*5));
        dc.DrawLine(new Pen(Brushes.Black,1.35),new Point(stem,down ? high+1 : low-1),
                    new Point(stem,down ? Math.Max(low+35,y-20) : Math.Min(high-35,y-20)));
        var columns = new List<int>();
        for (int i=notes.Length-1;i>=0;--i)
        {
            Position p = notes[i];
            double line = y-p.Step*5;
            if (p.Acc != 0)
            {
                int col = columns.FindIndex(step=>step-p.Step>=6);
                if (col == -1) { col=columns.Count; columns.Add(p.Step); } else columns[col]=p.Step;
                int sign = p.Acc == -1 ? 3 : p.Acc == 1 ? 4 : p.Acc == 2 ? 5 : 6;
                Symbol(dc,sign,anchor+offsets.Min()-15-13*col,line,Brushes.Black);
            }
            Symbol(dc,2,anchor+offsets[i],line,p.Midi==result.Notes[0] ? Paint("3F7FE8") : Brushes.Black);
        }
    }
}
