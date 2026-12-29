// SPDX-License-Identifier: GPL-2.0-or-later
// src/ui/GraphicLogo.cs builds the GRAPHIC logo as a GDI+ GraphicsPath, which .NET has on Windows
// only. This program compiles that file as it is, against this small stand-in (found before the
// System.Drawing type, for being in PokeCom) that keeps the
// polygons it is given, and draws them with Avalonia (PocketView): the logo's outline stays in one
// place for both programs.
// src/ui/GraphicLogo.cs は GRAPHIC のロゴを GDI+ の GraphicsPath で作るが、.NET の GDI+ は Windows にしかない。
// このプログラムでは、そのファイルをそのまま、渡された多角形を持っておくだけの代わりの型（PokeCom にあるので、System.Drawing の型より先に使われる）でコンパイルし、
// Avalonia で描く（PocketView）。ロゴの輪郭は両方のプログラムで 1 か所のまま。
using System.Drawing;
namespace PokeCom;

/// <summary>塗り方（交互塗りだけを使う）。</summary>
internal enum FillMode {Alternate,Winding}

/// <summary>GraphicLogo.Build のための GraphicsPath の代わり：足された多角形を持つだけ。</summary>
internal sealed class GraphicsPath(FillMode mode=FillMode.Alternate) : IDisposable
{
    /// <summary>塗り方。</summary>
    internal FillMode Mode {get;}=mode;
    /// <summary>足された多角形（点の並び）。</summary>
    internal List<PointF[]> Polygons {get;}=[];
    /// <summary>多角形を足す。</summary>
    public void AddPolygon(PointF[] points)=>Polygons.Add(points);
    public void Dispose(){}
}
