// SPDX-License-Identifier: GPL-2.0-or-later
namespace PokeCom;

/// <summary>本体のキーの名前とキーコード（g800 のキー番号）、PC の文字との対応。</summary>
internal static partial class Keyboard
{
    // The key numbers of g800 (GKEY_*): 1-80 are the matrix, 81 is ON/BREAK, 82 is SHIFT.
    // The index in this list is the code (0 is unused).
    /// <summary>キーの名前（添字がキーコード。g800 の GKEY_* の順。0 は使わない）。</summary>
    internal static readonly string[] Names=[
        "",
        "OFF","Q","W","E","R","T","Y","U","A","S","D","F","G","H","J","K",
        "Z","X","C","V","B","N","M",",","BASIC","TEXT","CAPS","KANA","TAB","SPACE",
        "DOWN","UP","LEFT","RIGHT","ANS","0",".","=","+","ENTER","L",";",
        "CONST","1","2","3","-","M+","I","O","INS","4","5","6","*","R-CM",
        "P","BS","PI","7","8","9","/",")","NPR","DEG","SQRT","x²","^",
        "(","1/x","MDF","2ndF","SIN","COS","LN","LOG","TAN","FSE","CLS","ON/BRK","SHIFT"
    ];
    /// <summary>キーの名前からキーコードを引く表。</summary>
    internal static readonly Dictionary<string,int> Codes=Names.Select((s,i)=>(s,i)).Where(x=>x.s!="").ToDictionary(x=>x.s,x=>x.i);
    /// <summary>開いている ROM が = を SHIFT+L で打つものか（PC-E200・E220。画面のあるエミュレータが ROM を開くときに Core.EqualsOnL から決める）。</summary>
    internal static bool EqualsOnL;
    /// <summary>開いている ROM が ^ を G850 の √ の位置で打つものか（PC-E220。Core.PowerOnSqrt から決める）。</summary>
    internal static bool PowerOnSqrt;
    /// <summary>キーコードの名前。</summary>
    internal static string Name(int code)=>code>0 && code<Names.Length?Names[code]:"";
    // SHIFT with these keys types the character printed above them on the case.
    /// <summary>SHIFT を押して入力する文字と、その元のキーの対応。</summary>
    internal static readonly Dictionary<char,string> Shifted=new() {
        ['!']="Q",['\"']="W",['#']="E",['$']="R",['%']="T",['&']="Y",['\'']="U",
        ['<']="I",['>']="O",['@']="P",['[']="A",[']']="S",['{']="D",['}']="F",
        ['\\']="G",['|']="H",['~']="J",['_']="K",[':']=";",['?']=",",
        ['¥']="G",['¦']="H"
    };
}
