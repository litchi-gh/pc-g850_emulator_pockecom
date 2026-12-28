// SPDX-License-Identifier: GPL-2.0-or-later
// Made after PockeCom_PC-E500/Emulator/src/shared/EntryFinder.cs (2026-12-02, HEAD of release/0.3.0): the
// same way of guessing, with a Z80 decoder of its own in place of the SC62015's, and the rules measured
// again on Z80 programs (tests/entry_bench).
namespace PokeCom;

// Where a block of machine code is entered (the address to CALL), guessed from its bytes alone.
// A BIN of the PC-G850 series carries no address at all (pc-g850_tools docs/tools/12_FILE_FORMATS.md
// §12.2), and an Intel HEX only the places of its bytes: the start-address records (03, 05) are not
// written by g850asm nor by the monitor's W, and the monitor's R refuses them (§12.3.2).
//
// Every offset is tried as the entry and the code is followed from there: both ways at a branch,
// into calls, along jumps. Data followed as code soon goes wrong - a form no assembler writes, a jump
// out of the block into RAM, two instructions overlapping, running off the end - and such an entry
// is dropped. Of those left, the one that gets back to BASIC wins (a RET that is not the end of a
// routine it called, or a jump into the ROM, which returns for it); then the one whose first
// instructions read nothing still unset, for a CALL from BASIC leaves A, F, BC, DE, HL, IX and IY
// holding whatever was there (pc-g850_tools docs/analysis/11_MACHINE_CODE.md §11.4.3, §11.5.1) and
// real code sets them before it reads them (text does not: "HELLO" reads as LD C,B; LD B,L ...);
// then the one that covers the most code. The start of the block goes first when it passes too and
// does not just run into the winner, for programs are made to be CALLed at their first byte.
// tests/entry_bench measures it on programs written for this.
// 機械語の入口（CALL する番地）を中身だけから推定する。全部の番地を入口として命令の流れを追い、
// 途中でおかしくなる（アセンブラが書かない形、ブロックの外の RAM への分岐、命令の重なり、終わりの先へ進む）ものを落とす。
// 残りから、BASIC に戻る（自分が呼んだルーチンの終わりでない RET、または ROM への JP）・
// 初めに値を入れる前のレジスタを読まない・コードを多く通るものを選ぶ。ブロックの先頭がきれいな入口なら先頭を選ぶ。
// BASIC の CALL の直後の A・F・BC・DE・HL・IX・IY は不定（解析資料 11 章）。tests/entry_bench で測る。
/// <summary>機械語の入口の推定（Z80）。</summary>
internal static class EntryFinder
{
    /// <summary>推定の確かさ。High は入口がブロックの先頭か、その前がコードの読むデータのとき。</summary>
    internal enum Confidence {Low,Mid,High}
    /// <summary>推定の結果：入口の候補（確からしい順、最大3つ）と確かさ。</summary>
    internal sealed record Guess(IReadOnlyList<int> Addresses,Confidence Confidence);
    /// <summary>機械語を CALL する番地：番地、どこから分かったか、ほかの候補、確かか（ファイルか BASIC に書いてある）。</summary>
    internal sealed record Entry(int Address,string Source,IReadOnlyList<int> Others,bool Sure);

    /// <summary>アセンブラならほかの形で書く命令の重み（CPU は動かすが、データのほうがよく出る）。</summary>
    const double OddWeight=-1;
    /// <summary>ブロックの先頭を優先する最小の重み（数命令のデータが偶然きれいに読めるのを除く）。</summary>
    const double MinStart=3;

