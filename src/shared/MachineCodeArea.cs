// SPDX-License-Identifier: GPL-2.0-or-later
// Made after PockeCom_PC-E500/Emulator/src/shared/MachineCodeArea.cs (2026-12-02): the PC-G850 series takes
// its machine-code area with the monitor's USER instead of an IOCS call.
namespace PokeCom;

// The machine-code area runs from 0100h up to [7FFEh]-1; nothing is taken after a memory clear
// ([7FFEh] = 0100h). The monitor's USER sets its end: MON, then USERxxxx with the last address
// (USER00FF gives it back), and the ROM moves the files, TEXT and the BASIC program up or down by
// the change; a request it cannot meet is a MEMORY ERROR (pc-g850_tools docs/analysis/11_MACHINE_CODE.md
// §11.2, user's guide p.130). The BASIC key then brings BASIC back.
// 機械語の領域は 0100h〜[7FFEh]-1（メモリを消した直後は無し、[7FFEh] = 0100h）。モニタの USER で終わりを決める
// （MON、USERxxxx。USER00FF で返す）。ROM はファイル・TEXT・BASIC を変えた分だけずらす。合わないときは MEMORY ERROR（解析資料 11 章）。
// The PC-E200 series, G813 and G815 keep the same pointers (7FFEh, 79E3h, 79FCh; seen on their ROMs with
// USER02FF), but their variables run down from 7800h, not 7700h: [79FCh] is 7800h after a memory clear,
// and FRE gives [79FCh] - [79E3h] - 1 there too (30435 on the G802, G813 and G815).
// PC-E200 系・G813・G815 もポインタは同じ（7FFEh、79E3h、79FCh。各 ROM で USER02FF を打って確かめた）。ただし変数は 7700h でなく
// 7800h から下に置く（メモリを消した直後の [79FCh] は 7800h。FRE もそこから [79FCh] − [79E3h] − 1。G802・G813・G815 で 30435）。
/// <summary>機械語の領域（モニタの USER）の大きさを読む・決める。</summary>
internal static class MachineCodeArea
{
    const int Pointer=0x7ffe,Bottom=0x100,BasicEnd=0x79e3,VariableBottom=0x79fc;
    /// <summary>変数の置き場のいちばん上（この番地の手前まで）。PC-G850 系は 7700h、ほかは 7800h。</summary>
    internal static int VariableTop(Core core)=>VariableTop(core.Family==PocketLayout.Family.G850);
    /// <summary>変数の置き場のいちばん上（g850 は PC-G850 系か）。</summary>
    internal static int VariableTop(bool g850)=>g850?0x7700:0x7800;
    /// <summary>空きのうち、BASIC が動くために残しておく大きさ。</summary>
    internal const int Margin=0x100;
    static int Word(Core core,int at){var b=core.Dump(at,2);return b[0]|b[1]<<8;}
    /// <summary>機械語の領域の終わり（この番地の手前まで。確保していなければ 0100h）。</summary>
    internal static int End(Core core)=>Word(core,Pointer);
    /// <summary>今の機械語の領域（0100h からの大きさ。ポインタが読めなければ null）。</summary>
    internal static (int Start,int Size)? Read(Core core) {
        int end=End(core);
        if(end<Bottom || end>VariableTop(core))return null;
        return (Bottom,end-Bottom);
    }
    /// <summary>BASIC の空き（[79FCh] − [79E3h] − 1。FRE と同じ値。読めなければ -1）。</summary>
    internal static int FreeBytes(Core core) {
        int end=Word(core,BasicEnd),variables=Word(core,VariableBottom);
        return end<Bottom || variables>VariableTop(core) || variables<=end?-1:variables-end-1;
    }
    // Room is left for BASIC to work in: the ROM refuses a request it cannot meet, but one that leaves
    // nothing would stop BASIC instead.
    /// <summary>機械語の領域にできるいちばん大きい値（今の大きさと空きから、BASIC の分を残して 10h 単位に）。</summary>
    internal static int Largest(int current,int free)=>Math.Max(current,(current+free-Margin)/0x10*0x10);
    /// <summary>機械語の領域を size バイトにするとき、モニタで打つもの（MON と USER の 2 行）。</summary>
    internal static string Command(int size)=>$"MON\nUSER{Bottom+size-1:X4}\n";
}
