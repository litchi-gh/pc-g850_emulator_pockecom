// SPDX-License-Identifier: GPL-2.0-or-later
// Made after PockeCom_PC-E500/Emulator/tests/entry_bench/Program.cs (2026-12-02), for the PC-G850 series.
//
// Assembles every program in programs/ with g850asm, as it is and with things around it (random
// bytes, text, zeros, another program before or after it, another origin), runs EntryFinder on each
// BIN and compares the guess with the program's PnnENTRY label and with the last accepted run
// (baseline.csv). Exit code 1 when a case right in the baseline is now wrong, 2 when g850asm is missing.
// programs/ のプログラムを g850asm でアセンブルし（そのまま、前後に乱数・文字列・0・別のプログラムを置いたもの、
// 別の番地に置いたもの）、CALL する番地を推定して、ラベル PnnENTRY と前回の基準（baseline.csv）と比べる。
// 基準で当たっていたものが外れたら終了コード 1、g850asm がなければ 2。
//
//   dotnet run --project tests/entry_bench -c Release [-- --update-baseline] [--asm path/to/g850asm] [--all]
using System.Diagnostics;
using System.Globalization;
using System.Text;
using PokeCom;

static class Bench
{
    sealed record Case(string Name,string Group,string Program,string Source,int Entry,string? Also=null,int AlsoEntry=-1);
    sealed record Result(Case Case,int[] Top,int Rank,string Confidence,long Ms);

    static int Main(string[] args) {
        Console.OutputEncoding=Encoding.UTF8;
        string here=FindHere();
        string programs=Path.Combine(here,"programs");
        string? asm=Value(args,"--asm")??Environment.GetEnvironmentVariable("G850ASM")??FindAssembler(here);
        if(asm is null || !File.Exists(asm)) {
            Console.WriteLine("g850asm が見つかりません。--asm か環境変数 G850ASM で指定してください。");
            return 2;
        }
        bool update=args.Contains("--update-baseline"),all=args.Contains("--all");
        string work=Path.Combine(Path.GetTempPath(),"g850-entry-bench-"+Environment.ProcessId);
        Directory.CreateDirectory(work);
        try {
            var names=Directory.GetFiles(programs,"p*.asm").Select(Path.GetFileName).OrderBy(x=>x,StringComparer.Ordinal).ToList();
            var cases=Cases(names!);
            var clock=Stopwatch.StartNew();
            var results=new List<Result>();
            foreach(var c in cases)results.Add(Run(asm,programs,work,c));
            clock.Stop();

            Console.WriteLine($"{"組",-6} {"件数",5} {"1番目",16} {"3つ以内",16} {"確かさ「高」の当たり",16}");
            foreach(var g in results.GroupBy(r=>r.Case.Group)) {
                int n=g.Count(),one=g.Count(r=>r.Rank==0),three=g.Count(r=>r.Rank>=0);
                int high=g.Count(r=>r.Confidence=="High"),highRight=g.Count(r=>r.Confidence=="High" && r.Rank==0);
                Console.WriteLine($"{g.Key,-6} {n,5} {Pct(one,n),16} {Pct(three,n),16} {Pct(highRight,high),16}");
            }
            Console.WriteLine($"（{results.Count} 件、{clock.Elapsed.TotalSeconds:F1} 秒。推定にかかった時間の最大 {results.Max(r=>r.Ms)} ms）");
            foreach(var r in results.Where(r=>r.Rank!=0 && (all || r.Case.Group=="plain")))
                Console.WriteLine($"  外れ {r.Case.Name}: 推定 {Hex(r.Top)}（{r.Confidence}）、正解 {r.Case.Entry:X4}{(r.Rank>0?$"、{r.Rank+1}番目に正解":"")}");

            string basePath=Path.Combine(here,"baseline.csv");
            int worse=0;
            if(File.Exists(basePath)) {
                var before=File.ReadAllLines(basePath).Skip(1).Select(l=>l.Split(',')).Where(p=>p.Length>=3).ToDictionary(p=>p[0],p=>int.Parse(p[2],CultureInfo.InvariantCulture));
                var lines=new List<string>();int better=0;
                foreach(var r in results) {
                    if(!before.TryGetValue(r.Case.Name,out int was))continue;
                    if(Better(r.Rank,was)){better++;if(all || r.Case.Group=="plain")lines.Add($"  良くなった {r.Case.Name}: {Rank(was)} → {Rank(r.Rank)}");}
                    else if(Better(was,r.Rank)){worse++;lines.Add($"  悪くなった {r.Case.Name}: {Rank(was)} → {Rank(r.Rank)}（推定 {Hex(r.Top)}、正解 {r.Case.Entry:X4}）");}
                }
                Console.WriteLine($"基準（baseline.csv）と比べて：良くなった {better} 件、悪くなった {worse} 件");
                foreach(var l in lines)Console.WriteLine(l);
            }
            else Console.WriteLine("基準（baseline.csv）はまだありません。--update-baseline で今の結果を基準にします。");
            if(update){File.WriteAllText(basePath,Csv(results));Console.WriteLine("今の結果を基準にしました: "+basePath);return 0;}
            return worse>0?1:0;
        } finally {try{Directory.Delete(work,true);}catch(IOException){}}
    }

