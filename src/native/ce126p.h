// SPDX-License-Identifier: GPL-2.0-or-later
// CE-126P thermal printer on the 11 pins, as the ROMs of the PC-G850 series, PC-E200 series, PC-G813 and
// PC-G815 drive it. Made over from PockeCom_PC-E500/Emulator/src/native/ce126p.cpp and devicecode.h
// (2026-12-30): the handshake is the same (pc-g850_tools docs/analysis/23_SIO.md §23.5.1).
//
// 11 ピンにつなぐ CE-126P（感熱プリンタ）。ROM が 18h に出す XOUT（bit 7）・DOUT（bit 1）・BUSY（bit 0）を受け、
// ACK（1Fh の bit 1）を返す。手順は PC-E500 と同じで、E500 版のエミュレータから移した。
//   - 機器のコード：XOUT が High の間、8 ビットを下位から。0Fh（有無の確認）と 20h（行が続く）で選ばれる
//   - 印字データ：XOUT が Low の間、1 バイトずつ。0Dh で行を紙に送り、0Eh・0Fh で選択を終える
// 8 ビットそろう前に XOUT が下がったら、コードではなく音（ブザー、テープ）とみなして元の段階に戻る。
// 状態ファイルには入れない（SIO と同じ）。印字の途中で保存した状態を読み込むと、その行は印字されない。
#pragma once
#include <algorithm>
#include <cstdint>
#include <deque>
#include <vector>

namespace g850 {

struct Ce126p {
    static constexpr int Columns = 24;              // 1 行の桁数
    static constexpr size_t MaxPaper = 64 * 1024;   // 読み出されていない印字の上限（あふれたら古い行から捨てる）
    bool connected = false;
    bool blocked = false;                           // 端子にほかの機器（SIO の相手）がある
    bool ack = false;

    /// 線が変わったとき（18h に書いたとき）と、1Fh を読むときに呼ぶ。timeout は 1 秒のサイクル数。
    void tick(uint64_t now, bool xout, bool busy, bool dout, uint64_t timeout) {
        const bool rise = busy && !old_busy, fall = !busy && old_busy, start = xout && !old_xout;
        const bool moved = rise || fall || xout != old_xout;
        old_busy = busy;
        old_xout = xout;
        if (!connected || blocked) { reset(); return; }
        // A second with the bus still: the ROM gave up (BREAK, a timeout), and the half-sent line is dropped.
        // 1 秒動かなければ ROM はやめている。送りかけの行も捨てる（この呼び出しで動いたときは、その前までの分）。
        if (phase != Idle && now - last > timeout) reset();
        if (moved) last = now;
        if (start) {
            // Which device is meant is known only after the eighth bit, so every code is answered.
            // どの機器あてかは 8 ビット目まで分からないので、どのコードにも応える。
            resume = phase; phase = Device; bits = 0; value = 0; ack = true;
        }
        if (phase == Device) {
            // コードは ACK が High で待ち、ビットを取ると下げる
            if (rise) { take(dout); ack = false; }
            if (fall) ack = bits < 8;
            if (!xout) {
                if (bits < 8) { phase = resume; ack = phase == Data && busy; }   // 音だった
                else {
                    phase = value == 0x0f || value == 0x20 ? Data : Idle;
                    if (phase == Data) line.clear();
                    ack = false;
                }
                bits = 0; value = 0;
            }
        } else if (phase == Data) {
            // データは逆で、ビットを取ると ACK を上げ、BUSY が下がると下げる
            if (rise) { take(dout); ack = true; }
            if (fall) {
                ack = false;
                if (bits == 8) { byte(value); bits = 0; value = 0; }
            }
        }
    }
    /// 待機に戻す（送りかけの行を捨てる。紙と線の前の状態は残す）。
    void reset() {
        phase = resume = Idle;
        ack = false;
        bits = 0; value = 0; last = 0;
        line.clear();
    }
    /// 印字された行（PC-G850 の文字コード。各行は '\n' で終わる）を取り出して、紙から消す。
    int read(uint8_t *out, int length) {
        if (!out || length <= 0) return 0;
        const int n = int(std::min<size_t>(size_t(length), paper.size()));
        std::copy_n(paper.begin(), n, out);
        paper.erase(paper.begin(), paper.begin() + n);
        return n;
    }
    /// ROM がプリンタ用に置き換えた文字を、本体の文字コードに戻す（PRTCONV E6FFh の逆）。
    /// O は 30h、0 は F0h、E8h〜EBh（♠♥♦♣）は F5h〜F8h、F1h は F4h、F2h〜F4h は F1h〜F3h で来る。
    /// PC-E500 と同じ置き換えで、8 つの ROM（E200・G802・G813・G815・G850・S・V・VS）で印字して確かめた。
    static uint8_t to_g850(uint8_t c) {
        if (c == 0x30) return 'O';
        if (c == 0xf0) return '0';
        if (c >= 0xf5 && c <= 0xf8) return uint8_t(c - 0x0d);
        if (c == 0xf4) return 0xf1;
        if (c >= 0xf1 && c <= 0xf3) return uint8_t(c + 1);
        return c;
    }

private:
    enum Phase { Idle, Device, Data } phase = Idle, resume = Idle;
    bool old_busy = false, old_xout = false;        // 線の前の状態。つないでいない間も追う（High のままつないでも、始まりとみなさない）
    uint64_t last = 0;
    int bits = 0;
    uint8_t value = 0;
    std::vector<uint8_t> line;
    std::deque<uint8_t> paper;
    void take(bool bit) { if (bits < 8) value |= uint8_t(bit) << bits++; }
    void byte(uint8_t b) {
        if (b == 0x0d) {
            while (!line.empty() && line.back() == ' ') line.pop_back();
            for (uint8_t c : line) paper.push_back(to_g850(c));
            paper.push_back('\n');
            while (paper.size() > MaxPaper) paper.erase(paper.begin(), std::find(paper.begin(), paper.end(), '\n') + 1);
            line.clear();
        } else if (b == 0x0e || b == 0x0f) { phase = Idle; ack = false; }
        else if (b >= 0x20 && line.size() < Columns) line.push_back(b);
    }
};

} // namespace g850
