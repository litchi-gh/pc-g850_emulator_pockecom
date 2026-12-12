// SPDX-License-Identifier: GPL-2.0-or-later
// Made after PockeCom_PC-E500/Emulator/src/shared/RamLayout.cs (2026-12-02, HEAD of release/0.3.0): the same
// regions and map, read from the pointers of the PC-G850 series instead of the PC-E500's.
namespace PokeCom;

/// <summary>メモリの区画の種類（色分けに使う）。</summary>
internal enum RegionKind {Header,Variables,Program,Text,Files,Free,Stack,Work,MachineCode}

/// <summary>メモリの区画1つ：先頭、終わり（含まない）、種類、名前。</summary>
internal sealed record Region(int Start,int End,RegionKind Kind,string Name)
{
    internal int Size=>End-Start;
}

// How the 32KB of RAM is laid out, read from the machine (pc-g850_tools docs/analysis/03_MEMORY.md §3.6,
// 10_WORK_AREA.md §10.1, 20_FILES.md §20.1-§20.3): from the bottom, the header (RST and the interrupt),
// the machine-code area up to [7FFEh], the files (a 25-byte header, then each file with a 34-byte header
// of its own), TEXT from [7973h] to [7975h], the BASIC program from [79E1h] to [79E3h], the free space,
// the variables from [79FCh] up to 76FFh, and the ROM's work area from 7700h (the variables A-Z at
// 7800h-78CFh, the stack from 7FFDh down, 178 bytes at most).
// 32KB の RAM の並びを本体から読む（解析資料 3 章、10 章、20 章）。下から、見出し（RST・割り込み）、[7FFEh] までの機械語の領域、
// ファイル（25 バイトの見出しと、34 バイトの見出しの付いたファイル）、[7973h]〜[7975h] の TEXT、[79E1h]〜[79E3h] の BASIC、空き、
// [79FCh]〜76FFh の変数、7700h からの ROM のワーク（7800h〜78CFh が変数 A〜Z、スタックは 7FFDh から下へ最大 178 バイト）。
// The PC-E200 series, G813 and G815 have the same pointers, with the variables up to 77FFh and the work area from 7800h
// (MachineCodeArea). PC-E200 系・G813・G815 もポインタは同じで、変数は 77FFh まで、ワークは 7800h から（MachineCodeArea）。
/// <summary>RAM の区画の並びを読む。</summary>
internal static partial class RamLayout
{
    const int UserEnd=0x7ffe,TextStart=0x7973,TextEnd=0x7975,BasicStart=0x79e1,BasicEnd=0x79e3,VariableBottom=0x79fc;
    static int Word(byte[] ram,int at)=>ram[at]|ram[at+1]<<8;
    /// <summary>内蔵 RAM（32KB）の並び（ポインタが読めないときは「不明」の1区画にする）。</summary>
    internal static List<Region> Read(Core core)=>Read(core.Dump(0,0x8000),core.Family==PocketLayout.Family.G850);
    /// <summary>RAM の写し（0000h〜7FFFh）から並びを読む。</summary>
    /// <param name="ram">32KB の RAM</param>
    /// <param name="g850">PC-G850 系か（ワークエリアの中の区分は、PC-G850 系で調べたものだけ描く）</param>
    internal static List<Region> Read(byte[] ram,bool g850) {
        int work=MachineCodeArea.VariableTop(g850);
        int user=Word(ram,UserEnd),text=Word(ram,TextStart),textEnd=Word(ram,TextEnd),basic=Word(ram,BasicStart),basicEnd=Word(ram,BasicEnd),variables=Word(ram,VariableBottom);
        var regions=new List<Region>{new(0,0x100,RegionKind.Header,L.T("見出し（RST・割り込み）","Header (RST, interrupt)"))};
        bool ordered=user>=0x100 && user<=text && text<=textEnd && textEnd<basic && basic<=basicEnd && basicEnd<variables && variables<=work;
        if(!ordered)regions.Add(new(0x100,work,RegionKind.Header,L.T("不明（ポインタが読めません）","Unknown (pointers unreadable)")));
        else {
            regions.Add(new(0x100,user,RegionKind.MachineCode,L.T("機械語の領域","Machine code")));
            Files(ram,user,text,regions);
            regions.Add(new(text,textEnd+1,RegionKind.Text,"TEXT"));
            if(basic>textEnd+1)regions.Add(new(textEnd+1,basic,RegionKind.Header,L.T("不明","Unknown")));
            regions.Add(new(basic,basicEnd+1,RegionKind.Program,L.T("BASIC のプログラム","BASIC program")));
            regions.Add(new(basicEnd+1,variables,RegionKind.Free,L.T("空き","Free")));
            regions.Add(new(variables,work,RegionKind.Variables,L.T("変数","Variables")));
        }
        if(g850) {
            regions.Add(new(work,0x7800,RegionKind.Work,L.T("ワーク","Work area")));
            regions.Add(new(0x7800,0x78d0,RegionKind.Variables,L.T("変数 A〜Z","Variables A-Z")));
            regions.Add(new(0x78d0,0x7f4c,RegionKind.Work,L.T("ワーク","Work area")));
            regions.Add(new(0x7f4c,0x7ffe,RegionKind.Stack,L.T("スタック","Stack")));
            regions.Add(new(0x7ffe,0x8000,RegionKind.Work,L.T("ワーク（FILETOP）","Work (FILETOP)")));
        }
        else regions.Add(new(work,0x8000,RegionKind.Work,L.T("ワーク・スタック","Work area and stack")));
        // Empty ones (the machine-code area before any is taken) are not drawn at all.
        return regions.Where(r=>r.Size>0).ToList();
    }
    // The files: the 25-byte header of the area (its length at +12h), then each file, its type at +00h
    // (FBh a program, FCh data), its name at +01h (8 and 3 letters), its whole length at +11h.
    // ファイルの領域：見出し（長さは +12h）、各ファイルの種類（+00h、FBh がプログラム、FCh がデータ）、名前（+01h、8 文字と 3 文字）、長さ（+11h）。
    static void Files(byte[] ram,int start,int end,List<Region> regions) {
        if(end<=start)return;
        int head=Word(ram,start+0x12);
        if(head!=0x19 || start+head>end){regions.Add(new(start,end,RegionKind.Files,L.T("ファイル","Files")));return;}
        regions.Add(new(start,start+head,RegionKind.Header,L.T("ファイルの見出し","Files header")));
        int at=start+head;
        for(int count=0;at<end && count<256;count++) {
            byte type=ram[at];int length=Word(ram,at+0x11);
            if(type is not (0xfb or 0xfc) || length<0x22 || at+length>end)break;
            string name=System.Text.Encoding.ASCII.GetString(ram,at+1,8).TrimEnd(),extension=System.Text.Encoding.ASCII.GetString(ram,at+9,3).TrimEnd();
            if(name.Any(c=>c<' ' || c>'~') || extension.Any(c=>c<' ' || c>'~'))break;
            regions.Add(new(at,at+length,RegionKind.Files,(extension.Length>0?name+"."+extension:name)+(type==0xfc?L.T("（データ）"," (data)"):"")));
            at+=length;
        }
        if(at<end)regions.Add(new(at,end,RegionKind.Files,L.T("ファイル","Files")));
    }
    // The monitor's USER moves the files, TEXT and the BASIC program up (or down) by the change, and
    // the free space shrinks (or grows): what the map will look like once the area ends at end.
    // モニタの USER は、ファイル・TEXT・BASIC を増えた分だけ上へ（減れば下へ）ずらし、空きが減る（増える）。
    /// <summary>機械語の領域を end の手前までにしたあとの並び。</summary>
    internal static List<Region> WithMachineCode(List<Region> regions,int end) {
        var ml=regions.FirstOrDefault(r=>r.Kind==RegionKind.MachineCode);
        int now=ml?.End??0x100,delta=end-now;
        var free=regions.FirstOrDefault(r=>r.Kind==RegionKind.Free);
        if(free is null || delta==0)return regions;
        var moved=new List<Region>();
        foreach(var r in regions) {
            if(r==ml)continue;
            if(r.Kind==RegionKind.Header && r.Start==0){moved.Add(r);if(end>0x100)moved.Add(new(0x100,end,RegionKind.MachineCode,L.T("機械語の領域","Machine code")));continue;}
            if(r==free){moved.Add(r with{Start=r.Start+delta});continue;}
            if(r.Start>=now && r.End<=free.Start){moved.Add(r with{Start=r.Start+delta,End=r.End+delta});continue;}
            moved.Add(r);
        }
        return moved.Where(r=>r.Size>0).ToList();
    }
    /// <summary>区画の種類の名前（凡例に使う）。</summary>
    internal static string KindName(RegionKind kind)=>kind switch{
        RegionKind.Program=>L.T("BASIC","BASIC"),RegionKind.Text=>"TEXT",RegionKind.Variables=>L.T("変数","Variables"),RegionKind.Files=>L.T("ファイル","Files"),
        RegionKind.Free=>L.T("空き","Free"),RegionKind.Stack=>L.T("スタック","Stack"),RegionKind.Work=>L.T("ワーク","Work area"),
        RegionKind.MachineCode=>L.T("機械語の領域","Machine code"),_=>L.T("見出しなど","Headers")};
    /// <summary>大きさを読みやすく（1KB 以上は KB、小数1桁まで）。</summary>
    internal static string Size(int n)=>n>=1024?(n%1024==0?$"{n/1024}KB":$"{n/1024.0:0.0}KB"):$"{n}B";
}