    // Where to CALL machine code: the start address an Intel HEX gives (03 or 05); else the one
    // CALL &H... into it in the BASIC program in RAM; else a guess from its bytes; else its first byte.
    // CALL する番地：Intel HEX の開始番地、なければ RAM の BASIC にあるこの範囲への CALL &H...（1つのとき）、
    // なければ中身からの推定、それもなければ先頭の番地。
    /// <summary>読み込んだ機械語を CALL する番地を決める。</summary>
    /// <param name="core">本体（BASIC のプログラムを読む。null なら読まない）</param>
    /// <param name="blocks">書いた塊（番地とデータ）</param>
    /// <param name="start">ファイルに書かれた開始番地（なければ null）</param>
    internal static Entry Locate(Core? core,IReadOnlyList<(int Address,byte[] Data)> blocks,int? start=null) {
        int at=blocks.Min(b=>b.Address),last=blocks.Max(b=>b.Address+b.Data.Length-1);
        if(start is int s && s is >=0 and <=0xffff)return new(s,L.T("ファイルに書かれた開始番地","the start address in the file"),[],true);
        var calls=core is null?[]:core.Basic.CallTargets(core).Where(a=>a>=at && a<=last).Distinct().ToList();
        string basic=L.T("BASIC のプログラムの CALL","the BASIC program's CALL");
        if(calls.Count==1)return new(calls[0],basic,[],true);
        if(calls.Count>1)return new(calls[0],basic,calls.Skip(1).ToList(),false);
        var (image,present,origin)=Image(blocks);
        var guess=Find(image,origin,present);
        if(guess.Addresses.Count==0)return new(at,L.T("先頭の番地（中身からは推定できませんでした）","its first byte (its contents gave no guess)"),[],false);
        string level=guess.Confidence switch{Confidence.High=>L.T("高","high"),Confidence.Mid=>L.T("中","medium"),_=>L.T("低","low")};
        return new(guess.Addresses[0],L.T($"中身からの推定、確かさ：{level}",$"guessed from its contents, confidence: {level}"),guess.Addresses.Skip(1).ToList(),false);
    }
    /// <summary>ほかの候補を「。ほかの候補：…」の形にする（なければ空）。</summary>
    internal static string Others(Entry e)=>e.Others.Count==0?"":L.T("。ほかの候補："+string.Join("、",e.Others.Select(a=>$"{a:X4}h")),"; others: "+string.Join(", ",e.Others.Select(a=>$"{a:X4}h")));
    /// <summary>塊を、いちばん低い番地からの1つの並びにする（塊の間はないバイトとして印を付ける）。</summary>
    internal static (byte[] Data,bool[] Present,int Origin) Image(IReadOnlyList<(int Address,byte[] Data)> blocks) {
        int at=blocks.Min(b=>b.Address),last=blocks.Max(b=>b.Address+b.Data.Length-1);
        var data=new byte[last-at+1];var present=new bool[data.Length];
        foreach(var (address,bytes) in blocks){bytes.CopyTo(data,address-at);Array.Fill(present,true,address-at,bytes.Length);}
        return (data,present,at);
    }

    /// <summary>入口を推定する。</summary>
    /// <param name="data">機械語</param>
    /// <param name="origin">先頭の番地</param>
    /// <param name="present">そのバイトがファイルにあるか（Intel HEX の塊の間は false。null なら全部ある）</param>
    /// <returns>推定（候補がなければ空）</returns>
    internal static Guess Find(byte[] data,int origin,bool[]? present=null) {
        if(data.Length==0 || data.Length>0x10000)return new([],Confidence.Low);
        return new Finder(data,origin,present).Run();
    }

    sealed record Candidate(int Offset,bool Back,double Score,int Bytes,bool Tables) {internal string Garbage="";}

    // Registers as bits: what an instruction reads and writes.
    // レジスタをビットで表す（命令が読むもの・書くもの）。
    const int A=1,Fl=2,B=4,C=8,D=16,E=32,H=64,Lr=128,XH=256,XL=512,YH=1024,YL=2048;
    // Kinds: 0 goes on, 1 jumps, 2 branches (both ways), 3 calls (there, then on), 4 stops,
    // 5 returns (RET, or a jump into the ROM), 6 returns or goes on (RET cc, JP cc into the ROM).
    readonly record struct Inst(int Len,int Kind,int Target,bool Bad,double Weight,int Reads,int Writes,int MemRef,int MemWidth,int Pointer,
        bool Wild,bool Push,bool Pop,bool ExSp,bool Swap,bool RegOnly,bool Imm,bool Halt,int Key,bool Odd);

    sealed class Finder
    {
        readonly byte[] data;readonly bool[]? present;readonly int origin,n;readonly Inst[] at;
        readonly int[] visit,visitTop,cover,owner;readonly bool[] knownBad;int stamp;
        readonly Stack<(int At,bool Top)> stack=new();

        internal Finder(byte[] data,int origin,bool[]? present) {
            this.data=data;this.origin=origin;this.present=present;n=data.Length;
            at=new Inst[n];visit=new int[n];visitTop=new int[n];cover=new int[n];owner=new int[n];knownBad=new bool[n];
            for(int o=0;o<n;o++)at[o]=Decode(o);
        }

