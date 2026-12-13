// SPDX-License-Identifier: GPL-2.0-or-later
using System.Text.RegularExpressions;
namespace PokeCom;

// A ROM dumped page by page, as g800 reads it: rom00, rom01 ... (16KB each, the page number in two
// hex digits) and base (the 64-byte RAM image). A page is binary (.bin) or Intel HEX (.txt as g800
// names it, .ihx or .hex), as the monitor's W writes it (the dumps of fu-sen/readrom and copyrom);
// on a machine with 8KB of RAM it comes in four 4KB pieces, rom00-c000 to rom00-f000, joined here
// in place of hexfile_merger. bank0.bin, bank1.bin ... (decimal, as PockEmul names them) do too.
// Page 0 is what sits at 8000h, page n the bank n. The emulator reads one image (the 64 bytes, then
// the pages in order), so a folder that holds the pages gets that image beside them, and the pages
// themselves are not offered as ROMs.
// 頁ごとに吸い出した ROM（g800 の形）：rom00、rom01 …（16KB ずつ、頁の番号は 16 進 2 桁）と base（RAM の初期値 64 バイト）。
// 頁はバイナリ（.bin）か、モニタの W で出した Intel HEX（g800 の名前の .txt、.ihx、.hex。fu-sen/readrom や copyrom の吸い出し）。
// RAM 8KB の機種では 4KB ずつ 4 つ（rom00-c000 〜 rom00-f000）に分かれるので、hexfile_merger の代わりにここでつなぐ。
// bank0.bin、bank1.bin …（10 進、PockEmul の名前）でもよい。頁 0 が 8000h の中身、頁 n がバンク n。
// エミュレータは 1 つのイメージ（64 バイト、頁を順に）を読むので、頁のあるフォルダにはそれをつないだファイルを作り、
// 頁のファイルそのものは ROM の候補にしない。
/// <summary>分割された ROM（g800 の rom00.txt … など）を 1 つにつなぐ。</summary>
internal static class SplitRom
{
    /// <summary>つないだ ROM のファイル名（頁と同じフォルダに作る）。</summary>
    internal const string JoinedName="joined.rom";
    /// <summary>頁の数として受け付けるもの（PC-E200 5、PC-E220 8、G802・G813・G815 16、G850・G850S 18・19、G850V・G850VS 22）。</summary>
    static readonly int[] PageCounts=[5,8,16,18,19,22];
    const int Page=0x4000,Piece=0x1000,Base=64;
    /// <summary>Intel HEX の拡張子。</summary>
    static readonly string[] HexExtensions=[".txt",".ihx",".hex"];
    /// <summary>RAM 8KB の機種で 1 頁を 4 つに分けたときの、それぞれの番地。</summary>
    static readonly string[] Pieces=["c000","d000","e000","f000"];
    static readonly Regex Part=new(@"^(base\.(bin|txt|ihx|hex)|rom[0-9a-f]{2}(-[c-f]000)?\.(bin|txt|ihx|hex)|bank[0-9]+\.bin)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    /// <summary>分割された ROM の1枚（base.txt、rom00.txt、rom00-c000.ihx、bank0.bin など）か。</summary>
    internal static bool IsPart(string path)=>Part.IsMatch(Path.GetFileName(path));
    /// <summary>
    /// フォルダに分割された ROM があれば、つないだ joined.rom を同じフォルダに作る（中身が同じなら書かない）。
    /// </summary>
    /// <returns>つないだファイル（分割された ROM がなければ null）</returns>
    /// <exception cref="InvalidDataException">頁の大きさ・数が合わない、Intel HEX が読めない</exception>
    /// <exception cref="IOException">ファイルを書けない</exception>
    internal static string? Join(string folder) {
        if(!Directory.Exists(folder))return null;
        // By name with any case (Linux and macOS keep it): ROM00.BIN is a page too.
        // 名前の大文字・小文字は問わない（Linux・macOS では区別されるため）。
        var files=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(var f in Directory.EnumerateFiles(folder))files.TryAdd(Path.GetFileName(f),f);
        byte[]? rom=PageOf(files,"rom00") is not null?Read(files,n=>PageOf(files,$"rom{n:x2}"),$"rom{{0:x2}}")
            :files.ContainsKey("bank0.bin")?Read(files,n=>files.TryGetValue($"bank{n}.bin",out var p)?[p]:null,"bank{0}"):null;
        if(rom is null)return null;
        string joined=Path.Combine(folder,JoinedName);
        if(File.Exists(joined) && File.ReadAllBytes(joined).AsSpan().SequenceEqual(rom))return joined;
        // Through a temporary file, so that a half-written joined.rom is never read as a ROM (by another copy starting).
        // 一時ファイルを通して書く（書きかけの joined.rom を、同時に起動したほかのエミュレータが ROM として読まないように）。
        try {AtomicFile.Write(joined,rom);}
        catch(Exception e) when (e is IOException or UnauthorizedAccessException) {
            throw new IOException(L.T($"分割された ROM をつないだファイルを書けません: {joined}\n",$"Could not write the joined ROM: {joined}\n")+e.Message,e);
        }
        return joined;
    }
    /// <summary>
    /// Join と同じ。ただし、つなげないとき（頁が足りない、書けないなど）は例外にせず、そのわけを problem に入れて null を返す
    /// （ROM を探すときに使う。同じフォルダのほかの ROM は、それでも探せるように）。
    /// </summary>
    internal static string? TryJoin(string folder,out string? problem) {
        problem=null;
        try {return Join(folder);}
        catch(Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException) {problem=e.Message;return null;}
    }
    /// <summary>頁のファイル：1 つ（.bin、.txt、.ihx、.hex の順に探す）か、4KB ずつの 4 つ（-c000 〜 -f000）。なければ null。</summary>
    static string[]? PageOf(Dictionary<string,string> files,string name) {
        foreach(var extension in (string[])[".bin",..HexExtensions])if(files.TryGetValue(name+extension,out var path))return [path];
        var pieces=Pieces.Select(at=>HexExtensions.Select(e=>files.GetValueOrDefault($"{name}-{at}{e}")).FirstOrDefault(p=>p is not null)).ToArray();
        if(pieces.All(p=>p is null))return null;
        int missing=Array.FindIndex(pieces,p=>p is null);
        if(missing>=0)throw new InvalidDataException(L.T($"{name}-{Pieces[missing]}.ihx がありません（RAM 8KB の機種で吸い出した 1 頁は、{name}-c000 から {name}-f000 までの 4 つです）。",
            $"{name}-{Pieces[missing]}.ihx is missing (a page dumped on a machine with 8KB of RAM is the four from {name}-c000 to {name}-f000)."));
        return pieces!;
    }
    /// <summary>頁を順に（あれば先頭に base の 64 バイト）つなぐ。</summary>
    /// <param name="pageOf">頁 n のファイル（なければ null。そこで終わり）</param>
    /// <param name="pattern">頁の名前の書式（メッセージ用）</param>
    static byte[] Read(Dictionary<string,string> files,Func<int,string[]?> pageOf,string pattern) {
        using var image=new MemoryStream();
        if(((string[])["base.bin","base.txt","base.ihx","base.hex"]).Select(n=>files.GetValueOrDefault(n)).FirstOrDefault(p=>p is not null) is string basePath) {
            byte[] b=IsHex(basePath)?FromHex(basePath,Base):File.ReadAllBytes(basePath);
            // g800's base.bin may be longer; the first 64 bytes are the RAM image. g800 の base.bin は長いこともある。先頭 64 バイトを使う。
            var head=new byte[Base];b.AsSpan(0,Math.Min(b.Length,Base)).CopyTo(head);image.Write(head);
        }
        int pages=0;
        for(;pageOf(pages) is string[] paths;pages++) {
            if(paths.Length>1){foreach(var piece in paths)image.Write(FromHex(piece,Piece));continue;}
            string path=paths[0];
            byte[] p=IsHex(path)?FromHex(path,Page):File.ReadAllBytes(path);
            if(p.Length!=Page)throw new InvalidDataException(L.T($"{Path.GetFileName(path)} は {p.Length} バイトです（16384 バイトのはず）。",$"{Path.GetFileName(path)} is {p.Length} bytes (it should be 16384)."));
            image.Write(p);
        }
        // A page missing in the middle would end the count there, and the pages before it could pass as a ROM of
        // another size (22 pages without rom05 as 5): a page after the gap is a missing page.
        // 途中の頁が抜けると、そこで数え終わり、手前の頁だけで別の頁数の ROM として通ってしまう（22 頁から rom05 が抜けると 5 頁）。抜けの先に頁があれば、抜けとして断る。
        for(int n=pages+1;n<64;n++)
            if(pageOf(n) is not null) {
                string gap=string.Format(pattern,pages),after=string.Format(pattern,n);
                throw new InvalidDataException(L.T($"分割された ROM の {gap} がありません（{after} はあります）。",$"{gap} of the split ROM is missing ({after} is there)."));
            }
        if(Array.IndexOf(PageCounts,pages)<0) {
            string first=string.Format(pattern,0),next=string.Format(pattern,pages);
            throw new InvalidDataException(L.T($"分割された ROM の頁が {pages} 枚です（{first} から {next} の手前まで）。5・8・16・18・19・22 枚のどれかのはずです。抜けている頁や、余分に吸い出した頁がないか確かめてください。",
                $"The split ROM has {pages} pages ({first} up to {next}). It should have 5, 8, 16, 18, 19 or 22. Check that no page is missing or dumped beyond the last."));
        }
        return image.ToArray();
    }
    static bool IsHex(string path)=>HexExtensions.Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase);
    /// <summary>Intel HEX のファイルを、いちばん小さい番地からの size バイトにする（抜けがあれば例外）。</summary>
    static byte[] FromHex(string path,int size) {
        // Each line from its ':' on: a line number or the like may come in front (a transfer with line numbers).
        // 各行の ':' から後を読む（前に行番号などが付いていてもよい）。
        var text=string.Join("\n",File.ReadAllText(path).Split('\r','\n').Select(l=>l.IndexOf(':') is int i && i>=0?l[i..]:l.Contains('\u001a')?"\u001a":""));
        var blocks=IntelHex.Read(text);
        if(blocks.Count==0)throw new InvalidDataException(L.T($"{Path.GetFileName(path)} にデータがありません。",$"{Path.GetFileName(path)} has no data."));
        int start=blocks.Min(b=>b.Address);
        var data=new byte[size];var seen=new bool[size];
        foreach(var (address,bytes) in blocks)
            for(int i=0;i<bytes.Length;i++){int at=address-start+i;if(at<size){data[at]=bytes[i];seen[at]=true;}}
        int missing=seen.Count(x=>!x);
        if(missing>0)throw new InvalidDataException(L.T($"{Path.GetFileName(path)}: {start:X4}h からの {size} バイトのうち {missing} バイトがありません（吸い出しが途中で切れていませんか）。",
            $"{Path.GetFileName(path)}: {missing} of the {size} bytes from {start:X4}h are missing (did the dump stop early?)."));
        return data;
    }
}