    // Each program as it is, and with things around it. The random bytes come from the program's
    // name, so a run gives the same cases each time.
    // プログラムごとに、そのままのものと、前後に何かを置いたもの。乱数はプログラムの名前から作るので、毎回同じになる。
    static List<Case> Cases(List<string> names) {
        var list=new List<Case>();
        for(int i=0;i<names.Count;i++) {
            string name=names[i],stem=Path.GetFileNameWithoutExtension(name);
            string other=names[(i+7)%names.Count];
            var random=new Random(stem.Aggregate(17,(h,c)=>h*31+c));
            string Bytes(int count,Func<int> next)=>count==0?"":"        DB      "+string.Join(",",Enumerable.Range(0,count).Select(_=>next().ToString(CultureInfo.InvariantCulture)))+"\n";
            string junk(int count)=>Bytes(count,()=>random.Next(256));
            string text(int count)=>Bytes(count,()=>"ABCDEFGHIJKLMNOPQRSTUVWXYZ 0123456789.,:"[random.Next(40)]);
            string zeros(int count)=>Bytes(count,()=>0);
            string Include(string file)=>$"        INCLUDE \"{file}\"\n";
            void Add(string variant,string group,string before,string after,int origin=0x100)=>list.Add(new($"{stem}/{variant}",group,name,
                "        INCLUDE \"rom.inc\"\n"+$"        ORG     {origin:X4}H\n"+before+Include(name)+after,0));
            Add("plain","plain","","");
            Add("junk-before","synth",junk(random.Next(1,48)),"");
            Add("text-before","synth",text(random.Next(4,40)),"");
            Add("zeros-before","synth",zeros(random.Next(1,32)),"");
            Add("junk-after","synth","",junk(random.Next(1,64)));
            Add("text-around","synth",text(random.Next(2,24)),text(random.Next(2,24)));
            Add("other-after","synth","",Include(other));
            Add("origin","synth","","",0x100+random.Next(0x60)*0x100);
            // Another program in front: two programs that both run, so either entry is right.
            // 前に別のプログラム：どちらも動くので、どちらの入口も正解とする。
            Add("other-before","mix",Include(other),"");
            list[^1]=list[^1] with{Also=other};
        }
        return list;
    }