        // ---- the Z80 decoder ----
        // r[z]: B C D E H L (HL) A; rp[p]: BC DE HL SP; rp2[p]: BC DE HL AF.
        static readonly int[] RBits=[B,C,D,E,H,Lr,0,A];
        int Byte(ref int p)=>p<n && (present is null || present[p])?data[p++]:-1;
        Inst Decode(int o) {
            int p=o;
            int op=Byte(ref p);
            if(op<0)return Bad(1);
            int prefix=0;
            if(op is 0xdd or 0xfd) {
                prefix=op;op=Byte(ref p);
                if(op<0 || op is 0xdd or 0xfd or 0xed)return Bad(1);
            }
            var d=new Dec(this,o,p,prefix);
            Inst? ins=op==0xcb?d.Cb():op==0xed?(prefix!=0?null:d.Ed()):d.Main(op);
            if(ins is not {} i || i.Bad)return Bad(1);
            // An index prefix with nothing to index is no instruction an assembler writes.
            // 何も置き換えない DD・FD はアセンブラが書かない。
            if(prefix!=0 && !d.Used)return Bad(1);
            return i;
        }
        static Inst Bad(int len)=>new(len,4,-1,true,0,0,0,-1,0,-1,false,false,false,false,false,false,false,false,0,false);

        // One instruction being decoded: the cursor, the prefix and whether it took effect.
        // 解読中の命令 1 つ（読む位置、DD・FD、それが効いたか）。
        sealed class Dec
        {
            readonly Finder f;readonly int start,prefix;int p;
            internal Dec(Finder f,int start,int p,int prefix){this.f=f;this.start=start;this.p=p;this.prefix=prefix;}
            internal bool Used;
            bool odd,imm;int memRef=-1,memWidth,pointer=-1;
            int Next()=>f.Byte(ref p);
            int HL{get{if(prefix!=0)Used=true;return prefix==0?H|Lr:prefix==0xdd?XH|XL:YH|YL;}}
            // An 8-bit operand: (HL) is (IX+d) with a prefix; H and L are IXH and IXL (undocumented) unless
            // the instruction also has (IX+d). bad when the bytes run out.
            int Reg(int code,bool memory,ref bool bad) {
                if(code==6){if(prefix!=0 && Next()<0)bad=true;return HL;}
                if(code is 4 or 5 && prefix!=0 && !memory){Used=true;odd=true;return prefix==0xdd?(code==4?XH:XL):(code==4?YH:YL);}
                return RBits[code];
            }
            int Rp(int q)=>q switch{0=>B|C,1=>D|E,2=>HL,_=>0};
            int Rp2(int q)=>q switch{0=>B|C,1=>D|E,2=>HL,_=>A|Fl};
            int Imm8(){imm=true;return Next();}
            int Imm16(){imm=true;int lo=Next(),hi=Next();return lo<0||hi<0?-1:lo|hi<<8;}
            int Off(int address){int o=address-f.origin;return o>=0 && o<f.n?o:-1;}
            Inst Make(int kind,int reads,int writes,int target=-1,bool wild=false,bool push=false,bool pop=false,bool exSp=false,bool swap=false,bool regOnly=false,bool halt=false) {
                int len=p-start,k=f.data[start];
                double w=odd?OddWeight:k switch{0x00 or 0xff or 0xc7=>-2,0xcf or 0xd7 or 0xdf or 0xe7 or 0xef or 0xf7=>-1,0x76=>-0.5,_=>1};
                return new(len,kind,target,false,w,reads,writes,memRef,memWidth,pointer,wild,push,pop,exSp,swap,regOnly,imm,halt,k,odd);
            }
            Inst Fail()=>Finder.Bad(Math.Max(1,p-start));
            // A jump or call to t: in the block it is followed; into the ROM (8000h-) a call comes back and a
            // jump returns for the program (the ROM's routine ends in its RET); into RAM outside the block it
            // is wild (allowed only where the code writes the address itself).
            // ブロックの中なら追う。ROM（8000h〜）への CALL は戻ってくる、JP は ROM のルーチンの RET でプログラムの代わりに戻る。
            // ブロックの外の RAM へは怪しい（コードが自分で番地を書き換えるときだけ認める）。
            Inst Flow(int kind,int t,int reads) {
                if(t<0)return Fail();
                int o=Off(t);
                if(o>=0)return Make(kind,reads,0,o);
                if(t>=0x8000)return kind switch{1=>Make(5,reads,0),2=>Make(6,reads,0),_=>Make(kind,reads,0)};
                return Make(kind,reads,0,wild:true);
            }
            Inst Relative(int kind,int reads,int writes=0) {
                int dd=Next();if(dd<0)return Fail();
                int t=(f.origin+p+(sbyte)dd)&0xffff;
                var i=Flow(kind,t,reads);return i with{Writes=i.Writes|writes};
            }
            internal Inst? Main(int op) {
                int x=op>>6,y=op>>3&7,z=op&7,pp=y>>1,q=y&1;bool bad=false;
                switch(x) {
                case 0:
                    switch(z) {
                    case 0:return y switch{0=>Make(0,0,0,regOnly:true),1=>Make(0,0,0,swap:true),2=>Relative(2,B,B),3=>Relative(1,0),_=>Relative(2,Fl)};
                    case 1:
                        if(q==0) {
                            int v=Imm16();if(v<0)return Fail();
                            int dest=Rp(pp);
                            if(pp!=3 && Off(v) is int o && o>=0)pointer=o;
                            return Make(0,0,dest,regOnly:pp!=3);
                        }
                        {int hl=HL;return Make(0,hl|Rp(pp),hl|Fl);}
                    case 2: {
                        // Loads from memory change registers alone, as LD r,n does (RegOnly below means that).
                        // メモリから読むだけの LD もレジスタしか変えない（以下の regOnly はその意味）。
                        if(pp<2)return q==0?Make(0,A|Rp(pp),0):Make(0,Rp(pp),A,regOnly:true);
                        int v=Imm16();if(v<0)return Fail();
                        memRef=Off(v);memWidth=pp==2?2:1;
                        if(pp==2){int hl=HL;return q==0?Make(0,hl,0):Make(0,0,hl,regOnly:true);}
                        return q==0?Make(0,A,0):Make(0,0,A,regOnly:true);
                    }
                    // INC SP and DEC SP: code drops a return address so now and then; data reads so more often.
                    case 3: {if(pp==3)odd=true;int r=Rp(pp);return Make(0,r,r,regOnly:pp!=3);}
                    case 4:case 5: {int r=Reg(y,false,ref bad);if(bad)return Fail();bool m=y==6;return Make(0,r,m?Fl:r|Fl,regOnly:!m);}
                    case 6: {
                        int r=Reg(y,false,ref bad);if(bad)return Fail();
                        if(Imm8()<0)return Fail();
                        return y==6?Make(0,r,0):Make(0,0,r,regOnly:true);
                    }
                    default:return y switch{0 or 1=>Make(0,A,A|Fl,regOnly:true),2 or 3=>Make(0,A|Fl,A|Fl,regOnly:true),4=>Make(0,A|Fl,A|Fl,regOnly:true),
                        5=>Make(0,A,A|Fl,regOnly:true),6=>Make(0,0,Fl,regOnly:true),_=>Make(0,Fl,Fl,regOnly:true)};
                    }
                case 1: {
                    if(y==6 && z==6)return Make(0,0,0,halt:true);
                    bool memory=y==6||z==6;
                    int to=Reg(y,memory,ref bad),from=Reg(z,memory,ref bad);if(bad)return Fail();
                    // LD B,B and the like do nothing: data, mostly.
                    if(y==z)odd=true;
                    if(y==6)return Make(0,to|from,0);
                    if(z==6)return Make(0,from,to,regOnly:true);
                    return Make(0,from,to,regOnly:true);
                }
                case 2: {
                    int r=Reg(z,false,ref bad);if(bad)return Fail();
                    return Alu(y,r,z==7,z!=6);
                }
                default:
                    switch(z) {
                    case 0:return Make(6,Fl,0);
                    case 1:
                        if(q==0)return Make(0,0,Rp2(pp),pop:true);
                        return pp switch{0=>Make(5,0,0),1=>Make(0,0,0,swap:true),2=>Make(4,HL,0),_=>Make(0,HL,0)};
                    case 2:return Flow(2,Imm16(),Fl);
                    case 3:
                        switch(y) {
                        case 0:return Flow(1,Imm16(),0);
                        case 2:return Imm8()<0?Fail():Make(0,A,0);
                        case 3:return Imm8()<0?Fail():Make(0,0,A);
                        case 4:{int hl=HL;return Make(0,0,hl,exSp:true);}
                        case 5:return Make(0,0,0,swap:true,regOnly:true);
                        default:return Make(0,0,0);
                        }
                    case 4:return Flow(3,Imm16(),Fl);
                    case 5:
                        if(q==0)return Make(0,0,0,push:true)with{Reads=Rp2(pp)};
                        return pp==0?Flow(3,Imm16(),0):null;
                    case 6:return Imm8()<0?Fail():Alu(y,0,false,true);
                    default:return Make(0,0,0);
                    }
                }
            }
            Inst Alu(int y,int r,bool self,bool regOnly) {
                // XOR A and SUB A clear A without reading it; ADC and SBC read the carry.
                // XOR A・SUB A は A を読まずに 0 にする。ADC・SBC はキャリーを読む。
                if(self && y is 2 or 5)return Make(0,0,A|Fl,regOnly:true);
                int reads=A|r|(y is 1 or 3?Fl:0);
                return Make(0,reads,y==7?Fl:A|Fl,regOnly:regOnly);
            }
            internal Inst? Cb() {
                bool bad=false;
                if(prefix!=0) {
                    // DD CB d op: the displacement comes first. Forms that also copy to a register are undocumented.
                    if(Next()<0)return Fail();
                    int op=Next();if(op<0)return Fail();
                    int hl=HL,x=op>>6,y=op>>3&7,z=op&7;
                    if(z!=6 || x==0 && y==6)odd=true;
                    return x==1?Make(0,hl,Fl):Make(0,hl,x==0?Fl:0);
                }
                {
                    int op=Next();if(op<0)return Fail();
                    int x=op>>6,y=op>>3&7,z=op&7;
                    int r=Reg(z,false,ref bad);if(bad)return Fail();
                    if(x==0 && y==6)odd=true;
                    bool m=z==6;
                    if(x==0)return Make(0,r|(y is 2 or 3?Fl:0),(m?0:r)|Fl,regOnly:!m);
                    if(x==1)return Make(0,r,Fl);
                    return Make(0,r,m?0:r,regOnly:!m);
                }
            }
            internal Inst? Ed() {
                int op=Next();if(op<0)return Fail();
                int x=op>>6,y=op>>3&7,z=op&7,pp=y>>1,q=y&1;
                if(x==2 && y>=4 && z<=3) {
                    // LDI LDD LDIR LDDR, CPI..., INI..., OUTI...
                    return z switch{0=>Make(0,B|C|D|E|H|Lr,B|C|D|E|H|Lr|Fl),1=>Make(0,A|B|C|H|Lr,B|C|H|Lr|Fl),_=>Make(0,B|C|H|Lr,B|H|Lr|Fl)};
                }
                if(x!=1)return null;
                switch(z) {
                case 0:if(y==6)odd=true;return Make(0,B|C,(y==6?0:RBits[y])|Fl);
                case 1:if(y==6)odd=true;return Make(0,B|C|(y==6?0:RBits[y]),0);
                case 2:return Make(0,H|Lr|Rp(pp)|Fl,H|Lr|Fl);
                case 3: {
                    int v=Imm16();if(v<0)return Fail();
                    // LD (nn),HL and LD HL,(nn) have a shorter form.
                    if(pp==2)odd=true;
                    memRef=Off(v);memWidth=2;
                    int r=pp==3?0:Rp(pp);
                    return q==0?Make(0,r,0):Make(0,0,r,regOnly:pp!=3);
                }
                case 4:if(y!=0)odd=true;return Make(0,A,A|Fl);
                case 5:odd=true;return Make(4,0,0);
                // IM 0, IM 1, IM 2 are ED 46, 56, 5E; the others are copies of them.
                case 6:if(y is not (0 or 2 or 3))odd=true;return Make(0,0,0);
                default:
                    return y switch{0 or 1=>Make(0,A,0),2 or 3=>Make(0,0,A|Fl),4 or 5=>Make(0,A|H|Lr,A|Fl),_=>null};
                }
            }
        }

