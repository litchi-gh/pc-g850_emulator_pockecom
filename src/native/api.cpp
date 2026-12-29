// SPDX-License-Identifier: GPL-2.0-or-later
// g850core.dll の公開 API（C# の src/shared/Core.cs の Native から呼ぶ）。
#include "g850.h"
#include <algorithm>
#include <new>

#ifdef _WIN32
#define API extern "C" __declspec(dllexport)
#else
#define API extern "C" __attribute__((visibility("default")))
#endif

using g850::Machine;

/// ROM を読んで本体を作り、電源を入れる。kind は 0 = PC-G850 系、1 = PC-E200 系、2 = PC-G815 系。形が違えば NULL。
API Machine *g850_create(const uint8_t *rom, int size, int kind) {
    if (!rom || size <= 0 || kind < 0 || kind > 2) return nullptr;
    auto *m = new (std::nothrow) Machine();
    if (!m) return nullptr;
    if (!m->init(g850::Kind(kind), rom, size_t(size))) { delete m; return nullptr; }
    m->boot();
    return m;
}
API void g850_destroy(Machine *m) { delete m; }
/// RESET ボタン（RAM は残る）。
API void g850_reset(Machine *m) { m->boot(); }
/// cycles ステートだけ進める（常に 0）。
API int g850_run(Machine *m, int cycles) { if (cycles > 0) m->run(uint32_t(cycles)); return 0; }
API uint32_t g850_clock(Machine *m) { return m->clock_hz(); }
API uint64_t g850_cycles(Machine *m) { return m->cycles(); }
API int g850_rom_banks(Machine *m) { return m->rom_banks(); }
/// キー（Machine::GK_*）を押す・離す。
API void g850_key(Machine *m, int code, int down) { m->key(code, down != 0); }
API void g850_release_keys(Machine *m) { m->release_keys(); }
/// 状態のビット：1 電源 OFF。
API int g850_status(Machine *m) { return m->off() ? 1 : 0; }
/// 液晶のドットの行数（G850 系は 48、E200・G815 系は 32）。幅は 144。
API int g850_lcd_height(Machine *m) { return m->height(); }
/// 144 x g850_lcd_height のドット（1 = 点灯）。
API void g850_pixels(Machine *m, uint8_t *out) { m->pixels(out); }
/// 前の呼び出しから点いていた時間の割合（0〜255）。
API void g850_pixels_duty(Machine *m, uint8_t *out) { m->pixels_duty(out); }
/// 前の呼び出しから、液晶の走査で行が選ばれたときに点いていた割合（0〜255。Machine::pixels_scan）。
API void g850_pixels_scan(Machine *m, uint8_t *out) { m->pixels_scan(out); }
/// 表示シンボルのビット（Machine::symbol_name の順）。
API uint32_t g850_symbols(Machine *m) { return m->symbols(); }
/// 48kHz の音（16 ビット）を取り出す。返り値は個数。
API int g850_audio(Machine *m, int16_t *out, int count) {
    static thread_local uint8_t levels[65536];
    int n = m->audio(levels, std::min(count, int(sizeof levels)));
    for (int i = 0; i < n; i++) out[i] = levels[i] ? 6000 : -6000;
    return n;
}
/// レジスタ（g850.cpp の Machine::reg の番号）。
API uint32_t g850_reg(Machine *m, int id) { return m->reg(id); }
/// レジスタに書く（番号は g850_reg と同じ。0〜14）。
API void g850_set_reg(Machine *m, int id, uint32_t value) { m->set_reg(id, value); }
/// 今の番地の割り当てでメモリを読む（I/O には触れない）。
API int g850_dump(Machine *m, int address, uint8_t *out, int length) {
    if (address < 0 || length < 0 || length > 0x10000 || address > 0x10000 - length) return 0;   // 引き算で比べる（足すとあふれる）
    for (int i = 0; i < length; i++) out[i] = m->peek(uint16_t(address + i));
    return 1;
}
/// RAM（0000〜7FFF）に書く。範囲が RAM でなければ何もしない（0）。
API int g850_write(Machine *m, int address, const uint8_t *data, int length) {
    if (address < 0 || length < 0 || length > Machine::RamSize || address > Machine::RamSize - length) return 0;   // 7FFFFFFFh などで足し算があふれて通らないように
    std::memcpy(m->ram() + address, data, size_t(length));
    return 1;
}
/// RAM 32KB の読み書き（write=1 で書く）。
API int g850_memory(Machine *m, uint8_t *data, int size, int write) {
    if (size != Machine::RamSize) return 0;
    if (write) std::memcpy(m->ram(), data, size_t(size));
    else std::memcpy(data, m->ram(), size_t(size));
    return 1;
}
API int g850_state_size(Machine *m) { return int(m->state_size()); }
API int g850_save(Machine *m, uint8_t *out, int size) {
    if (size < int(m->state_size())) return 0;
    return m->state_save(out) ? 1 : 0;
}
/// 状態の、時間とともに進むだけの欄を 0 にしたもの（自動保存が、変わったかを比べる）。
API int g850_save_timeless(Machine *m, uint8_t *out, int size) {
    if (size < int(m->state_size())) return 0;
    return m->state_save(out, true) ? 1 : 0;
}
API int g850_load(Machine *m, const uint8_t *data, int size) { return m->state_load(data, size_t(size)) ? 1 : 0; }
API int g850_symbol_count() { return Machine::SymbolCount; }
// ---- デバッガ（g850dbg が使う）----
/// ブレークポイント（count 個の番地。0 個で全部外す）。
API void g850_debug_breakpoints(Machine *m, const uint32_t *list, int count) { if (m) m->set_breakpoints(list, count); }
/// run と同じに動かし、命令の前ごとにブレークポイントを見る（flags の bit 0：最初の命令では見ない）。depth が 0 以上なら、
/// 呼び出しの記録がそれより少なくなったら止まる。戻り値 0 サイクルを使った、2 ブレークポイント（その命令はまだ）、
/// 3 depth に戻った、4 監視している番地を読んだ（その命令は実行済み。番地は g850_debug_read_hit）、-1 引数が違う。
API int g850_debug_run(Machine *m, int cycles, int flags, int depth) {
    if (!m || cycles < 0 || cycles > 100000000) return -1;
    return m->debug_run(uint32_t(cycles), (flags & 1) != 0, depth);
}
/// 1 命令。戻り値は 0。
API int g850_debug_step(Machine *m) { if (!m) return -1; m->debug_step(); return 0; }
/// 呼び出しの記録を out に（1 つ 4 語：呼んだ番地・飛び先・SP・割り込みなら 1）古い順に max 個まで書き、全部の数を返す。
API int g850_debug_frames(Machine *m, uint32_t *out, int max) {
    if (!m) return 0;
    const auto &f = m->frames();
    const int n = int(f.size());
    for (int i = 0; out && i < n && i < max; i++) { out[i * 4] = f[i].site; out[i * 4 + 1] = f[i].target; out[i * 4 + 2] = f[i].sp; out[i * 4 + 3] = f[i].interrupt; }
    return n;
}
API void g850_debug_clear_frames(Machine *m) { if (m) m->clear_frames(); }
/// entry を呼ぶ：戻り先 returnAddress を SP に積み、HALT を解いて飛ぶ。電源 OFF なら 0。
API int g850_debug_call(Machine *m, int entry, int returnAddress) { return m && m->debug_call(uint16_t(entry), uint16_t(returnAddress)) ? 1 : 0; }
API void g850_debug_halt(Machine *m, int on) { if (m) m->set_halt(on != 0); }
/// 読み出しの監視（count 個の番地。0 個で外す）。after が 0 以上なら、読んだ命令のあとの PC がその番地のときだけ止まる。
API void g850_debug_watch_reads(Machine *m, const uint32_t *list, int count, int after) { if (m) m->watch_reads(list, count, after); }
API int g850_debug_read_hit(Machine *m) { return m ? m->read_hit() : -1; }
/// 状態のビット：0 電源 OFF、1 HALT。
API int g850_debug_status(Machine *m) { return m ? (m->off() ? 1 : 0) | (m->reg(17) ? 2 : 0) : 0; }

