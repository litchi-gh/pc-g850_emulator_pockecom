// SPDX-License-Identifier: GPL-2.0-or-later
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace PokeCom;

/// <summary>
/// ネイティブのエミュレーションコア（g850core.dll）の公開 API の宣言。
/// 関数の仕様は src/native/api.cpp の各 g850_* 関数のコメントを参照。
/// </summary>
internal static class Native
{
    // "g850core.dll" on Windows, "libg850core.so" on Linux, "libg850core.dylib" on macOS.
    const string Dll="g850core";
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern IntPtr g850_create(byte[] rom,int size,int kind);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern void g850_destroy(IntPtr m);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_lcd_height(IntPtr m);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern void g850_reset(IntPtr m);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_run(IntPtr m,int cycles);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern uint g850_clock(IntPtr m);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern ulong g850_cycles(IntPtr m);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_rom_banks(IntPtr m);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern void g850_key(IntPtr m,int code,int down);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern void g850_release_keys(IntPtr m);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_status(IntPtr m);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern void g850_pixels(IntPtr m,[Out] byte[] pixels);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern void g850_pixels_duty(IntPtr m,[Out] byte[] duty);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern void g850_pixels_scan(IntPtr m,[Out] byte[] scan);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern uint g850_symbols(IntPtr m);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_audio(IntPtr m,[Out] short[] data,int count);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern uint g850_reg(IntPtr m,int id);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern void g850_set_reg(IntPtr m,int id,uint value);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_symbol_count();
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern IntPtr g850_symbol_name(int i);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_dump(IntPtr m,int address,[Out] byte[] data,int length);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_write(IntPtr m,int address,byte[] data,int length);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_memory(IntPtr m,byte[] data,int size,int write);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_state_size(IntPtr m);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_save(IntPtr m,[Out] byte[] data,int size);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_load(IntPtr m,byte[] data,int size);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_save_timeless(IntPtr m,[Out] byte[] data,int size);
    // The other end of the 11-pin SIO (src/native/sio.h). 11 ピンの SIO の相手。
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_sio_connect(IntPtr m,int on);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_sio_send(IntPtr m,byte[] data,int length);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_sio_receive(IntPtr m,[Out] byte[] data,int max);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_sio_status(IntPtr m);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_sio_pending(IntPtr m);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_sio_errors(IntPtr m);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern void g850_sio_clear(IntPtr m);
    // The CE-126P printer on the same pins (src/native/ce126p.h). 同じピンの CE-126P プリンタ。
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_printer_columns();
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern void g850_printer_connect(IntPtr m,int on);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_printer_status(IntPtr m);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_printer_read(IntPtr m,[Out] byte[] data,int max);
    // The cassette deck on XOUT/XIN (src/native/cassette.h; durations in CPU cycles). カセットデッキ（XOUT と XIN）。
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_tape_connect(IntPtr m,int on);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_tape_load(IntPtr m,uint[]? durations,byte[]? levels,int count,int append);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_tape_play(IntPtr m);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_tape_record(IntPtr m);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_tape_stop(IntPtr m);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_tape_status(IntPtr m);
    [DllImport(Dll,CallingConvention=CallingConvention.Cdecl)] internal static extern int g850_tape_read(IntPtr m,[Out] uint[] durations,[Out] byte[] levels,int count);
}

/// <summary>状態保存ファイル（*.g850state、JSON）の中身。</summary>
/// <param name="Version">ファイル形式の版</param>
/// <param name="RomSha256">保存したときの ROM の SHA-256（別の ROM では読み込まない）</param>
/// <param name="DataSha256">Data の SHA-256（壊れていないかの確認）</param>
/// <param name="Data">ネイティブのスナップショット（g850_save の出力。RAM を含む）</param>
internal sealed record SavedState(int Version,string RomSha256,string DataSha256,byte[] Data);

