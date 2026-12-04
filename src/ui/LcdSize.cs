// SPDX-License-Identifier: GPL-2.0-or-later
namespace PokeCom;

/// <summary>
/// LCD のドットの数。配列はいつも 144×48（W×H）で持ち、見せる行数（Rows）が系統で違う：
/// G850 系は 144×48、E200 系と G813 は 5×7 の字の升 24×4 を 6×8 の升に置いた 144×32（升の右1列・下1行は字の間で、ドットが無い）。
/// </summary>
internal static class LcdSize
{
    internal const int W=144,H=48;
    /// <summary>見せるドットの行数（G850 系は 48、E200 系・G813・G815 は 32）。</summary>
    internal static int Rows=>PocketLayout.CharLcd?32:48;
    /// <summary>字の間でドットの無い所か（E200 系・G813 の本体（G803・G805・G820 も）の、升の右1列・下1行。G815 は行間・字間なしにドットが並ぶ）。</summary>
    internal static bool Gap(int x,int y)=>PocketLayout.Kind is PocketLayout.Family.E200 or PocketLayout.Family.G813 && (x%6==5 || y%8==7);
}
