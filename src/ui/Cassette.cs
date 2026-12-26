// SPDX-License-Identifier: GPL-2.0-or-later
// Copied from PockeCom_PC-E500/Emulator/src/ui/Cassette.cs (2026-12-27), for the 11-pin XOUT and XIN.
namespace PokeCom;

// A cassette deck that is always there. XOUT is recorded all the time and read
// by a TapeReader, so a BSAVE (CSAVE on the PC-E200 series and PC-G815) comes
// out as a file as soon as its last byte is written, and a BEEP does not. A WAV
// put in waits until the ROM starts listening (port 15h = 90h, as for BLOAD and
// CLOAD), then plays to its end like a tape running free; the ROM copes with
// that, as with a recorder with no remote. The tape is not in a state file.
// いつもつながっているカセットデッキ。XOUT をいつも録音して TapeReader で読むので、BSAVE（PC-E200 系と PC-G815 は CSAVE）は最後のバイトを
// 書いたところでファイルになり、BEEP はならない。入れた WAV は、ROM が聞き始める（BLOAD、CLOAD のようにポート 15h が 90h）まで待ち、
// そのあとは止めずに最後まで流す（リモートのないレコーダと同じで、ROM はそれで読める）。テープは状態のファイルに入らない。
/// <summary>本体のカセット：BSAVE（CSAVE）の音をファイルにし、入れた WAV を BLOAD（CLOAD）に流す。</summary>
/// <remarks>MainWindow が1つ持ち、本体を進めるたびに <see cref="Tick"/> を呼ぶ。UI のスレッドから使う。</remarks>
internal sealed class Cassette
{
    /// <summary>g850_tape_status のビット：つながっている、再生中、録音中、ROM が聞いている。</summary>
    const int Connected = 1, Playing = 2, Recording = 4, Listening = 64;
    /// <summary>再生で、先に渡しておく長さ（秒。1 回に進める量より十分長く）。</summary>
    const long AheadSeconds = 10;
    /// <summary>1 回に渡す・取り出す区間の数の上限。</summary>
    const int Chunk = 65536;

    /// <summary>録音を読むもの（本体のクロックで。ROM が替われば作り直す）。</summary>
    TapeReader reader = new(8_000_000);
    int hz = 8_000_000;
    readonly uint[] durations = new uint[Chunk];
    readonly byte[] levels = new byte[Chunk];
    /// <summary>入れたテープ（WAV）の区間。なければ null。</summary>
    List<TapePulse>? tape;
    /// <summary>tapeAt：次に渡す区間。tapeSplit：その区間のうち渡し終えたサイクル数（32 ビットに入らない区間を分けて渡す）。</summary>
    int tapeAt;
    long tapeSplit;
    /// <summary>playing：再生しているか。playStart：再生を始めた CPU のサイクル数。fed：渡した区間の長さの合計（サイクル）。</summary>
    bool playing;
    ulong playStart;
    long fed;
    /// <summary>armedAt：録音を始めた CPU のサイクル数。recorded：取り出した区間の長さの合計（サイクル）。</summary>
    ulong armedAt;
    long recorded;

    /// <summary>入れたテープの名前（なければ null）。</summary>
    internal string? TapeName { get; private set; }
    /// <summary>テープを流しているか。</summary>
    internal bool TapePlaying => playing;
    /// <summary>BSAVE（CSAVE）のファイルを録音している途中か（ヘッダを読み、本体をまだ読み終えていない）。</summary>
    internal bool Saving => reader.InFile;

    /// <summary>テープ（WAV の区間）を入れる。前のテープは取り出す。</summary>
    /// <param name="core">本体。</param>
    /// <param name="wave">区間の並び。</param>
    /// <param name="name">テープの名前（ファイル名）。</param>
    internal void Insert(Core core, List<TapePulse> wave, string name) {
        Eject(core);
        Clock(core);
        tape = wave;
        TapeName = name;
    }
    /// <summary>テープを取り出す（流していれば止める）。</summary>
    /// <param name="core">本体。</param>
    internal void Eject(Core core) {
        if (playing) {
            Native.g850_tape_stop(core.Handle);
            Native.g850_tape_load(core.Handle, null, null, 0, 0);
        }
        playing = false;
        tape = null;
        TapeName = null;
    }

