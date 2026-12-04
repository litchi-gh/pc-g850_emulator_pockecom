// SPDX-License-Identifier: GPL-2.0-or-later
using System.Drawing;

namespace PokeCom;

/// <summary>LCD のガラスの色と表示シンボル（描き方は各プログラムが持つ）。</summary>
internal static class LcdGlass
{
    /// <summary>コントラストの既定値（0〜100）。</summary>
    internal const int DefaultContrast=50;
    // Glass is the bare LCD colour, for legends cut out of a segment (BATT, M).
    internal static readonly Color Ink=Color.FromArgb(38,46,40),Ghost=Color.FromArgb(160,172,145),Glass=Color.FromArgb(188,208,176);
    // Measured on a close-up of a PC-G850VS's glass (pixels, the glass from 155,495 to 1490,905),
    // and laid on the glass in PocketLayout by the same fractions.
    // PC-G850VS のガラスの接写（画素。ガラスは 155,495〜1490,905）で測り、PocketLayout のガラスに同じ割合で置く。
    static readonly (string Name,float Left,float Right,float Middle,int Bit,bool Boxed)[] Measured=[
        ("RUN",1338,1385,541,0,false),("PRO",1388,1445,541,1,false),
        ("TEXT",1340,1408,577,2,false),
        ("CASL",1342,1408,612,3,false),
        ("STAT",1342,1405,647,4,false),
        ("2ndF",1343,1412,683,5,false),("M",1426,1446,683,9,true),
        ("CAPS",1345,1418,717,6,false),
        ("カナ",1345,1405,752,7,false),("小",1410,1440,752,8,false),
        ("DE",1345,1378,788,10,false),("G",1380,1402,788,11,false),("RAD",1404,1455,788,12,false),
        ("CONST",1348,1420,823,13,false),
        ("PRINT",1348,1430,858,14,false),
        ("BUSY",188,258,852,15,false),("BATT",192,268,885,16,true),
    ];
    /// <summary>表示シンボルの大文字の高さ（仮想の座標）。</summary>
    internal static float Cap=>PocketLayout.Kind switch {PocketLayout.Family.E200=>PocketLayout.L(7.75f),PocketLayout.Family.G813=>PocketLayout.L(10),PocketLayout.Family.G815=>PocketLayout.L(10),_=>PocketLayout.LcdRegion().Height*0.05f};
    /// <summary>
    /// 表示シンボルの一覧：名前、インクの左右の端と段の中心（仮想の座標）、
    /// 点灯のビット（g850.cpp の symbols_ の順）、塗った四角に抜いた文字か。系統（PocketLayout.E200）で違う。
    /// </summary>
    internal static (string Name,float Left,float Right,float Middle,int Bit,bool Boxed)[] Legends=>PocketLayout.Kind switch {
        PocketLayout.Family.E200=>e200Legends.Value,PocketLayout.Family.G813=>g813Legends.Value,PocketLayout.Family.G815=>g815Legends.Value,_=>g850Legends.Value};
    // The PC-G815, measured on its photo (the row above at y 670, below at 822).
    // PC-G815（写真で測った。上の段は y 670、下の段は y 822）。
    static readonly (string Name,float Left,float Right,bool Above,int Bit,bool Boxed)[] G815Measured=[
        ("BUSY",290,332,true,15,false),("CAPS",372,412,true,6,false),("カナ",442,460,true,7,false),("小",505,515,true,8,false),
        ("2ndF",599,633,true,5,false),("DE",655,673,true,10,false),("G",673,683,true,11,false),("RAD",683,715,true,12,false),
        ("CONST",734,785,true,13,false),("M",829,839,true,9,true),("E",908,916,true,17,false),("BATT",937,963,true,16,true),
        ("RUN",360,390,false,0,false),("PRO",412,443,false,1,false),("CASL",458,497,false,3,false),("TEXT",530,570,false,2,false),
        ("STAT",788,825,false,4,false),("PRINT",856,900,false,14,false),
    ];
    static readonly Lazy<(string,float,float,float,int,bool)[]> g815Legends=new(()=>G815Measured.Select(c=>{
        static float X(float px)=>(px-102.4f)*0.537f;
        static float Y(float py)=>(py-472.4f)*0.537f;
        return (c.Name,X(c.Left),X(c.Right),Y(c.Above?670:822),c.Bit,c.Boxed);
    }).ToArray());
    // The PC-G813, measured on close-ups of its glass (pixels of the whole photo: the row above at y 642,
    // below at 805; DEGRAD is DE, G and RAD, lit apart).
    // PC-G813：ガラスの接写で測った（全体の写真の画素。上の段は y 642、下の段は y 805。DEGRAD は DE・G・RAD を別々に点ける）。
    static readonly (string Name,float Left,float Right,bool Above,int Bit,bool Boxed)[] G813Measured=[
        ("BUSY",185,228,true,15,false),("CAPS",275,320,true,6,false),("カナ",352,372,true,7,false),("小",422,432,true,8,false),
        ("2ndF",525,563,true,5,false),("DE",587,605,true,10,false),("G",605,615,true,11,false),("RAD",615,652,true,12,false),
        ("CONST",673,728,true,13,false),("M",780,790,true,9,true),("E",863,871,true,17,false),("BATT",897,926,true,16,true),
        ("RUN",244,278,false,0,false),("PRO",305,340,false,1,false),("CASL",372,415,false,3,false),("TEXT",451,493,false,2,false),
        ("STAT",733,772,false,4,false),("PRINT",822,868,false,14,false),
    ];
    static readonly Lazy<(string,float,float,float,int,bool)[]> g813Legends=new(()=>G813Measured.Select(c=>{
        static float X(float px)=>(px+6.1f)*0.489f;
        static float Y(float py)=>(py-411.9f)*0.489f;
        return (c.Name,X(c.Left),X(c.Right),Y(c.Above?642:805),c.Bit,c.Boxed);
    }).ToArray());
    static readonly Lazy<(string,float,float,float,int,bool)[]> g850Legends=new(()=>Measured.Select(m=>{
        var g=G850Glass;
        float X(float px)=>g.X+(px-155)/1335f*g.Width;
        return (m.Name,X(m.Left),X(m.Right),g.Y+(m.Middle-495)/410f*g.Height,m.Bit,m.Boxed);
    }).ToArray());
    /// <summary>G850 系のガラスの範囲（PocketLayout の G850 の値。系統を切り替えても変わらない）。</summary>
    static RectangleF G850Glass=>new((155-84)*0.77f,(139-40)*0.77f,527*0.77f,155*0.77f);
    // The E200 series: the same glass as the PC-G813's (the photos of a PC-E200 show CAPS and DEG above,
    // RUN below, where the G813 has them), so the G813's places, measured in character cells, are laid on
    // the PC-E220 photo's cells (the first at x 173, 24.5 pixels a cell; the row above at y 189, below at 317).
    // E200 系：PC-G813 と同じガラス（PC-E200 の写真でも CAPS・DEG が上、RUN が下の、G813 と同じ所にある）。G813 で測った位置を
    // 字の升の単位にして、PC-E220 の写真の升に置く（升 0 が x 173、1升 24.5 画素。上の段は y 189、下は 317）。
    static (string Name,float Cell,float Cells,bool Above,int Bit,bool Boxed)[] E200Cells=>
        G813Measured.Select(m=>(m.Name,(m.Left-175)/31.6f,(m.Right-m.Left)/31.6f,m.Above,m.Bit,m.Boxed)).ToArray();
    static readonly Lazy<(string,float,float,float,int,bool)[]> e200Legends=new(()=>E200Cells.Select(c=>{
        static float X(float px)=>(px-23.4f)*0.651f;
        static float Y(float py)=>(py-17.4f)*0.651f;
        float left=173+c.Cell*24.5f;
        return (c.Name,X(left),X(left+c.Cells*24.5f),Y(c.Above?189:317),c.Bit,c.Boxed);
    }).ToArray());
    // The bare glass the ink fades into at the lowest contrast, and the black
    // it all turns at the highest.
    static readonly Color Bare=Color.FromArgb(184,196,163),Darkest=Color.FromArgb(6,9,6);
    // One knob for the whole glass, as on the real unit: what is on, the dots
    // that are off and the legends that are off all darken and fade together.
    // 実機と同じく、1つのつまみでガラス全体の濃さが変わる。点灯した所、消えたドット、消えた表示シンボルが一緒に動く。
    /// <summary>コントラストに応じた、点灯した所の色、消えたドットの色（透明度つき）、消えた表示シンボルの色。</summary>
    internal static (Color Lit,Color Unlit,Color Off) Colors(int contrast,bool showDotLines) {
        static Color Mix(Color a,Color b,float t)=>Color.FromArgb((int)MathF.Round(a.R+(b.R-a.R)*t),(int)MathF.Round(a.G+(b.G-a.G)*t),(int)MathF.Round(a.B+(b.B-a.B)*t));
        float c=contrast/(float)DefaultContrast;
        Color lit=c<=1?Mix(Bare,Ink,0.25f+0.75f*c):Mix(Ink,Darkest,c-1);
        float over=Math.Clamp((contrast-60)/40f,0,1);over*=over;
        float unlit=(showDotLines?0.07f:0)*(1-over)+over;
        Color off=contrast<=DefaultContrast?Mix(Bare,Ghost,Math.Clamp((contrast-10)/40f,0,1)):Mix(Ghost,lit,over);
        return (lit,Color.FromArgb((int)MathF.Round(unlit*255),lit),off);
    }
}
