// SPDX-License-Identifier: GPL-2.0-or-later
namespace PokeCom;

/// <summary>メモリの領域の種類（色分けと、書き換えできるかの判断に使う）。</summary>
internal enum MemoryKind {Unmapped,Ram,Rom}

/// <summary>Z80 の 64KB の番地がどの領域か（RAM・ROM の頁 0・切り替わる ROM の頁）を答える。</summary>
internal static class MemoryMap
{
    /// <summary>アドレスの領域の種類。</summary>
    internal static MemoryKind Kind(Core core,int a)=>a<0x8000?MemoryKind.Ram:MemoryKind.Rom;
    /// <summary>アドレスの領域の名前（表示用）。</summary>
    internal static string Name(Core core,int a) {
        if(a<0x8000)return L.T("RAM 32KB","RAM 32KB");
        if(a<0xc000)return L.T("ROM 頁0","ROM bank 0");
        int bank=(int)core.Register(18);
        return L.T($"ROM 頁{bank}（切り替え）",$"ROM bank {bank} (switched)");
    }
}