// ---- 11 ピンの SIO の相手（sio.h。PC-G850 系、PC-E200 系、PC-G813、PC-G815）----
/// つなぐ（on = 1）・外す（0）。外すと送っていないバイトは捨てる。本体がなければ 0。
API int g850_sio_connect(Machine *m, int on) {
    if (!m) return 0;
    m->sio().connect(on != 0);
    return 1;
}
/// 本体へ送るバイトを待ち行列に入れる（入れた数）。つないでいなければ 0。
API int g850_sio_send(Machine *m, const uint8_t *data, int length) { return m ? m->sio().send(data, length) : 0; }
/// 本体が送ったバイトを取り出す（取り出した数）。
API int g850_sio_receive(Machine *m, uint8_t *out, int max) { return m ? m->sio().receive(out, max) : 0; }
/// 状態：bit 0 つないでいる、bit 1 本体が 1 バイトを送っている途中、bit 2 本体へ 1 バイトを送っている途中。
API int g850_sio_status(Machine *m) {
    if (!m) return 0;
    auto &s = m->sio();
    return (s.connected ? 1 : 0) | (s.tx_frame ? 2 : 0) | (s.rx_frame ? 4 : 0);
}
/// まだ本体へ送っていないバイトの数。
API int g850_sio_pending(Machine *m) { return m ? int(m->sio().input.size()) : 0; }
/// ストップビットの位置がスペースだった（バイトにしなかった）回数。
API int g850_sio_errors(Machine *m) { return m ? int(m->sio().framing_errors) : 0; }
/// 本体へ送っていないバイトを捨てる。
API void g850_sio_clear(Machine *m) { if (m) m->sio().input.clear(); }