        // Follows the code from o; null when it goes wrong. hard: it goes wrong for anything that
        // reaches o as well (not so for a start that is data the code uses, or a jump out of the
        // block whose address the code might write from further back).
        // o からコードを追う。おかしくなれば null。hard なら、o に届くどの入口もおかしい。
        Candidate? Trace(int o,HashSet<int>? keep,out bool hard,HashSet<int>? tablesTo=null) {
            stamp++;stack.Clear();stack.Push((o,true));hard=true;
            bool back=false,dataStart=false,tables=false;double score=0;int bytes=0;
            List<int>? wild=null;List<(int At,int Width)> refs=[];
            while(stack.Count>0) {
                var (s,top)=stack.Pop();steps++;
                if(top?visitTop[s]==stamp:visit[s]==stamp)continue;
                var ins=at[s];
                if(ins.Bad || knownBad[s] || s+ins.Len>n)return null;
                bool first=visit[s]!=stamp && visitTop[s]!=stamp;
                if(top)visitTop[s]=stamp;else visit[s]=stamp;
                if(first) {
                    for(int b=s;b<s+ins.Len;b++) {
                        if(cover[b]==stamp){if(!Skips(owner[b],s) && !Skips(s,owner[b]))return null;continue;}
                        cover[b]=stamp;owner[b]=s;
                    }
                    keep?.Add(s);
                    bytes+=ins.Len;score+=ins.Weight;
                    if(ins.MemRef>=0){refs.Add((ins.MemRef,ins.MemWidth));if(o>=ins.MemRef && o<ins.MemRef+ins.MemWidth && at[o].Kind!=1)dataStart=true;}
                    if(ins.Wild)(wild??=[]).Add(s);
                    if(ins.Pointer>=0) {
                        tables=true;
                        if(tablesTo is not null)foreach(int t in TableTargets(ins.Pointer,tablesTo))stack.Push((t,false));
                    }
                }
                switch(ins.Kind) {
                    case 0:if(s+ins.Len>=n)return null;stack.Push((s+ins.Len,top));break;
                    case 1:if(ins.Target>=0)stack.Push((ins.Target,top));break;
                    case 2:
                        if(ins.Target>=0)stack.Push((ins.Target,top));
                        if(s+ins.Len>=n)return null;
                        stack.Push((s+ins.Len,top));break;
                    case 3:
                        // A routine that takes its return address off the stack reads what follows the CALL
                        // (a message): not code. 戻り番地をスタックから取るルーチンは CALL の後ろを読む。そこはコードとしない。
                        if(ins.Target>=0)stack.Push((ins.Target,false));
                        // It goes on after the message, where it cannot be followed: taken as getting back.
                        // その先（文字列の後ろ）は追えないので、戻るものとみなす。
                        if(ins.Target>=0 && TakesReturn(ins.Target)){if(top)back=true;break;}
                        if(s+ins.Len>=n)return null;
                        stack.Push((s+ins.Len,top));break;
                    case 5:if(top)back=true;break;
                    case 6:
                        if(top)back=true;
                        if(s+ins.Len>=n)return null;
                        stack.Push((s+ins.Len,top));break;
                }
            }
            hard=false;
            // A jump out of the block stands only when the code writes its address bytes (self-modifying code).
            // ブロックの外への分岐は、その番地のバイトをコードが書き換えるときだけ認める。
            if(wild is not null)
                foreach(int s in wild)
                    if(!refs.Any(r=>r.At<s+at[s].Len && s+1<r.At+r.Width))return null;
            if(dataStart && keep is null)return null;
            return new(o,back,score,bytes,tables);
        }
        // The routines a table of 2-byte addresses at p sends to: the entries from its start while each
        // is a start in ok; none unless two or more. 2 バイトの番地が並んだ表の行き先（2つ以上のときだけ）。
        List<int> TableTargets(int p,HashSet<int> ok) {
            var found=new List<int>();
            for(int e=p;e+1<n && found.Count<256;e+=2) {
                int t=(data[e]|data[e+1]<<8)-origin;
                if(t<0 || t>=n || !ok.Contains(t))break;
                found.Add(t);
            }
            return found.Count>=2?found:[];
        }