    // What g850asm made is kept in the temporary folder under a hash of the sources, so a second run
    // assembles only what changed. g850asm の出力は、ソースのハッシュの名前で一時フォルダに残す（2 回目からは変わった所だけ）。
    static readonly string Cache=Path.Combine(Path.GetTempPath(),"g850-entry-bench-cache");
    static Result Run(string asm,string programs,string work,Case c) {
        string inputs=c.Source+string.Concat(Directory.GetFiles(programs).OrderBy(f=>f,StringComparer.Ordinal).Where(f=>c.Source.Contains(Path.GetFileName(f),StringComparison.Ordinal)).Select(File.ReadAllText));
        string key=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(inputs)))[..20];
        Directory.CreateDirectory(Cache);
        string bin=Path.Combine(Cache,key+".bin"),sym=Path.Combine(Cache,key+".sym");
        if(!File.Exists(bin) || !File.Exists(sym)) {
            string source=Path.Combine(work,"case.asm");
            File.WriteAllText(source,c.Source);
            var start=new ProcessStartInfo(asm){RedirectStandardOutput=true,RedirectStandardError=true,UseShellExecute=false};
            foreach(string a in new[]{source,"-I",programs,"-o",bin,"-s",sym})start.ArgumentList.Add(a);
            using var p=Process.Start(start)!;
            string output=p.StandardOutput.ReadToEnd()+p.StandardError.ReadToEnd();p.WaitForExit();
            if(p.ExitCode!=0){File.Delete(bin);File.Delete(sym);throw new InvalidOperationException(c.Name+": g850asm failed\n"+output);}
        }
        var symbols=File.ReadAllLines(sym).Select(l=>l.Split(" EQU ")).Where(p=>p.Length==2).ToDictionary(p=>p[0].Trim(),p=>Convert.ToInt32(p[1].Trim().TrimStart('$'),16));
        static string Label(string program)=>Path.GetFileNameWithoutExtension(program)[..3].ToUpperInvariant()+"ENTRY";
        int entry=symbols[Label(c.Program)],also=c.Also is null?-1:symbols[Label(c.Also)];
        // The origin is the ORG of the wrapper: the BIN starts there.
        int origin=Convert.ToInt32(c.Source.Split('\n')[1].Trim()["ORG".Length..].Trim().TrimEnd('H'),16);
        byte[] body=File.ReadAllBytes(bin);
        var clock=Stopwatch.StartNew();
        var guess=EntryFinder.Find(body,origin);
        clock.Stop();
        int rank=-1;
        for(int i=0;i<guess.Addresses.Count;i++)if(guess.Addresses[i]==entry || guess.Addresses[i]==also){rank=i;break;}
        return new(c with{Entry=entry,AlsoEntry=also},guess.Addresses.ToArray(),rank,guess.Confidence.ToString(),clock.ElapsedMilliseconds);
    }

    static string FindHere() {
        for(var d=new DirectoryInfo(AppContext.BaseDirectory);d is not null;d=d.Parent)
            if(File.Exists(Path.Combine(d.FullName,"EntryBench.csproj")))return d.FullName;
        for(var d=new DirectoryInfo(Directory.GetCurrentDirectory());d is not null;d=d.Parent) {
            string p=Path.Combine(d.FullName,"tests","entry_bench");
            if(File.Exists(Path.Combine(p,"EntryBench.csproj")))return p;
        }
        throw new DirectoryNotFoundException("tests/entry_bench");
    }
    // pc-g850_tools beside the emulator (PockeCom_PC-G850/pc-g850_tools), else g850asm on the PATH.
    static string? FindAssembler(string here) {
        for(var d=new DirectoryInfo(here);d is not null;d=d.Parent) {
            string p=Path.Combine(d.FullName,"pc-g850_tools","Assembler","app",OperatingSystem.IsWindows()?"g850asm.exe":"g850asm");
            if(File.Exists(p))return p;
        }
        foreach(string dir in (Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator)) {
            string p=Path.Combine(dir,OperatingSystem.IsWindows()?"g850asm.exe":"g850asm");
            if(File.Exists(p))return p;
        }
        return null;
    }
    static string? Value(string[] args,string name){int i=Array.IndexOf(args,name);return i>=0 && i+1<args.Length?args[i+1]:null;}
    static string Pct(int a,int n)=>n==0?"-":$"{a}/{n} ({100.0*a/n:F1}%)";
    static string Hex(int[] a)=>a.Length==0?"なし":string.Join(" ",a.Select(x=>x.ToString("X4")));
    static string Rank(int r)=>r<0?"3つ以内になし":$"{r+1}番目";
    static bool Better(int a,int b)=>a>=0 && (b<0 || a<b);
    static string Csv(List<Result> list) {
        var sb=new StringBuilder("case,group,rank,top,confidence,entry\n");
        foreach(var r in list)sb.Append($"{r.Case.Name},{r.Case.Group},{r.Rank},{Hex(r.Top)},{r.Confidence},{r.Case.Entry:X4}\n");
        return sb.ToString();
    }
}