// ---- CE-126P（ce126p.h）----
/// 1 行の桁数。
API int g850_printer_columns() { return g850::Ce126p::Columns; }
/// つなぐ（on = 1）・外す（0）。送りかけの行は捨てる。
API void g850_printer_connect(Machine *m, int on) {
    if (!m) return;
    m->printer().reset();
    m->printer().connected = on != 0;
}
/// つないでいれば 1（SIO の相手をつないでいて応えない間も 1）。
API int g850_printer_status(Machine *m) { return m && m->printer().connected ? 1 : 0; }
/// 印字された行（本体の文字コード、各行は '\n' で終わる）を取り出す（取り出したバイト数）。
API int g850_printer_read(Machine *m, uint8_t *out, int length) { return m ? m->printer().read(out, length) : 0; }

// ---- カセットの相手（cassette.h。PC-G850 系、PC-E200 系、PC-G813、PC-G815）----
// 時間は CPU のサイクル数（g850_clock の Hz）、レベルは 0 か 1。バイトやヘッダーはここでは解読しない（C# の Tape.cs）。
/// デッキをつなぐ（on = 1）・外す（0）。外すと録音を終え、再生を止める。本体がなければ 0。
API int g850_tape_connect(Machine *m, int on) { return m && m->tape().connect(on != 0, m->cycles()) ? 1 : 0; }
/// 再生する区間を置き換える（append = 0）・後ろに足す（1）。count = 0 で置き換えると空にする。できなければ 0。
API int g850_tape_load(Machine *m, const uint32_t *durations, const uint8_t *levels, int count, int append) {
    if (!m || count < 0 || (count && (!durations || !levels))) return 0;
    std::vector<CassettePulse> pulses(static_cast<size_t>(count));
    for (int i = 0; i < count; i++) pulses[size_t(i)] = {durations[i], levels[i] != 0};
    return (append ? m->tape().appendInput(pulses) : m->tape().load(pulses)) ? 1 : 0;
}
/// 再生を始める。できなければ 0（つないでいない、録音中、区間がない）。
API int g850_tape_play(Machine *m) { return m && m->tape().play(m->cycles()) ? 1 : 0; }
/// 録音を始める（XOUT の今のレベルから）。できなければ 0。
API int g850_tape_record(Machine *m) { return m && m->tape().startRecording(m->cycles(), m->xout()) ? 1 : 0; }
/// 録音と再生を止める（再生の位置は残す）。
API int g850_tape_stop(Machine *m) {
    if (!m) return 0;
    bool okay = m->tape().stopRecording(m->cycles());
    return m->tape().stopPlayback(m->cycles()) && okay ? 1 : 0;
}
/// 状態のビット：0 つないでいる、1 再生中、2 録音中、6 ROM がテープを読もうとしている（3〜5 は使わない）。
API int g850_tape_status(Machine *m) {
    if (!m) return 0;
    auto &t = m->tape();
    return (t.connected() ? 1 : 0) | (t.playing() ? 2 : 0) | (t.recording() ? 4 : 0) | (m->tape_listening() ? 64 : 0);
}
/// 記録した区間を古い順に取り出し、取り出した分を消す（取り出した数）。
API int g850_tape_read(Machine *m, uint32_t *durations, uint8_t *levels, int count) {
    if (!m || !durations || !levels || count < 0) return 0;
    int copied = 0;
    CassettePulse pulse{};
    while (copied < count && m->tape().read(&pulse, 1)) {
        durations[copied] = pulse.cycles;
        levels[copied] = pulse.high ? 1 : 0;
        copied++;
    }
    return copied;
}

/// 表示シンボルの名前（g850_symbols のビットの順）。
API const char *g850_symbol_name(int i) { return Machine::symbol_name(i); }
