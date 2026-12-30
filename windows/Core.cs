using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;

// Templates, scoring constants in each template and the alias order come from ChordCore.swift.
sealed class Chord
{
    public readonly string Quality;
    public readonly int[] Intervals, Essential;
    public readonly string[] Aliases;
    public readonly double Score;
    public readonly int Fifth;
    public readonly bool Alt;
    readonly Dictionary<int,double> omit;

    public Chord(string quality, int[] intervals, double score, int[] essential,
                 string[] aliases, Dictionary<int,double> costs)
    {
        Quality = quality; Intervals = intervals; Score = score;
        Essential = essential; Aliases = aliases; omit = costs;
        Fifth = intervals.Contains(7) ? 7 : intervals.Contains(8) ? 8 : intervals.Contains(6) ? 6 : -1;
        Alt = intervals.Contains(4) && intervals.Contains(10) &&
              (new[]{1,3,6,8}.Count(intervals.Contains) >= 2 ||
              (intervals.Contains(3) && !intervals.Contains(2)));
    }

    public double Cost(int iv)
    {
        double cost;
        if (omit.TryGetValue(iv, out cost)) return cost;
        if (iv == 0) return double.PositiveInfinity;
        if (Essential.Contains(iv)) return 9;
        if (iv == Fifth) return Intervals.Length >= 4 ? 1.5 : 3;
        return iv == 10 || iv == 11 ? 5 : 3.5;
    }
}

sealed class Scale
{
    public readonly string Id, Name, Family;
    public readonly int[] Intervals;
    public Scale(string id, string name, string family, int[] iv)
    { Id = id; Name = name; Family = family; Intervals = iv; }
}

sealed class Result
{
    public int[] Notes;
    public string Name = "", Detail = "", Kind = "empty";
    public List<string> Candidates = new List<string>(), Scales = new List<string>();
    public List<Position> Positions = new List<Position>();
}

sealed class Position
{
    public int Midi, Step, Acc, Octave;
    public string Name;
    public bool Treble { get { return Midi >= 60; } }
    public string Label { get { return Name + Octave; } }
    public List<int> Ledgers = new List<int>();

    public Position(int midi, string name)
    {
        Midi = midi;
        Name = name;
        Acc = name.Count(c => c == '#') - name.Count(c => c == 'b');
        Octave = (int)Math.Floor((midi - Acc) / 12.0) - 1;
        Step = Octave * 7 + Core.Letters.IndexOf(name[0]) - (Treble ? 30 : 18);
        for (int i = -2; i >= Step; i -= 2) Ledgers.Add(i);
        for (int i = 10; i <= Step; i += 2) Ledgers.Add(i);
    }

    public static bool Down(Position[] notes)
    {
        if (notes.Length == 0) return false;
        int balance = notes.Min(p => p.Step) + notes.Max(p => p.Step) - 8;
        return balance == 0 ? notes.Sum(p => p.Step - 4) > 0 : balance > 0;
    }

    // Input is one clef, sorted bottom to top.
    public static int[] Offsets(Position[] notes)
    {
        int shift = Down(notes) ? -12 : 12;
        int[] result = new int[notes.Length];
        for (int i = 1; i < notes.Length; ++i)
            if (notes[i].Step - notes[i-1].Step == 1 && result[i-1] == 0) result[i] = shift;
        return result;
    }
}

sealed class Part
{
    public string Role, Text;
    public Part(string role, string text) { Role = role; Text = text; }
}

static class Core
{
    public const string Letters = "CDEFGAB";
    static readonly int[] Naturals = {0,2,4,5,7,9,11};
    static readonly string[] Auto = "C C# D Eb E F F# G Ab A Bb B".Split();
    static readonly string[] Sharp = "C C# D D# E F F# G G# A A# B".Split();
    static readonly string[] Flat = "C Db D Eb E F Gb G Ab A Bb B".Split();
    static readonly string[] Intervals = "纯一度 小二度 大二度 小三度 大三度 纯四度 三全音 纯五度 小六度 大六度 小七度 大七度".Split();
    static readonly int[] Degrees = {0,1,1,2,2,3,4,4,4,5,6,6};
    static readonly string[] Inversions = {"", "第一转位","第二转位","第三转位","第四转位","第五转位"};

    public static string Note(int pc, string mode = "auto")
    {
        return (mode == "sharp" ? Sharp : mode == "flat" ? Flat : Auto)[pc % 12];
    }