    /// <summary>本体を進めたあとに呼ぶ：録音を読み、テープを流す。</summary>
    /// <param name="core">本体。</param>
    /// <param name="ended">テープを最後まで流したときに呼ぶ（テープの名前を渡す）。</param>
    /// <returns>録音から見つけたファイル（なければ null）。</returns>
    internal TapeFile? Tick(Core core, Action<string> ended) {
        nint h = core.Handle;
        Clock(core);
        int status = Native.g850_tape_status(h);
        if ((status & Connected) == 0)
            Native.g850_tape_connect(h, 1);
        if (playing) {
            if ((Native.g850_tape_status(h) & Playing) == 0) {
                string name = TapeName ?? "";
                playing = false;
                tape = null;
                TapeName = null;
                ended(name);
            } else
                Feed(core, false);
            return null;
        }
        TapeFile? found = Drain(core);
        if (tape is not null && (status & Listening) != 0) {
            // BLOAD (CLOAD) is listening: the recording gives way to the tape.
            // BLOAD（CLOAD）が聞いている：録音をやめてテープを流す。
            Native.g850_tape_stop(h);
            found ??= Drain(core);
            reader.Reset();
            tapeAt = 0;
            tapeSplit = 0;
            fed = 0;
            if (Feed(core, true) && Native.g850_tape_play(h) != 0) {
                playing = true;
                playStart = core.Cycles;
            }
            return found;
        }
        if ((Native.g850_tape_status(h) & Recording) == 0 && Native.g850_tape_record(h) != 0) {
            // After a reset or a state load the recording starts again, on the new time.
            // リセットや状態の読み込みのあとは、新しい時刻で録音し直す。
            reader.Reset();
            armedAt = core.Cycles;
            recorded = 0;
        }
        return found;
    }
    /// <summary>記録した区間を取り出して読む。</summary>
    /// <param name="core">本体。</param>
    /// <returns>見つけたファイル（なければ null）。</returns>
    TapeFile? Drain(Core core) {
        TapeFile? found = null;
        int got;
        do {
            got = Native.g850_tape_read(core.Handle, durations, levels, Chunk);
            for (int i = 0; i < got; i++) {
                recorded += durations[i];
                var file = reader.Feed(durations[i], levels[i] != 0);
                found ??= file;
            }
        } while (got == Chunk);
        reader.Idle((long)(core.Cycles - armedAt) - recorded);
        return found;
    }
    /// <summary>本体のクロックが替わった（ROM が替わった）なら、録音を読み直す。</summary>
    /// <param name="core">本体。</param>
    void Clock(Core core) {
        if (core.ClockHz == hz)
            return;
        hz = core.ClockHz;
        reader = new(hz);
    }
    /// <summary>テープの区間を、先へ <see cref="AheadSeconds"/> 秒の分まで渡す。</summary>
    /// <param name="core">本体。</param>
    /// <param name="start">初めて渡す（置き換える）か。</param>
    /// <returns>渡せたら true。</returns>
    bool Feed(Core core, bool start) {
        if (tape is null)
            return false;
        long played = start ? 0 : (long)(core.Cycles - playStart);
        while (tapeAt < tape.Count && fed - played < AheadSeconds * hz) {
            int n = 0;
            while (n < Chunk && tapeAt < tape.Count) {
                var p = tape[tapeAt];
                long part = Math.Min(p.Cycles - tapeSplit, uint.MaxValue);
                durations[n] = (uint)part;
                levels[n] = p.High ? (byte)1 : (byte)0;
                n++;
                fed += part;
                tapeSplit += part;
                if (tapeSplit >= p.Cycles) {
                    tapeAt++;
                    tapeSplit = 0;
                }
            }
            bool okay = Native.g850_tape_load(core.Handle, durations, levels, n, start ? 0 : 1) != 0;
            if (!okay)
                return false;
            start = false;
        }
        return true;
    }
}