/// <summary>
/// エミュレーションコア1台分（PC-G850 系・PC-E200 系）。ROM を受け取ってネイティブの本体を作り、
/// 実行・キー入力・画面・状態保存・RAM の保存を扱う。使い終わったら Dispose する。
/// </summary>
internal sealed class Core : IDisposable
{
    readonly LcdTextDecoder textDecoder;
    /// <summary>ネイティブの本体へのハンドル。</summary>
    IntPtr handle;
    // A disposed machine throws here rather than handing the native code a null pointer, which would end the
    // program (Avalonia can take a ROM dropped while a question of Load program is open, switching the machine
    // under it): the managed exception reaches the Try around it.
    // 破棄した本体ではここで例外にする（ネイティブに null を渡すとプログラムごと落ちる。Avalonia では「プログラム読込」の質問中にも
    // ROM のドロップが届き、本体が替わることがある）。.NET の例外なら、まわりの Try が受ける。
    internal IntPtr Handle=>handle!=IntPtr.Zero?handle:throw new ObjectDisposedException(nameof(Core),L.T("この本体はもう閉じています（ROM が替わりました）。","This machine is closed (the ROM was changed)."));
    /// <summary>ROM ファイルの絶対パス。</summary>
    internal string RomPath {get;}
    /// <summary>ROM の SHA-256（16進）。状態保存ファイルと自動保存の名前に使う。</summary>
    internal string Hash {get;}
    /// <summary>ROM の頁の数（PC-G850・G850S は 18、PC-G850V・G850VS は 22、PC-E200・E220 は 8）。</summary>
    internal int RomBanks {get;}
    /// <summary>ROM の系統（PC-G850 系、PC-E200 系、PC-G813）。</summary>
    internal PocketLayout.Family Family {get;}
    /// <summary>ROM の頁の数から分かる機種の系統。</summary>
    // Where = and ^ are (found by pressing each key on the ROMs): the PC-E200 and E220 have = over L
    // (SHIFT+L; the G850's = place is Exp); only the E220 has yˣ on the G850's √ place. The G802 is as the G850.
    // = と ^ の位置（ROM でキーを1つずつ押して確かめた）：PC-E200・E220 の = は L の上（SHIFT+L。G850 の = の位置は Exp）。
    // G850 の √ の位置が yˣ なのは E220 だけ。G802 は G850 と同じ。
    /// <summary>= を SHIFT+L で打つ ROM か（PC-E200・E220）。</summary>
    internal bool EqualsOnL=>Family==PocketLayout.Family.E200 && RomBanks<=8;
    /// <summary>^（yˣ）を G850 の √ の位置のキーで打つ ROM か（PC-E220）。</summary>
    internal bool PowerOnSqrt=>BasicKey=="TEXT";
    internal string RomFamily=>Family switch {PocketLayout.Family.E200=>RomBanks>8?"G802":"E200/E220",PocketLayout.Family.G813=>"G813",PocketLayout.Family.G815=>"G815",_=>RomBanks>=22?"G850V/VS":RomBanks>=18?"G850/G850S":"G850"};
    // The family by the ROM's size: the PC-E200 series has 8 pages of 16KB (128KB), the PC-G813 16 (256KB),
    // the PC-G850 series 18 or 22. The G813 drives its glass as the E200 does (one controller, a character
    // five columns, ports 58h and 5Ah), so it runs on the E200 core.
    // 系統は ROM の大きさで分ける：PC-E200 系は 16KB の頁が 8 枚、PC-G813 は 16 枚、PC-G850 系は 18 か 22 枚。
    // G813 は E200 と同じく液晶を動かす（制御部 1 つ、1 字 5 列、ポート 58h・5Ah）ので、E200 のコアで動かす。
    // The G813, G815 and G802 all have 16 pages: the G813 and G815 say their names in the ROM, the G802 does
    // not and is an E200 machine. The G815 drives its glass as g800's G815 (two controllers, a character six
    // columns, the dots with no gap between lines).
    // G813・G815・G802 はどれも 16 枚。G813・G815 は ROM に型番があり、G802 には無く E200 の仲間。G815 は g800 の G815
    // と同じく液晶を動かす（制御部 2 つ、1 字 6 列、行間なしのドット）。
    /// <summary>ROM の中身から分かる系統。</summary>
    internal static PocketLayout.Family FamilyOfRom(byte[] rom) {
        long banks=rom.Length/0x4000;
        if(rom.AsSpan().IndexOf("PC-G815"u8)>=0)return PocketLayout.Family.G815;
        if(rom.AsSpan().IndexOf("PC-G813"u8)>=0)return PocketLayout.Family.G813;
        return banks<=16?PocketLayout.Family.E200:PocketLayout.Family.G850;
    }
    /// <summary>ROM の中身から分かる外観（G813・G815 はその型番、E200 系は E220 の ROM なら PC-E220、16 枚なら PC-G802。分からなければ null）。</summary>
    internal string? SuggestedAppearance {get;}
    // The PC-E220 has a CAL mode, and its BASIC key sits where the PC-G850 has TEXT (the key
    // codes follow the place on the keyboard); its ROM is the one that shows "<CAL>".
    // PC-E220 には CAL モードがあり、BASIC キーは PC-G850 の TEXT の位置にある（キーの番号は位置で決まる）。その ROM には「<CAL>」がある。
    /// <summary>BASIC モード（RUN・PRO）に入るキーの名前（Keyboard.Codes の名前）。</summary>
    internal string BasicKey {get;}
    // The machine's own C and assembler, by what their menus show ("*** C ***", "ASSEMBLER"): the PC-G850 series,
    // G813 and G815 have both, the G802 the assembler only, the PC-E200 neither (looked for in the ROMs).
    // 本体の C とアセンブラ（メニューの文字で見る）：G850 系・G813・G815 は両方、G802 はアセンブラだけ、PC-E200 はどちらもない（ROM で確かめた）。
    /// <summary>本体に C があるか。</summary>
    internal bool HasBuiltinC {get;}
    /// <summary>本体にアセンブラがあるか。</summary>
    internal bool HasAssembler {get;}
    /// <summary>CPU のクロック（Hz）。</summary>
    internal int ClockHz {get;}
    /// <summary>内蔵 RAM の容量（KB）。G850 系は 32KB で固定。</summary>
    internal const int InternalKB=32;
    /// <summary>LCD の 144×48 ドット（Refresh で更新、1 なら点灯）。</summary>
    internal byte[] Pixels {get;}=new byte[LcdSize.W*LcdSize.H];
    /// <summary>LCD のドットの、前の Refresh から点いていた時間の割合（0〜255）。</summary>
    internal byte[] Duty {get;}=new byte[LcdSize.W*LcdSize.H];
    /// <summary>LCD のドットの、前の Refresh から、液晶の走査で行が選ばれたときに点いていた割合（0〜255。実機に近い残像に使う）。</summary>
    internal byte[] Scan {get;}=new byte[LcdSize.W*LcdSize.H];
    /// <summary>テキストの BASIC を本体の形で RAM に入れる役（命令の表は ROM から読む）。</summary>
    internal BasicImage Basic {get;}
    /// <summary>ROM の文字フォント（20h から、1文字5バイト）。</summary>
    internal byte[] Font=>textDecoder.Font;
    byte[]? printFont;
    /// <summary>CE-126P の紙に描くフォント（20h から、1文字6バイト：ROM の 5 列と、字の間の空き 1 列。同じ配列を返す）。</summary>
    internal byte[] PrintFont=>printFont??=[..Font.Chunk(5).SelectMany(c=>c.Append((byte)0))];
    static string WrongRom=>L.T("PC-G850系・PC-E200系・PC-G813・PC-G815のROMイメージ（16KBの頁を並べたもの。先頭に64バイトのRAM初期値が付いていてもよい）を選択してください。","Choose a PC-G850, PC-E200 series, PC-G813 or PC-G815 ROM image (16KB pages in order, optionally with the 64-byte RAM image in front).");
    static string E500Rom=>L.T("これは PC-E500 シリーズ（PC-E500・PC-E650・PC-1490U など）の ROM のようです。このエミュレータは PC-G850 シリーズ（PC-G850・PC-E200・PC-G813・PC-G815 など）用です。",
        "This looks like a ROM of the PC-E500 series (PC-E500, PC-E650, PC-1490U ...). This emulator is for the PC-G850 series (PC-G850, PC-E200, PC-G813, PC-G815 ...).");
    // A PC-E500 series ROM is 256KB or 384KB (16 bytes more with a header), the same size as
    // a PC-G802/G813/G815 one without its 64 bytes; it ends in the SC62015's two vectors
    // (3 bytes each, low first) into 0Fxxxxh, which no ROM of this series does.
    // PC-E500 系の ROM は 256KB か 384KB（ヘッダー付きは 16 バイト多い）で、64 バイトのない G802・G813・G815 の ROM と同じ大きさ。
    // 末尾が SC62015 の2つの飛び先（3 バイトずつ、下位が先）で 0Fxxxxh を指す。この系統の ROM にこの形はない。
    /// <summary>PC-E500 シリーズの ROM か（大きさと、末尾の飛び先で見分ける）。</summary>
    internal static bool IsE500Rom(byte[] rom)=>rom.Length is 0x40000 or 0x60000 or 0x40010 or 0x60010 && rom[^1]==0x0f && rom[^4]==0x0f;
    /// <summary>ROM を読み込み、ネイティブの本体を作る（電源を入れた状態）。</summary>
    /// <param name="path">ROM ファイル</param>
    /// <exception cref="InvalidDataException">ROM の大きさ・形式が正しくない</exception>
    internal Core(string path) {
        // One page of a split ROM (g800's rom00.bin ...) opens the pages of its folder, joined.
        // 分割された ROM の1枚（g800 の rom00.bin など）なら、そのフォルダの頁をつないだものを開く。
        if(SplitRom.IsPart(path) && SplitRom.Join(Path.GetDirectoryName(Path.GetFullPath(path))!) is string joined)path=joined;
        long length=new FileInfo(path).Length;
        if(length is 0x40000 or 0x60000 or 0x40010 or 0x60010 && IsE500Rom(File.ReadAllBytes(path)))throw new InvalidDataException(E500Rom);
        if(length>64*0x4000+64 || length<0x4000 || length%0x4000 is not (0 or 64))throw new InvalidDataException(WrongRom);
        var rom=File.ReadAllBytes(path);
        Family=FamilyOfRom(rom);
        handle=Native.g850_create(rom,rom.Length,Family switch {PocketLayout.Family.G850=>0,PocketLayout.Family.G815=>2,_=>1});
        SuggestedAppearance=Family switch {
            PocketLayout.Family.G813=>"PC-G813",PocketLayout.Family.G815=>"PC-G815",
            PocketLayout.Family.E200=>rom.Length/0x4000>8?"PC-G802":rom.AsSpan().IndexOf("PC-E220"u8)>=0?"PC-E220":null,
            _=>null};
        if(handle==IntPtr.Zero)throw new InvalidDataException(WrongRom);
        BasicKey=rom.AsSpan().IndexOf("<CAL>"u8)>=0?"TEXT":"BASIC";
        HasBuiltinC=rom.AsSpan().IndexOf("*** C ***"u8)>=0;HasAssembler=rom.AsSpan().IndexOf("ASSEMBLER"u8)>=0;
        RomPath=Path.GetFullPath(path);Hash=Convert.ToHexString(SHA256.HashData(rom));
        RomBanks=Native.g850_rom_banks(Handle);ClockHz=(int)Native.g850_clock(Handle);
        textDecoder=new LcdTextDecoder(rom,Native.g850_lcd_height(Handle)/8);
        Basic=new BasicImage(rom);
    }
    /// <summary>CPU を指定のサイクル数だけ実行する。</summary>
    /// <remarks>CE-126P の印字があれば、<see cref="Paper"/> に移す。</remarks>
    internal void Run(int cycles) {
        Native.g850_run(Handle,cycles);
        if(Paper is null)return;
        int n;while((n=Native.g850_printer_read(Handle,printed,printed.Length))>0)Paper.Feed(printed.AsSpan(0,n));
    }
    readonly byte[] printed=new byte[4096];
    /// <summary>CE-126P の紙（印字の行き先。null なら印字はコアに残る）。</summary>
    internal PrinterPaper? Paper {get;set;}
    /// <summary>CE-126P を 11 ピンにつないでいるか。端子は 1 つなので、SIO に PC をつないでいる間は応えない。</summary>
    internal bool PrinterConnected {get=>Native.g850_printer_status(Handle)!=0;set=>Native.g850_printer_connect(Handle,value?1:0);}
    // KEYOPT's bit 1 is the ROM's own switch: set, the time-out of a key wait switches nothing off (pc-g850_tools
    // docs/analysis/10_WORK_AREA.md, 78F0h). It is in RAM, so a memory clear puts it back.
    // 78F0h（KEYOPT）の bit 1 は ROM の持つ設定で、1 なら自動電源 OFF をしない。RAM にあるので、メモリの消去で戻る。
    const int KeyOption=0x78f0;const byte NoAutoOff=2;
    /// <summary>本体の自動電源 OFF を働かせるか（電源 OFF 中は書いても変えない）。</summary>
    internal bool AutoPowerOff {
        get=>(Dump(KeyOption,1)[0]&NoAutoOff)==0;
        set {if(value!=AutoPowerOff && !Off)Write(KeyOption,[(byte)(Dump(KeyOption,1)[0]^NoAutoOff)]);}
    }
    /// <summary>LCD のドットを Pixels に、点いていた時間の割合を Duty に、走査で選ばれたときに点いていた割合を Scan に読み直す。</summary>
    internal void Refresh() {Native.g850_pixels(Handle,Pixels);Native.g850_pixels_duty(Handle,Duty);Native.g850_pixels_scan(Handle,Scan);}
    /// <summary>表示シンボルのビット（LcdGlass.Legends の Bit の順）。</summary>
    internal uint Symbols=>Native.g850_symbols(Handle);
    /// <summary>電源が切れているか。</summary>
    internal bool Off=>(Native.g850_status(Handle)&1)!=0;
    /// <summary>メモリを読む（今の ROM の頁の割り当てで。I/O には触れない、デバッガ用）。</summary>
    internal byte[] Dump(int address,int length) {
        var data=new byte[length];
        if(Native.g850_dump(Handle,address,data,length)==0)throw new ArgumentOutOfRangeException(nameof(address),L.T("アドレスが範囲外です。","Address out of range."));
        return data;
    }
    /// <summary>RAM（0000〜7FFF）に書く（デバッガ用）。</summary>
    /// <exception cref="InvalidOperationException">RAM 以外を含む</exception>
    internal void Write(int address,byte[] data) {
        if(data.Length==0)return;
        if(Native.g850_write(Handle,address,data,data.Length)==0)
            throw new InvalidOperationException(L.T($"{address:X4}-{address+data.Length-1:X4} はRAM（0000-7FFF）の外を含むため書き込めません。",$"{address:X4}-{address+data.Length-1:X4} reaches outside RAM (0000-7FFF) and cannot be written."));
    }
    /// <summary>起動からの CPU のサイクル数。</summary>
    internal ulong Cycles=>Native.g850_cycles(Handle);
    /// <summary>CPU のレジスタの値（id は api.cpp / g850.cpp の Machine::reg の番号）。</summary>
    internal uint Register(int id)=>Native.g850_reg(Handle,id);
    /// <summary>LCD の表示を、ROM のフォントと照らして文字列（24桁×6行、E200 系は 24桁×4行）に読み取る。</summary>
    internal string ScreenText() {Native.g850_pixels(Handle,Pixels);return textDecoder.Decode(Pixels);}
    /// <summary>キーを押す・離す（code は Keyboard.Codes の値）。</summary>
    internal void Key(int code,bool down)=>Native.g850_key(Handle,code,down?1:0);
    /// <summary>すべてのキーを離す。</summary>
    internal void Release()=>Native.g850_release_keys(Handle);
    /// <summary>RESET ボタン（RAM は残る）。</summary>
    internal void Reset(){Native.g850_reset(Handle);Generation++;}
    // The same Core can become another machine (a state loaded, the RAM read back, a reset): what was asked
    // about the machine before is not done to it after (ProgramLoader).
    // 同じ Core でも中身が別の本体になることがある（状態・RAM の読み込み、リセット）。その前に質問で決めたことは、あとの本体にはしない（ProgramLoader）。
    /// <summary>中身が替わるたび（状態・RAM の読み込み、リセット）に増える数。</summary>
    internal int Generation {get;private set;}
    /// <summary>11 ピンの SIO に PC をつないでいるか（どの系統も。src/native/sio.h）。</summary>
    internal bool SioConnected {
        get=>(Native.g850_sio_status(Handle)&1)!=0;
        set{if(Native.g850_sio_connect(Handle,value?1:0)==0 && value)throw new InvalidOperationException(L.T("11 ピンの SIO につなげませんでした。","Could not plug in the 11-pin SIO."));}
    }
    /// <summary>SIO で本体へ送るバイトを待ち行列に入れる（入れた数）。</summary>
    internal int SioSend(byte[] data)=>data.Length==0?0:Native.g850_sio_send(Handle,data,data.Length);
    /// <summary>本体が SIO で送ったバイトを取り出す。</summary>
    internal byte[] SioReceive() {
        var all=new List<byte>();var buffer=new byte[4096];int n;
        while((n=Native.g850_sio_receive(Handle,buffer,buffer.Length))>0)all.AddRange(buffer.AsSpan(0,n));
        return all.ToArray();
    }
    /// <summary>まだ本体へ送っていないバイトの数。</summary>
    internal int SioPending=>Native.g850_sio_pending(Handle);
    /// <summary>本体がバイトを送っている、または本体へ送っている途中か。</summary>
    internal bool SioBusy=>(Native.g850_sio_status(Handle)&6)!=0;
    /// <summary>形の合わなかった（ストップビットがスペースだった）回数。</summary>
    internal int SioErrors=>Native.g850_sio_errors(Handle);
    /// <summary>まだ本体へ送っていないバイトを捨てる。</summary>
    internal void SioClear()=>Native.g850_sio_clear(Handle);
    const int CurrentVersion=1;
    /// <summary>状態を保存する（一時ファイルに書いてから置き換える）。</summary>
    internal void Save(string path)=>WriteState(path,Hash,Snapshot());
    /// <summary>自動保存の状態ファイルとその中身（変わったかは、時間とともに進むだけの欄を除いて比べる）。</summary>
    internal PersistentWriter.Item StateItem(string path) {
        byte[] key=new byte[Native.g850_state_size(Handle)];
        if(Native.g850_save_timeless(Handle,key,key.Length)==0)throw new InvalidOperationException(L.T("状態を取り出せませんでした。","Could not take the state."));
        return new(path,Snapshot(),Hash,key);
    }
    /// <summary>今の状態を取り出す（RAM を含む）。</summary>
    internal byte[] Snapshot() {
        byte[] data=new byte[Native.g850_state_size(Handle)];
        if(Native.g850_save(Handle,data,data.Length)==0)throw new InvalidOperationException(L.T("状態を取り出せませんでした。","Could not take the state."));
        return data;
    }
    /// <summary>取り出した状態を状態ファイルに書く（どのスレッドからでもよい）。</summary>
    /// <returns>書いたファイルの更新時刻（UTC）</returns>
    internal static DateTime WriteState(string path,string romHash,byte[] data) {
        var json=JsonSerializer.SerializeToUtf8Bytes(new SavedState(CurrentVersion,romHash,Convert.ToHexString(SHA256.HashData(data)),data));
        return AtomicFile.Write(path,json);
    }
    /// <summary>状態を読み込む。</summary>
    /// <exception cref="InvalidDataException">ファイルが不正、ROM が違う、または知らない形式</exception>
    internal void Load(string path) {
        if(new FileInfo(path).Length>2000000)throw new InvalidDataException(L.T("保存ファイルのサイズが不正です。","The state file has an invalid size."));
        var state=JsonSerializer.Deserialize<SavedState>(File.ReadAllText(path));
        if(state is not null && state.Version>CurrentVersion)
            throw new InvalidDataException(L.T("保存ファイルは新しいバージョンのエミュレータで作られています。","The state file was made by a newer version of the emulator."));
        if(state is null || state.Version<1 || state.RomSha256!=Hash || state.Data is null ||
           state.DataSha256!=Convert.ToHexString(SHA256.HashData(state.Data)) ||
           Native.g850_load(Handle,state.Data,state.Data.Length)==0)
            throw new InvalidDataException(L.T("保存ファイルが不正、またはROMが異なります。","The state file is invalid or belongs to another ROM."));
        Generation++;
        Refresh();
    }
    /// <summary>内蔵 RAM を保存するファイル。</summary>
    internal static string InternalFile(string directory)=>Path.Combine(directory,"internal-32KB.ram");
    /// <summary>内蔵 RAM をファイルから読む（ファイルがなければ何もしない）。</summary>
    internal void LoadMemory(string directory) {
        string path=InternalFile(directory);
        if(!File.Exists(path))return;
        var data=File.ReadAllBytes(path);
        if(data.Length!=InternalKB*1024 || Native.g850_memory(Handle,data,data.Length,1)==0)
            throw new InvalidDataException(L.T("RAM保存ファイルのサイズが不正です: ","The RAM file has an invalid size: ")+path);
        Generation++;
    }
    /// <summary>内蔵 RAM のファイルとその中身。</summary>
    internal PersistentWriter.Item InternalItem(string directory)=>new(InternalFile(directory),InternalImage());
    /// <summary>内蔵 RAM の今の中身。</summary>
    internal byte[] InternalImage() {var data=new byte[InternalKB*1024];Native.g850_memory(Handle,data,data.Length,0);return data;}
    /// <summary>ネイティブの本体を破棄する。</summary>
    public void Dispose() {if(handle!=IntPtr.Zero) {Native.g850_destroy(handle);handle=IntPtr.Zero;}}
}