    public static int[] Ascending(IEnumerable<int> values)
    {
        var result = new List<int>();
        foreach (int value in values)
        {
            int m = value;
            if (value <= 11)
            {
                m += 48;
                while (result.Count > 0 && m <= result.Last()) m += 12;
            }
            result.Add(m);
        }
        return result.ToArray();
    }

    public static int[] Parse(string input)
    {
        var values = new List<int>();
        foreach (string word in Regex.Split(input, @"[\s,，;]+"))
        {
            var m = Regex.Match(word, @"^([A-Ga-g])([#♯b♭]?)(-?\d+)?$");
            if (!m.Success) continue;
            int pc = Naturals[Letters.IndexOf(char.ToUpperInvariant(word[0]))];
            string a = m.Groups[2].Value;
            pc = (pc + (a == "" ? 0 : a == "b" || a == "♭" ? -1 : 1) + 12) % 12;
            int oct;
            if (m.Groups[3].Success)
            {
                if (!int.TryParse(m.Groups[3].Value, out oct) || oct < -1 || oct > 9) continue;
                pc += (oct + 1) * 12;
            }
            values.Add(pc);
        }
        return Ascending(values);
    }

    public static List<Part> Split(string name)
    {
        var match = Regex.Match(name, @"^([A-G][#b]*)(.*?)(/[A-G][#b]*)?$");
        if (!match.Success) return new List<Part>{new Part("plain",name)};
        var parts = new List<Part>{new Part("root",match.Groups[1].Value)};
        foreach (string bit in Regex.Split(match.Groups[2].Value, @"((?:[#b]\d+|\(no\d+\))+)"))
        {
            if (bit.Length == 0) continue;
            parts.Add(new Part(Regex.IsMatch(bit, @"^(?:[#b]\d|\(no\d)") ? "tensions" : "quality", bit));
        }
        if (match.Groups[3].Success) parts.Add(new Part("bass",match.Groups[3].Value));
        return parts;
    }

    sealed class MatchResult
    {
        public Chord T;
        public int Root;
        public string Name, RootName, Suffix, Slash;
        public double Score;
        public bool Missing;
    }

    static IEnumerable<MatchResult> Score(int[] pcs, int bass, bool no5, string mode)
    {
        foreach (int root in pcs)
        {
            bool[] present = new bool[12];
            foreach (int pc in pcs) present[(pc - root + 12) % 12] = true;
            string rn = Note(root,mode), slash = root == bass ? "" : "/" + Note(bass,mode);
            foreach (Chord t in Data.Chords)
            {
                int count = 0;
                double score = t.Score;
                foreach (int iv in t.Intervals)
                    if (present[iv]) count++; else score -= t.Cost(iv);
                if (count < 3) continue;
                score -= (pcs.Length - count) * 6 + (root == bass ? 0 : 4);
                string suffix = no5 && t.Intervals.Length >= 4 && t.Fifth >= 0 && !present[t.Fifth] ? "(no5)" : "";
                foreach (int iv in t.Essential)
                    if (!present[iv]) suffix += "(no" + (iv == 4 ? 3 : iv) + ")";
                yield return new MatchResult {
                    T=t, Root=root, RootName=rn, Suffix=suffix, Slash=slash,
                    Name=rn+t.Quality+suffix+slash, Score=Math.Round(score,2), Missing=count<t.Intervals.Length
                };
            }
        }
    }

    static List<string> Scales(int[] pcs, int bass, string mode)
    {
        var result = new List<string>();
        if (pcs.Length < 5) return result;
        var matches = (from t in Data.Scales where t.Intervals.Length == pcs.Length
                       from root in pcs where t.Intervals.All(iv => pcs.Contains((root+iv)%12))
                       let rank = Array.IndexOf(Data.Preference,t.Id)
                       select new {T=t, Root=root, Rank=rank<0 ? 999 : rank, Name=Note(root,mode)+" "+t.Name}).ToList();
        if (matches.Count == 0) return result;
        var primary = matches.FirstOrDefault(x => x.Root == bass) ??
                      matches.OrderBy(x => x.Rank).ThenBy(x => x.Root).First();
        result.Add(primary.Name);
        string family = primary.T.Family;
        if (family == "diatonic")
        {
            result.Add(Note(matches.First(x => x.T.Id == "ionian").Root,mode) + " 大调音阶");
            result.Add(Note(matches.First(x => x.T.Id == "aeolian").Root,mode) + " 自然小调");
        }
        else if (family == "melodic_minor" || family == "harmonic_minor")
        {
            if (primary.T.Id != family) result.Add(matches.First(x => x.T.Id == family).Name);
        }
        else if (family == "pentatonic" || family == "blues")
        {
            var other = matches.FirstOrDefault(x => x.T.Family == family && x.T.Id != primary.T.Id);
            if (other != null) result.Add(other.Name);
        }
        return result;
    }