        // A CALL from BASIC leaves A, F, BC, DE, HL, IX and IY holding whatever was there, so code
        // entered there sets them before it reads them (PUSH to save them is fine) and pops nothing
        // it has not pushed. Checks the run from o (along jumps and into calls) for a dozen
        // instructions; "" when it is clean.
        // BASIC から CALL された直後の A・F・BC・DE・HL・IX・IY は不定。入れる前に読む入口は怪しい。
        string Garbage(int o) {
            int set=0,pushed=0;
            for(int k=0,s=o;k<12 && s<n;k++) {
                var i=at[s];if(i.Bad)return "bad";
                // Code is not entered on a NOP (zeros fill the gaps) nor on a HALT.
                // NOP（0 で埋めた所）や HALT から始まる入口はない。
                if(k==0 && i.Key==0x00 && i.Len==1)return "NOP at entry";
                if(i.Halt)return k==0?"HALT at entry":"";
                if(i.Push){pushed++;s+=i.Len;continue;}
                if(i.Pop){if(pushed==0)return "POP first";pushed--;set|=i.Writes;s+=i.Len;continue;}
                if((i.Reads&~set) is int miss and not 0)return "reads "+Names(miss);
                if(i.Swap) {
                    // EX DE,HL swaps what is known; EXX and EX AF,AF' bring in the other set, unknown.
                    if(i.Key==0xeb){int de=set&(D|E),hl=set&(H|Lr);set=set&~(D|E|H|Lr)|de<<2|hl>>2;}
                    else if(i.Key==0xd9)set&=~(B|C|D|E|H|Lr);
                    else set&=~(A|Fl);
                }
                set|=i.Writes;
                switch(i.Kind) {
                    case 1 or 3 when i.Target>=0:s=i.Target;continue;
                    case 0:break;
                    default:return "";
                }
                s+=i.Len;
            }
            return "";
        }
        static string Names(int bits) {
            string[] names=["A","F","B","C","D","E","H","L","IXH","IXL","IYH","IYL"];
            return string.Join(",",names.Where((_,i)=>(bits>>i&1)!=0));
        }

