// SPDX-License-Identifier: GPL-2.0-or-later
using System.Drawing;

namespace PokeCom;

/// <summary>
/// 本体の絵の配置：キーの位置と印字、LCD の範囲。座標は高さ400の仮想の座標（幅は系統ごと、CanvasWidth）。
/// 位置は真上から撮った写真の画素で書き、P・X・Y で仮想の座標にする。
/// G850 系（G850・G850S・G850V・G850VS）は PC-G850V の写真（幅1200）、E200 系（E200・E220）は PC-E220 の写真（幅1376）、
/// PC-G813・PC-G815 はそれぞれの写真（幅1695）で測った。
/// 系統の中ではキーの並びが同じで、違うのは本体の色と印字だけ。
/// </summary>
internal static class PocketLayout
{
    /// <summary>画面のキー1つ。</summary>
    /// <param name="Id">キーの名前（Keyboard.Codes のキー。キーの番号は系統で共通なので、G850 の名前を使う）</param>
    /// <param name="Label">キートップの文字</param>
    /// <param name="Bounds">位置と大きさ（仮想の座標）</param>
    /// <param name="Shift">キーの上の金色の印字</param>
    /// <param name="Extra">使わない</param>
    /// <param name="Style">形と色の種類（0 ふつう、1 BASIC、2 橙（2ndF・SHIFT）、3 TEXT、4 ↵、5 CLS、6 テンキー、7 RESET 穴、8 SPACE、9 カーソル、
    /// 10 灰色（E200 系）、11 緑（E200 系）、12 青（E200 の R·CM・M+）、13 黒（E200 系の文字キー）、14 枠つきの金色の印字の灰色キー（E200 系の MDF・)）</param>
    /// <param name="Lower">キーの上の白い印字（BREAK・小文字・RESET・DEL など）</param>
    /// <param name="Minor">使わない</param>
    internal readonly record struct Key(string Id,string Label,RectangleF Bounds,string Shift="",string Extra="",int Style=0,string Lower="",string Minor="");
    /// <summary>本体の絵の系統：PC-G850 系、PC-E200 系（E200・E220・G802）、PC-G813、PC-G815。</summary>
    internal enum Family {G850,E200,G813,G815}
    /// <summary>今の系統。</summary>
    internal static Family Kind {get;private set;}
    /// <summary>E200 系（PC-E200・PC-E220）の絵か。</summary>
    internal static bool E200=>Kind==Family.E200;
    /// <summary>PC-G813 の絵か。</summary>
    internal static bool G813=>Kind==Family.G813;
    /// <summary>PC-G815 の絵か。</summary>
    internal static bool G815=>Kind==Family.G815;
    /// <summary>G815 の本体で描くか（PC-G815）。</summary>
    internal static bool G815Case=>Kind==Family.G815;
    /// <summary>液晶が 4 行（144×32）のものか（E200 系・G813・G815。G850 系は 144×48 のドット）。</summary>
    internal static bool CharLcd=>Kind!=Family.G850;
    /// <summary>系統を切り替える（キーの並び・LCD の範囲・座標の取り方が変わる）。</summary>
    internal static void SetFamily(Family family)=>Kind=family;
    // Photo pixels to the virtual space. G850: 0.77 a pixel of the PC-G850V photo, the case's corner
    // near the origin. E200: 0.651 a pixel of the PC-E220 photo (its case, 608 pixels high, fills 396).
    // 写真の画素から仮想の座標へ。G850 は PC-G850V の写真の 0.77 倍、E200 は PC-E220 の写真の 0.651 倍。
    // G813: 0.489 a pixel of the PC-G813 photo (its case, 810 pixels high, fills 396).
    // G813 は PC-G813 の写真の 0.489 倍（本体の高さ 810 画素が 396 になる）。
    // G815: 0.537 a pixel of the PC-G815 photo (its case, 737 pixels high, fills 396).
    // G815 は PC-G815 の写真の 0.537 倍（本体の高さ 737 画素が 396 になる）。
    static float K=>Kind switch {Family.E200=>0.651f,Family.G813=>0.489f,Family.G815=>0.537f,_=>0.77f};
    static float OX=>Kind switch {Family.E200=>23.4f,Family.G813=>-6.1f,Family.G815=>102.4f,_=>84};
    static float OY=>Kind switch {Family.E200=>17.4f,Family.G813=>411.9f,Family.G815=>472.4f,_=>40};
    /// <summary>写真の x（画素）を仮想の座標にする。</summary>
    internal static float X(float px)=>(px-OX)*K;
    /// <summary>写真の y（画素）を仮想の座標にする。</summary>
    internal static float Y(float py)=>(py-OY)*K;
    /// <summary>写真の長さ（画素）を仮想の長さにする。</summary>
    internal static float L(float pixels)=>pixels*K;
    /// <summary>写真の範囲（画素）を仮想の座標の範囲にする。</summary>
    internal static RectangleF P(float x,float y,float w,float h)=>new(X(x),Y(y),w*K,h*K);
    /// <summary>本体の絵の幅（仮想の座標）。</summary>
    internal static float CanvasWidth=>Kind switch {Family.E200=>862,Family.G813=>820,Family.G815=>856,_=>800};
    /// <summary>本体の外形（左の出っ張りと右端の部品を含む）。</summary>
    internal static RectangleF Body=>Kind switch {Family.E200=>P(26,22,1322,608),Family.G813=>P(0,418,1665,810),Family.G815=>P(108,478,1582,737),_=>P(87,43,1031,514)};
    /// <summary>LCD のまわりのパネル（ロゴと型番、行の目印、桁の目盛りを含む）。上は上ぶたとの溝、左の角は四角、右の角は丸い。</summary>
    internal static RectangleF Panel=>Kind switch {Family.E200=>P(91,155,749,187),Family.G813=>P(8,480,1037,378),Family.G815=>P(125,528,960,352),_=>P(102,86,625,232)};
    /// <summary>キーの一覧を作る。</summary>
    internal static List<Key> KeysOf(string model) {var b=new Builder();if(E200)b.E200(model);else if(G813)b.G813(model);else if(G815Case)b.G815();else b.G850();return b.Keys;}
    /// <summary>キーの絵が届く範囲：上の印字、押したときのずれと影まで。</summary>
    internal static RectangleF KeyArea(Key k)=>new(k.Bounds.X-14,k.Bounds.Y-13,k.Bounds.Width+28,k.Bounds.Height+17);
    /// <summary>LCD のガラス（表示シンボルを含む）の範囲。</summary>
    internal static RectangleF LcdRegion()=>Kind switch {Family.E200=>P(154,179,617,149),Family.G813=>P(165,628,770,190),Family.G815=>P(272,660,710,178),_=>P(155,139,527,155)};
    /// <summary>LCD のドットの範囲（G850 は 144×48、E200 は字の升 24×4 を 144×32 に置いた範囲）。</summary>
    internal static RectangleF DotRegion()=>Kind switch {Family.E200=>P(173,197,588,110),Family.G813=>P(175,652,758,140),Family.G815=>P(281,680,693,132),_=>P(210.3f,148,407,137)};
    /// <summary>LCD のガラスの範囲と、上端・下端の色。</summary>
    internal static (RectangleF Rect,Color Top,Color Bottom) GlassPanel()=>(LcdRegion(),Color.FromArgb(198,216,184),Color.FromArgb(176,198,166));
    /// <summary>キーを並べる役。</summary>
    sealed class Builder {
        internal readonly List<Key> Keys=[];
        /// <summary>写真の画素で、左上 (x, y)、幅 w、高さ h のキーを加える。</summary>
        void Add(string id,string label,float x,float y,float w,float h,string gold="",int style=0,string white="")=>
            Keys.Add(new(id,label,P(x,y,w,h),gold,"",style,white));
        /// <summary>PC-G850 系のキーを並べる（位置は PC-G850V の写真で測った値）。</summary>
        internal void G850() {
            // 液晶の右：6列×4段
            float[] sx=[751,804,856,908,961,1014];float[] sy=[120,171,219,266];
            const float sw=37,sh=24;
            Add("BASIC","BASIC",sx[0],sy[0],sw,sh,gold:"ASMBL",style:1);
            Add("TEXT","TEXT",sx[1],sy[0],sw,sh,gold:"C",style:3);
            Add("CONST","CONST",sx[2],sy[0],sw,sh);
            Add("ANS","ANS",sx[3],sy[0],sw,sh,gold:"コントラスト");
            Add("OFF","OFF",sx[4],sy[0],sw,sh);
            Add("ON/BRK","ON",sx[5],sy[0],sw,sh,white:"BREAK");
            string[][] ids=[["2ndF","SIN","COS","TAN","FSE","CLS"],["NPR","DEG","LN","LOG","1/x","MDF"],["PI","SQRT","x²","^","(",")"]];
            string[][] labels=[["2ndF","sin","cos","tan","F↔E","CLS"],["nPr","→DEG","ln","log","1/x","MDF"],["π","√‾","x²","yˣ∧","(",")"]];
            string[][] seconds=[["","sin⁻¹","cos⁻¹","tan⁻¹","DIGIT","CA"],["nCr","→D.MS","eˣ","10ˣ","n!","STAT"],["RND","³√‾","x³","→rθ","→xy","BASE-n"]];
            for(int r=0;r<3;r++)for(int c=0;c<6;c++) {
                string id=ids[r][c];
                Add(id,labels[r][c],sx[c],sy[r+1],sw,sh,gold:seconds[r][c],style:id=="2ndF"?2:id=="CLS"?5:0);
            }
            // テンキー
            float[] nx=[751,815,878,942,1006];float[] ny=[316,370,424,478];
            const float nw=48,nh=29;
            string[][] numeric=[["7","8","9","/","R-CM"],["4","5","6","*","M+"],["1","2","3","-",""],["0",".","=","+",""]];
            string[][] nlabels=[["7","8","9","/","R·CM"],["4","5","6","＊","M+"],["1","2","3","−",""],["0","•","=","+",""]];
            string[][] nseconds=[["°","′","″","",""],["","","","","M−"],["","","","(−)",""],["","DRG","Exp","",""]];
            for(int r=0;r<4;r++)for(int c=0;c<5;c++) {
                if(numeric[r][c]=="")continue;
                Add(numeric[r][c],nlabels[r][c],nx[c],ny[r],nw,nh,gold:nseconds[r][c],style:c==4?0:6);
            }
            Add("ENTER","↵",nx[4],ny[2],nw,ny[3]-ny[2]+nh,gold:"P↔NP",style:4);
            // 文字のキー（4段）
            Add("TAB","TAB",115,340,35,26);
            string[] shift1=["!","\"","#","$","%","&","'","<",">","@"];
            for(int i=0;i<10;i++)Add("QWERTYUIOP"[i].ToString(),"QWERTYUIOP"[i].ToString(),171+i*51.6f,340,36,26,gold:shift1[i]);
            Add("BS","BS",689,340,37,26);
            Add("CAPS","CAPS",116,387,43,27,white:"小文字");
            string[] shift2=["[","]","{","}","¥","¦","~","⌂","="];
            for(int i=0;i<9;i++)Add("ASDFGHJKL"[i].ToString(),"ASDFGHJKL"[i].ToString(),184+i*51.9f,387,36,27,gold:shift2[i]);
            Add(";",";",651,387,35,27,gold:":");
            // The return key is an L: narrow above, as wide as two below.
            Add("ENTER","↵",676,389,54,75,gold:"P↔NP",style:4);
            Add("SHIFT","SHIFT",116,436,76,27,style:2);
            string[] commands=["INPUT","PRINT","CONT","RUN","LIST","SAVE","LOAD"];
            for(int i=0;i<7;i++)Add("ZXCVBNM"[i].ToString(),"ZXCVBNM"[i].ToString(),209+i*52,436,35,27,gold:commands[i]);
            Add(",",",",573,436,35,27,gold:"?");
            Add("UP","▲",625,436,37,27,style:9);
            Add("RESET","",161,493,12,12,style:7);
            Add("KANA","カナ",195,484,49,26,white:"−");
            Add("SPACE","",260,484,244,26,style:8);
            Add("INS","INS",521,484,31,26,white:"DEL");
            Add("LEFT","◀",571,484,36,26,style:9);Add("DOWN","▼",622,484,38,26,style:9);Add("RIGHT","▶",675,484,37,26,style:9);
        }
        // The photo was taken a little from below, so the case widens downwards (left edge x 40 to 20,
        // right 1317 to 1365): the measurements were taken back to a square case, and the keys laid
        // on one grid, one size in a row, one pitch (letters 62.8, function keys 66.1, numeric 81.2
        // across and 68 down).
        // 写真は少し下から撮られ、下ほど広がっている（左端 x 40→20、右端 1317→1365）ので、測った値を四角い本体に戻し、
        // キーを1つの格子に並べた（同じ段は同じ大きさ。間隔は文字 62.8、関数 66.1、テンキー 横 81.2・縦 68）。
        // The E200 series, measured on a PC-E220 photo. The machine numbers its keys as the G850 does,
        // so each key takes the G850 name of the number it sends (found by pressing each one on the
        // PC-E220 ROM); the E220 relabels some: CAL (G850 BASIC), BASIC (TEXT), ANS (カナ), CONST (ANS),
        // DEL (CONST), +/- (=), n! (π), hyp (nPr). The PC-E200 has the G850's names on them.
        // E200 系（PC-E220 の写真で測った）。キーの番号は G850 と同じなので、送る番号の G850 の名前を使う
        // （PC-E220 の ROM で1つずつ押して確かめた）。E220 は一部の刻印が違う。PC-E200 は G850 と同じ名前。
        // The PC-G802 has the E200's keys, printed as the E200 but with = (Exp above) for its Exp,
        // ASMBL over BASIC and BASE-n over ), as the G850 has them.
        // PC-G802 は E200 と同じキーで、刻印も E200 と同じ。ただし Exp の位置は =（上に Exp）、BASIC の上に ASMBL、) の上に BASE-n（G850 と同じ）。
        // The PC-G801 (a photo) has the G802's grey keys, printed as the E200: no ASMBL or BASE-n, Exp
        // on its key, CASL in a box, R·CM and M+ in blue.
        // PC-G801（写真から）は G802 と同じ灰色のキーで、刻印は E200 と同じ（ASMBL・BASE-n なし、Exp はキーに、CASL は枠つき、R·CM・M+ は青）。
        // The PC-G811 (a photo) has the G802's keys and prints.
        // PC-G811（写真から）のキーと刻印は G802 と同じ。
        /// <summary>PC-E200 系のキーを並べる（model は PC-E200・PC-E220・PC-G801・PC-G802・PC-G811 のどれか。刻印が違う）。</summary>
        internal void E200(string model) {
            bool g802=model is "PC-G802" or "PC-G811",g801=model=="PC-G801",e200=model=="PC-E200",e220=!e200 && !g802 && !g801,named=!e220;
            // 液晶の右：6列×3段（灰色）
            float[] sx=[890,956.1f,1022.2f,1088.3f,1154.4f,1220.5f];float[] sy=[148,204,260];
            const float sw=40,sh=27;
            // The number a key sends goes with its place: the E220's third row sends yˣ, √, x² from
            // the numbers the G850 prints √, x², yˣ on.
            // キーの番号は位置で決まる：E220 の3段目は、G850 で √・x²・yˣ の番号で yˣ・√・x² を送る。
            string[][] ids=[["2ndF","SIN","COS","TAN","FSE","CLS"],["NPR","DEG","LN","LOG","1/x","MDF"],["PI","SQRT","x²","^","(",")"]];
            string[][] labels=named
                ?[["2ndF","sin","cos","tan","F↔E","CLS"],["nPr","→DEG","ln","log","1/x","MDF"],["π","√‾","x²","yˣ∧","(",")"]]
                :[["2ndF","sin","cos","tan","FSE","C·CE"],["hyp","→DEG","ln","log","1/x","MDF"],["n!","yˣ","√‾","x²","(",")"]];
            string[][] seconds=named
                ?[["","sin⁻¹","cos⁻¹","tan⁻¹","DIGIT","CA"],["nCr","→D.MS","eˣ","10ˣ","n!","STAT"],["RND","³√‾","x³","→rθ","→xy",g802?"BASE-n":""]]
                :[["","sin⁻¹","cos⁻¹","tan⁻¹","DIGIT","CA"],["archyp","→D.MS","eˣ","10ˣ","→rθ","STAT"],["π","ˣ√y","³√‾","Δ%","→xy","ASMBL"]];
            for(int r=0;r<3;r++)for(int c=0;c<6;c++) {
                string id=ids[r][c];
                // The PC-E200's function keys are black; the E220's grey.
                // PC-E200 の関数キーは黒、E220 は灰色。
                int style=id=="2ndF"?2:id=="CLS"?5:e200?13:id is "MDF" || id==")"?14:10;
                Add(id,labels[r][c],sx[c],sy[r],sw,sh,gold:seconds[r][c],style:style);
            }
            // テンキー（黒）。PC-E200 は R·CM・M+ が青
            float[] nx=[889.5f,970.7f,1051.9f,1133.1f,1214.3f];float[] ny=[333,401,469,537];
            const float nw=56,nh=35;
            string[][] numeric=[["7","8","9","/","R-CM"],["4","5","6","*","M+"],["1","2","3","-",""],["0",".","=","+",""]];
            string[][] nlabels=named
                ?[["7","8","9","/","R·CM"],["4","5","6","＊","M+"],["1","2","3","−",""],["0","•",g802?"=":"Exp","+",""]]
                :[["7","8","9","÷/","RM"],["4","5","6","×＊","M+"],["1","2","3","−",""],["0","•","+/−","+",""]];
            string[][] nseconds=named
                ?[["","","","",""],["","","","","M−"],["","","","(−)",""],["","DRG",g802?"Exp":"","",""]]
                :[["","","","","x→M"],["","","","","M−"],["","","","(−)",""],["","DRG","Exp","",""]];
            for(int r=0;r<4;r++)for(int c=0;c<5;c++) {
                if(numeric[r][c]=="")continue;
                Add(numeric[r][c],nlabels[r][c],nx[c],ny[r],nw,nh,gold:nseconds[r][c],style:(e200 || g801) && c==4?12:6);
            }
            Add("ENTER",named?"↵":"(=)",nx[4],ny[2],nw,ny[3]-ny[2]+nh,gold:"P↔NP",style:4);
            // 文字のキー（4段）
            Add("ON/BRK","ON",100,380,38,33,white:"BREAK",style:10);
            Add("OFF","OFF",100,440,38,33,style:10);
            // The RESET hole halfway between OFF (right edge 138) and A (left edge 193), level with them.
            // RESET の穴は OFF（右端 138）と A（左端 193）のちょうど中間、高さもそろえる。
            Add("RESET","",158.5f,449.5f,14,14,style:7);
            string[] shift1=["!","\"","#","$","%","&","⎕","<",">","@"];
            for(int i=0;i<10;i++)Add("QWERTYUIOP"[i].ToString(),"QWERTYUIOP"[i].ToString(),180+i*62.8f,380,41,33,gold:shift1[i],style:13);
            Add("BS","BS",806,380,43,33,style:10);
            string[] shift2=["[","]","{","}",named?"¥":"\\","¦","~","⌂","="];
            for(int i=0;i<9;i++)Add("ASDFGHJKL"[i].ToString(),"ASDFGHJKL"[i].ToString(),193+i*62.8f,440,41,33,gold:shift2[i],style:13);
            Add("INS","INS",792,440,57,33,style:10,gold:named?"DEL":"");
            // CAL・BASIC（E220）、BASIC・TEXT（E200）。上に枠つきの印字（TEXT・ENG、なし・CASL）
            Add("BASIC",named?"BASIC":"CAL",96,500,45,34,gold:e220?"TEXT":g802?"ASMBL":"",style:11);
            Add("TEXT",named?"TEXT":"BASIC",160,500,45,34,gold:e220?"ENG":"CASL",style:11);
            string[] commands=["INPUT","PRINT","CONT","RUN","LIST","SAVE","LOAD"];
            for(int i=0;i<7;i++)Add("ZXCVBNM"[i].ToString(),"ZXCVBNM"[i].ToString(),224+i*62.8f,500,41,34,gold:commands[i],style:13);
            Add(",",",",224+7*62.8f,500,41,34,gold:"?",style:10);
            Add(";",";",224+8*62.8f,500,41,34,gold:":",style:10);
            Add("CONST",named?"CONST":"DEL",792,500,57,34,style:10);
            Add("SHIFT","SHIFT",95,560,78,33,style:2);
            Add("CAPS","CAPS",190,560,43,33,white:named?"小文字":"",style:10);
            Add("KANA",named?"カナ":"ANS",252,560,43,33,gold:named?"−":"",style:10);
            Add("TAB","TAB",323,560,63,33,style:10);
            Add("SPACE","SPACE",415,560,103,33,style:8);
            Add("DOWN","↓",539,560,41,33,gold:e220?"STO":"",style:10);
            Add("UP","↑",601,560,41,33,gold:e220?"RCL":"",style:10);
            Add("LEFT","◀",665,560,41,33,style:9);Add("RIGHT","▶",729,560,41,33,style:9);
            Add("ANS",named?"ANS":"CONST",792,560,57,33,style:10);
        }
        // The PC-G813, measured on its photo (taken from the front, so the case is square as it is).
        // Its keys are where the E200's are and send the same numbers, printed as on the G850.
        // PC-G813（写真で測った。正面から撮られていて、本体は四角いまま）。キーは E200 と同じ位置で同じ番号を送り、刻印は G850 と同じ。
        /// <summary>PC-G813 のキーを並べる。</summary>
        // The PC-G803, G805, G820 and G830 (photos) are the G813's case in other colours; over TEXT the G803, G805 and
        // G820 have CASL, not a boxed C (the G830 keeps the C), and the G820 has nothing over BASIC (no ASMBL).
        // PC-G803・G805・G820・G830（写真から）は G813 と同じ本体の色違い。TEXT の上は G803・G805・G820 が CASL（G830 は枠つきの C のまま）。G820 は BASIC の上に何もない（ASMBL なし）。
        internal void G813(string model) {
            // 液晶の右：6列×3段（灰色）
            float[] sx=[1095,1176.4f,1257.8f,1339.2f,1420.6f,1502];float[] sy=[610,681,752];
            const float sw=60,sh=36;
            string[][] ids=[["2ndF","SIN","COS","TAN","FSE","CLS"],["NPR","DEG","LN","LOG","1/x","MDF"],["PI","SQRT","x²","^","(",")"]];
            string[][] labels=[["2ndF","sin","cos","tan","F↔E","CLS"],["nPr","→DEG","ln","log","1/x","MDF"],["π","√‾","x²","yˣ∧","(",")"]];
            string[][] seconds=[["","sin⁻¹","cos⁻¹","tan⁻¹","DIGIT","CA"],["nCr","→D.MS","eˣ","10ˣ","n!","STAT"],["RND","³√‾","x³","→rθ","→xy","BASE-n"]];
            for(int r=0;r<3;r++)for(int c=0;c<6;c++) {
                string id=ids[r][c];
                Add(id,labels[r][c],sx[c],sy[r],sw,sh,gold:seconds[r][c],style:id=="2ndF"?2:id=="CLS"?5:10);
            }
            // テンキー（黒）
            float[] nx=[1105,1204,1303,1402,1501];float[] ny=[845,932,1019,1106];
            const float nw=72,nh=45;
            string[][] numeric=[["7","8","9","/","R-CM"],["4","5","6","*","M+"],["1","2","3","-",""],["0",".","=","+",""]];
            string[][] nlabels=[["7","8","9","/","R·CM"],["4","5","6","＊","M+"],["1","2","3","−",""],["0","•","=","+",""]];
            string[][] nseconds=[["","","","",""],["","","","","M−"],["","","","(−)",""],["","DRG","Exp","",""]];
            for(int r=0;r<4;r++)for(int c=0;c<5;c++) {
                if(numeric[r][c]=="")continue;
                Add(numeric[r][c],nlabels[r][c],nx[c],ny[r],nw,nh,gold:nseconds[r][c],style:6);
            }
            Add("ENTER","↵",nx[4],ny[2],nw,ny[3]-ny[2]+nh,gold:"P↔NP",style:4);
            // 文字のキー（4段）。間隔 81.5
            Add("ON/BRK","ON",82,898,60,44,white:"BREAK",style:10);
            Add("OFF","OFF",82,972,60,44,style:10);
            Add("RESET","",166,983,18,18,style:7);
            string[] shift1=["!","\"","#","$","%","&","⎕","<",">","@"];
            for(int i=0;i<10;i++)Add("QWERTYUIOP"[i].ToString(),"QWERTYUIOP"[i].ToString(),182+i*81.5f,898,63,44,gold:shift1[i],style:13);
            Add("BS","BS",995,896,58,44,style:10);
            string[] shift2=["[","]","{","}","¥","¦","~","⌂","="];
            for(int i=0;i<9;i++)Add("ASDFGHJKL"[i].ToString(),"ASDFGHJKL"[i].ToString(),200+i*81.5f,972,63,44,gold:shift2[i],style:13);
            Add("INS","INS",975,970,78,44,style:10,white:"DEL");
            Add("BASIC","BASIC",75,1046,63,45,gold:model=="PC-G820"?"":"ASMBL",style:11);
            Add("TEXT","TEXT",157,1046,61,45,gold:model is "PC-G803" or "PC-G805" or "PC-G820"?"CASL":"C",style:11);
            string[] commands=["INPUT","PRINT","CONT","RUN","LIST","SAVE","LOAD"];
            for(int i=0;i<7;i++)Add("ZXCVBNM"[i].ToString(),"ZXCVBNM"[i].ToString(),245+i*81.5f,1046,63,45,gold:commands[i],style:13);
            Add(",",",",245+7*81.5f,1046,61,45,gold:"?",style:10);
            Add(";",";",245+8*81.5f,1046,61,45,gold:":",style:10);
            Add("CONST","CONST",975,1044,78,45,style:10);
            Add("SHIFT","SHIFT",75,1121,100,47,style:2);
            Add("CAPS","CAPS",200,1121,52,47,white:"小文字",style:10);
            Add("KANA","カナ",282,1121,56,47,gold:"−",style:10);
            Add("TAB","TAB",372,1121,85,47,style:10);
            Add("SPACE","SPACE",495,1121,125,47,style:8);
            Add("DOWN","↓",653,1121,59,47,style:10);
            Add("UP","↑",735,1121,60,47,style:10);
            Add("LEFT","◀",815,1121,60,47,style:9);Add("RIGHT","▶",897,1121,58,47,style:9);
            Add("ANS","ANS",975,1121,78,47,style:10);
        }
        // The PC-G815, measured on its photo: the G813's keys and numbers in a case of the same size, every key
        // dark with its name in colour, and ▼ ▲ for ↓ ↑.
        // PC-G815（写真で測った）。G813 と同じキー・番号で、同じ大きさの本体。キーはどれも暗く、名前の色で分ける。↓↑ は ▼▲。
        /// <summary>PC-G815 のキーを並べる。</summary>
        internal void G815() {
            float[] sx=[1118,1192.4f,1266.8f,1341.2f,1415.6f,1490];float[] sy=[640,706,772];
            const float sw=50,sh=32;
            string[][] ids=[["2ndF","SIN","COS","TAN","FSE","CLS"],["NPR","DEG","LN","LOG","1/x","MDF"],["PI","SQRT","x²","^","(",")"]];
            string[][] labels=[["2ndF","sin","cos","tan","F↔E","CLS"],["nPr","→DEG","ln","log","1/x","MDF"],["π","√‾","x²","yˣ∧","(",")"]];
            string[][] seconds=[["","sin⁻¹","cos⁻¹","tan⁻¹","DIGIT","CA"],["nCr","→D.MS","eˣ","10ˣ","n!","STAT"],["RND","³√‾","x³","→rθ","→xy","BASE-n"]];
            for(int r=0;r<3;r++)for(int c=0;c<6;c++) {
                string id=ids[r][c];
                Add(id,labels[r][c],sx[c],sy[r],sw,sh,gold:seconds[r][c],style:id=="2ndF"?2:id=="CLS"?5:10);
            }
            float[] nx=[1125,1219,1313,1407,1501];float[] ny=[852,933,1014,1095];
            const float nw=65,nh=45;
            string[][] numeric=[["7","8","9","/","R-CM"],["4","5","6","*","M+"],["1","2","3","-",""],["0",".","=","+",""]];
            string[][] nlabels=[["7","8","9","/","R·CM"],["4","5","6","＊","M+"],["1","2","3","−",""],["0","•","=","+",""]];
            string[][] nseconds=[["","","","",""],["","","","","M−"],["","","","(−)",""],["","DRG","Exp","",""]];
            for(int r=0;r<4;r++)for(int c=0;c<5;c++) {
                if(numeric[r][c]=="")continue;
                Add(numeric[r][c],nlabels[r][c],nx[c],ny[r],nw,nh,gold:nseconds[r][c],style:6);
            }
            Add("ENTER","↵",nx[4],ny[2],nw,ny[3]-ny[2]+nh,gold:"P↔NP",style:4);
            Add("ON/BRK","ON",190,905,52,40,white:"BREAK",style:10);
            Add("OFF","OFF",190,975,52,42,style:10);
            Add("RESET","",263,988,18,18,style:7);
            string[] shift1=["!","\"","#","$","%","&","⎕","<",">","@"];
            for(int i=0;i<10;i++)Add("QWERTYUIOP"[i].ToString(),"QWERTYUIOP"[i].ToString(),287+i*74.2f,905,46,40,gold:shift1[i],style:13);
            Add("BS","BS",1028,905,52,40,style:10);
            string[] shift2=["[","]","{","}","¥","¦","~","⌂","="];
            for(int i=0;i<9;i++)Add("ASDFGHJKL"[i].ToString(),"ASDFGHJKL"[i].ToString(),302+i*75,977,46,40,gold:shift2[i],style:13);
            Add("INS","INS",1010,977,70,40,style:10,gold:"DEL");
            Add("BASIC","BASIC",180,1045,52,43,gold:"ASMBL",style:11);
            Add("TEXT","TEXT",255,1045,57,43,gold:"C",style:11);
            string[] commands=["INPUT","PRINT","CONT","RUN","LIST","SAVE","LOAD"];
            for(int i=0;i<7;i++)Add("ZXCVBNM"[i].ToString(),"ZXCVBNM"[i].ToString(),340+i*75,1045,47,43,gold:commands[i],style:13);
            Add(",",",",340+7*75,1045,47,43,gold:"?",style:10);
            Add(";",";",340+8*75,1045,47,43,gold:":",style:10);
            Add("CONST","CONST",1007,1045,73,43,style:10);
            Add("SHIFT","SHIFT",180,1112,80,43,style:2);
            Add("CAPS","CAPS",295,1112,50,43,white:"小文字",style:10);
            Add("KANA","カナ",368,1112,54,43,gold:"−",style:10);
            Add("TAB","TAB",450,1112,82,43,style:10);
            Add("SPACE","SPACE",565,1112,117,43,style:8);
            Add("DOWN","▼",712,1112,50,43,style:9);
            Add("UP","▲",790,1112,50,43,style:9);
            Add("LEFT","◀",862,1112,56,43,style:9);Add("RIGHT","▶",935,1112,55,43,style:9);
            Add("ANS","ANS",1008,1112,72,43,style:10);
        }
    }
}