// The machine's contents are taken on the UI thread (a copy that costs well under a
// millisecond) and written on another; writes never overlap, and a file whose bytes
// are what was last written there is left alone.
/// <summary>内蔵 RAM・状態のファイルを書く（裏のスレッドでも、その場でも）。</summary>
internal sealed class PersistentWriter {
    /// <summary>書くもの：ファイル、中身、状態ファイルなら ROM の SHA-256（RAM なら null）、変わったかを比べる中身（null なら Data）。</summary>
    internal readonly record struct Item(string Path,byte[] Data,string? RomHash=null,byte[]? Key=null);
    Task pending=Task.CompletedTask;
    readonly Dictionary<string,(byte[] Data,DateTime Time)> written=new(StringComparer.OrdinalIgnoreCase);
    volatile Exception? failure;
    internal bool Busy=>!pending.IsCompleted;
    /// <summary>裏で書き始める（前の書き込みが終わっていなければ何もしない）。</summary>
    internal bool Start(IReadOnlyList<Item> items) {
        if(Busy)return false;
        pending=Task.Run(()=>{
            try {Write(items);failure=null;}
            catch(Exception ex) {failure=ex;}
        });
        return true;
    }
    /// <summary>裏の書き込みが終わるのを待ってから、その場で書く（失敗は例外）。</summary>
    internal void WriteNow(IReadOnlyList<Item> items) {Wait();Write(items);failure=null;}
    internal void Wait()=>pending.Wait();
    /// <summary>最後の書き込みが失敗していれば、その理由。</summary>
    internal Exception? Failure=>failure;
    // A state counts as the same when only the cycle counts differ (Key is the state with
    // them zeroed; a machine left off would rewrite it every 5 s).
    // サイクル数だけが違う状態は同じとみなす（Key はそれらを 0 にした状態。しないと、電源 OFF のままでも 5 秒ごとに書き直す）。
    void Write(IReadOnlyList<Item> items) {
        foreach(var item in items) {
            lock(written) {
                if(written.TryGetValue(item.Path,out var last) && File.Exists(item.Path) && File.GetLastWriteTimeUtc(item.Path)==last.Time &&
                   last.Data.AsSpan().SequenceEqual(item.Key??item.Data))continue;
            }
            var time=item.RomHash is null?AtomicFile.Write(item.Path,item.Data):Core.WriteState(item.Path,item.RomHash,item.Data);
            lock(written)written[item.Path]=(item.Key??item.Data,time);
        }
    }
}

/// <summary>ファイルを一時ファイル経由で置き換える（書き込みの途中で失敗しても元のファイルは壊れない）。</summary>
internal static class AtomicFile {
    /// <summary>bytes を path に書く。フォルダがなければ作る。</summary>
    /// <returns>書いたファイルの更新時刻（UTC）</returns>
    internal static DateTime Write(string path,byte[] bytes) {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        // The bytes reach the disk before the rename: otherwise a power cut just after it can
        // leave the new name on a file whose data was never written (zeros).
        // 名前を変える前に中身をディスクまで書き切る（しないと、直後の停電で、中身の書かれていないファイル（0 ばかり）が新しい名前で残ることがある）。
        try {
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){stream.Write(bytes);stream.Flush(true);}
            var time=File.GetLastWriteTimeUtc(temp);File.Move(temp,path,true);return time;
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