        // Whether the routine at t takes its return address off the stack in its first few
        // instructions (POP or EX (SP),HL before any PUSH), in a straight line.
        // t のルーチンが初めの数命令で戻り番地をスタックから取るか。
        bool TakesReturn(int t) {
            for(int k=0,s=t;k<8 && s<n;k++) {
                var i=at[s];if(i.Bad)return false;
                if(i.Pop || i.ExSp)return true;
                if(i.Push || !GoesOn(i))return false;
                s+=i.Len;
            }
            return false;
        }
        // Whether the registers regs are written again before anything reads them, from p on (along jumps,
        // into calls in the block, both ways at a branch, a few dozen instructions at most). A call or jump
        // into the ROM may read any of them but the flags (its arguments); a RET gives them to BASIC, which
        // does not read them.
        // regs が、p から先で読まれる前に書き直されるか（分岐は両方）。ROM への CALL・JP はフラグ以外を引数として読むかもしれない。RET なら読まれない。
        bool Dead(int p,int regs,int budget=40) {
            while(budget-->0 && p<n) {
                var i=at[p];
                if(i.Bad || (i.Reads&regs)!=0)return false;
                regs&=~i.Writes;
                if(regs==0)return true;
                switch(i.Kind) {
                    case 0:p+=i.Len;continue;
                    case 1 or 3 when i.Target>=0:p=i.Target;continue;
                    case 2 when i.Target>=0:return Dead(i.Target,regs,budget/2) && Dead(p+i.Len,regs,budget/2);
                    case 6 when (i.Key&0xc7)==0xc0:p+=i.Len;continue;
                    case 3 or 5 or 6 when i.Target<0 && !i.Wild && i.Key!=0xc9:return (regs&~Fl)==0;
                    case 5 when i.Key==0xc9:return true;
                    default:return false;
                }
            }
            return false;
        }
        static bool GoesOn(Inst i)=>i.Kind is 0 or 2 or 3 or 6;