    static string Spell(int pc, MatchResult best, string mode)
    {
        if (best == null) return Note(pc,mode);
        int iv = (pc - best.Root + 12) % 12;
        string q = best.T.Quality;
        if (best.T.Intervals.Contains(iv))
        {
            int degree = Degrees[iv];
            if (iv == 3 && q.Contains("#9")) degree = 1;
            if (iv == 6 && q.Contains("#11")) degree = 3;
            if (iv == 8 && q.Contains("b13")) degree = 5;
            if (iv == 9 && q.StartsWith("dim")) degree = 6;
            int letter = (Letters.IndexOf(best.RootName[0]) + degree) % 7;
            int diff = (pc - Naturals[letter] + 18) % 12 - 6;
            if (Math.Abs(diff) <= 1) return Letters[letter] + (diff == 1 ? "#" : diff == -1 ? "b" : "");
        }
        if (mode == "auto")
        {
            if (best.RootName.Contains("b")) mode = "flat";
            else if (best.RootName.Contains("#") || Regex.IsMatch(q,"#(5|9|11)")) mode = "sharp";
            else if (q != "m7b5" && Regex.IsMatch(q,"b(5|9|13)")) mode = "flat";
        }
        return Note(pc,mode);
    }

    public static Result Recognize(IEnumerable<int> midi, bool showNo5 = true, string mode = "auto")
    {
        var r = new Result { Notes = midi.OrderBy(m => m).ToArray() };
        if (r.Notes.Length == 0) return r;
        int[] pcs = r.Notes.Select(m => m%12).Distinct().OrderBy(p => p).ToArray();
        int bass = r.Notes[0]%12;
        string bn = Note(bass,mode);
        MatchResult best = null;
        if (pcs.Length == 1)
        {
            r.Kind = "single"; r.Name = bn; r.Detail = "单音 · 再按一个音开始识别";
        }
        else if (pcs.Length == 2)
        {
            int other = pcs.First(p => p != bass), iv = (other - bass + 12)%12;
            string on = Note(other,mode);
            r.Kind = "two"; r.Name = bn + (iv == 7 ? "5" : "–" + on);
            r.Detail = iv == 5 || iv == 7 ? "强力和弦（"+bn+" + "+on+"，"+Intervals[iv]+"）"
                                          : Intervals[iv]+" · 暂不判定和弦性质";
        }
        else
        {
            var matches = Score(pcs,bass,showNo5,mode).OrderByDescending(m => m.Score)
                .ThenBy(m => m.Root != bass).ThenBy(m => m.T.Intervals.Length)
                .ThenBy(m => m.Name,StringComparer.Ordinal).ToList();
            best = matches.FirstOrDefault();
            r.Scales = Scales(pcs,bass,mode);
            if (best == null) { r.Kind="unknown"; r.Name="?"; r.Detail="无法识别"; }
            else
            {
                r.Kind="chord"; r.Name=best.Name;
                int rel = (bass - best.Root + 12)%12;
                int index = Array.IndexOf(best.T.Intervals.OrderBy(i=>i).ToArray(), rel);
                if (index < 0) r.Detail = "斜线和弦（低音 "+Note(bass)+" 不是和弦音）";
                else if (index == 0) r.Detail = "原位（根音 "+best.RootName+"）";
                else r.Detail = (index < Inversions.Length ? Inversions[index] : "转位")+"（低音 "+bn+"）";
                var seen = new HashSet<string>{best.Name};
                Action<string> add = s => { if (seen.Add(s)) r.Candidates.Add(s); };
                foreach (string a in best.T.Aliases) add(best.RootName+a+best.Suffix+best.Slash);
                if (best.T.Alt) add(best.RootName+"7alt"+best.Slash);
                foreach (string s in r.Scales) add(s);
                foreach (var m in matches)
                {
                    if (r.Candidates.Count >= 8 || best.Score - m.Score > 4.5) break;
                    if (m.Root != best.Root && !m.Missing) add(m.Name);
                }
            }
        }
        foreach (int m in r.Notes) r.Positions.Add(new Position(m,Spell(m%12,best,mode)));
        return r;
    }
}