        // Whether a skips b: an immediate load or compare whose operand bytes are whole instructions,
        // b one of them (3E then 3C: LD A,3Ch jumps over INC A), a trick to have two ways in that share the rest.
        // a の即値が命令そのもので b がその1つなら、重なってもよい。
        bool Skips(int a,int b) {
            var i=at[a];int end=a+i.Len;
            if(b<=a || b>=end || i.Bad || !i.Imm || !i.RegOnly || data[a] is 0xdd or 0xfd or 0xed or 0xcb)return false;
            bool seen=false;int p=a+1;
            while(p<end && !at[p].Bad){seen|=p==b;p+=at[p].Len;}
            return seen && p==end;
        }

        // Whether the bytes before o start as data the code reads at (address).
        bool DataBefore(HashSet<int> reach,int o)=>o>0 && reach.Any(s=>at[s].MemRef==0 || at[s].Pointer==0);

        bool AfterStop(int o) {
            for(int k=1;k<=4 && k<=o;k++){var p=at[o-k];if(!p.Bad && p.Len==k && p.Kind is 1 or 4 or 5)return true;}
            return false;
        }

        // Counted in steps of Trace, not in time, so that the guess is the same on every PC.
        // 時間ではなく Trace の歩数で数える（どの PC でも同じ推定になるように）。
        /// <summary>推定に使う Trace の歩数。段ごとにこの倍数まで。</summary>
        // PokeRacer (17KB) takes 11.5 million; about 2 s on a 2025 PC for each 60 million.
        // PokeRacer（17KB）で 1150 万歩。6000 万歩は 2025 年の PC で約 2 秒。
        const long StepLimit=60_000_000;
        long steps;
        internal Guess Run() {
            var ok=new List<Candidate>();
            // Every offset is traced to its end, so a long run of bytes that all go on (00h padding before the
            // code) takes n x n steps: 10 to 90 s for 32KB, with the window not answering. Past a number of
            // steps the rest is skipped (the block's start is still tried) and the guess is only Low.
            // どのオフセットも最後まで追うので、先へ進むだけのバイトが長く続くと（コードの前の 00h の埋め草）n×n になり、
            // 32KB で 10〜90 秒ウィンドウが止まった。歩数を超えたら残りは飛ばし（ブロックの先頭は追う）、確かさは Low にする。
            bool cut=false;
            bool Late(int times){if(steps<=StepLimit*times)return false;cut=true;return true;}
            // From the end back, so that what goes wrong further on is known when an earlier start reaches it.
            for(int o=n-1;o>=0;o--) {
                if(at[o].Bad || o>0 && Late(1))continue;
                if(Trace(o,null,out bool hard) is {} c)ok.Add(c);else if(hard)knownBad[o]=true;
            }
            if(ok.Count==0)return new([],Confidence.Low);
            // Again, through tables of routine addresses, for the starts that load one (a dispatcher
            // reaches its routines only so). Kept as it was if that goes wrong.
            // 番地の表を読む候補は、表の行き先も通してもう一度追う（だめなら元のまま）。
            var good=ok.Select(c=>c.Offset).ToHashSet();
            for(int i=0;i<ok.Count && !Late(2);i++)
                if(ok[i].Tables && Trace(ok[i].Offset,null,out _,good) is {} wider)ok[i]=wider;
            foreach(var c in ok)c.Garbage=c.Offset==0 || !Late(3)?Garbage(c.Offset):"?";
            var ranked=ok.OrderByDescending(c=>c.Back).ThenBy(c=>c.Garbage.Length!=0).ThenByDescending(c=>Math.Round(c.Score,6)).ThenByDescending(c=>c.Bytes)
                .ThenByDescending(c=>c.Offset==0).ThenByDescending(c=>AfterStop(c.Offset)).ThenBy(c=>c.Offset).ToList();
            // The start of the block, when it is a clean way in and does not just run straight into the top
            // one (data before code does, with no call or branch on the way): programs are loaded to be
            // CALLed at their first byte. Start-up code that calls and loops before it reaches the top one
            // (CALL init ... main:) is the way in, even when the top one covers a little more.
            // ブロックの先頭がきれいな入口で、上位の候補へ分岐も CALL もなくまっすぐ流れ込む前置き（コードの前のデータ）でなければ、
            // 先頭を選ぶ。CALL やループをしてから上位の候補へ進む初めの処理（CALL 準備 … 本体:）は、先頭が入口。
            var byOffset=ok.ToDictionary(c=>c.Offset);
            if(ranked[0].Offset!=0 && byOffset.TryGetValue(0,out var c0) && c0.Back && c0.Garbage.Length==0 && c0.Score>=MinStart) {
                int q=0;
                while(q<ranked[0].Offset && at[q].Kind==0)q+=at[q].Len;
                if(q!=ranked[0].Offset){ranked.Remove(c0);ranked.Insert(0,c0);}
            }
            // A JP into the block at its very first byte (START: JP main) lays the program out to be CALLed
            // there, even when the code never seems to get back to BASIC (a game that leaves by LD SP,(saved)
            // and RET from deep inside) and when the start reaches everything else, as it should.
            // 先頭がブロックの中への JP（START: JP main）なら、先頭から CALL させる並べ方。BASIC へ戻るのが見えなくても
            // （奥から LD SP,(控え) と RET で抜けるゲーム）、先頭からほかの候補へ届いても（届くのが当然）、先頭を選ぶ。
            bool jpStart=byOffset.TryGetValue(0,out var j0) && at[0].Key==0xc3 && at[0].Target>0 && j0.Garbage.Length==0 && j0.Score>=MinStart;
            if(jpStart && ranked[0].Offset!=0){ranked.Remove(j0!);ranked.Insert(0,j0!);}
            // Registers set before the entry and never read - data reading as LD r,n and running into the
            // code: move past them while the code after reads nothing unset. Not at the start of the block.
            // 入口の前の、レジスタに値を入れるだけの命令（データがそう読めるもの）は越える（ブロックの先頭では行わない）。
            if(ranked[0].Offset!=0) {
                var b=ranked[0];
                int p=b.Offset,steps=0,written=0;Candidate? pick=null;
                while(steps<6 && p<n && !at[p].Bad && at[p].RegOnly && at[p].Kind==0) {
                    written|=at[p].Writes;p+=at[p].Len;steps++;
                    if(byOffset.TryGetValue(p,out var c) && c.Back && c.Garbage.Length==0 && c.Score>=b.Score-steps-0.01 && Dead(p,written))pick=c;
                }
                if(pick is not null){ranked.Remove(pick);ranked.Insert(0,pick);}
            }
            var best=ranked[0];var reach=new HashSet<int>();Trace(best.Offset,reach,out _,good);
            // A rival: another entry with code mostly of its own, nearly as big.
            double rival=0;
            foreach(var c in ranked.Skip(1).Take(200)) {
                if(Late(4))break;
                var r=new HashSet<int>();if(Trace(c.Offset,r,out _,good) is null)continue;
                if(r.Count(reach.Contains)<r.Count/2)rival=Math.Max(rival,c.Score/Math.Max(best.Score,1e-9));
            }
            bool before=best.Offset==0 || DataBefore(reach,best.Offset);
            var conf=cut?Confidence.Low:!best.Back && !(jpStart && best.Offset==0) || best.Garbage.Length!=0?Confidence.Low:rival<0.3 && before?Confidence.High:rival<0.6?Confidence.Mid:Confidence.Low;
            return new(ranked.Take(3).Select(c=>origin+c.Offset).ToList(),conf);
        }
    }
}
