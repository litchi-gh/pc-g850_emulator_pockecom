// コアの試験：ROM を起動し、メモリの初期化に答えて 1+2 を計算する。
// 状態と RAM を写した所から同じキーを 2 回打ち、2 回の状態・RAM・液晶が同じかを確かめる（状態に入れ忘れた値があると違う）。
// 使い方: test_core <ROM>。終了コード 0 = 成功、1 = 失敗、2 = 使い方
#include "../src/native/g850.h"
#include <algorithm>
#include <cstdio>
#include <vector>
using g850::Machine;
static void show(Machine &m) {
    uint8_t px[144 * 48];
    m.pixels(px);
    for (int y = 0; y < 48; y++) {
        for (int x = 0; x < 144; x++) putchar(px[y * 144 + x] ? '#' : '.');
        putchar('\n');
    }
    uint32_t s = m.symbols();
    printf("symbols:");
    for (int i = 0; i < Machine::SymbolCount; i++) if (s >> i & 1) printf(" %s", Machine::symbol_name(i));
    printf("  PC=%04X off=%d\n", m.reg(8), m.off());
}
static void tap(Machine &m, int k) { const uint32_t t = m.clock_hz() / 20; m.key(k, true); m.run(t); m.key(k, false); m.run(t); }
// 状態と RAM（状態ファイルに RAM は入らない）。
static std::vector<uint8_t> snapshot(Machine &m) {
    std::vector<uint8_t> out(m.state_size() + Machine::RamSize);
    m.state_save(out.data());
    std::copy(m.ram(), m.ram() + Machine::RamSize, out.begin() + m.state_size());
    return out;
}
// 1+2 を打って 1 秒進め、そのあとの状態・RAM・液晶を返す。
static std::vector<uint8_t> sum(Machine &m) {
    for (int k : {Machine::GK_1, Machine::GK_PLUS, Machine::GK_2, Machine::GK_RETURN}) tap(m, k);
    m.run(m.clock_hz());
    auto out = snapshot(m);
    out.resize(out.size() + 144 * 48);
    m.pixels(out.data() + out.size() - 144 * 48);
    return out;
}
static int fail(Machine &m, const char *what) { show(m); printf("FAIL: %s\n", what); return 1; }
int main(int argc, char **argv) {
    if (argc < 2) return 2;
    FILE *f = fopen(argv[1], "rb");
    if (!f) return 2;
    std::vector<uint8_t> rom(1 << 20);
    size_t n = fread(rom.data(), 1, rom.size(), f);
    fclose(f);
    Machine m;
    if (!m.init(g850::Kind::G850, rom.data(), n)) { puts("FAIL: init"); return 1; }
    m.boot();
    m.run(m.clock_hz() * 2);
    // MEMORY CLEAR? に Y、BASIC の RUN モードへ。
    tap(m, Machine::GK_Y); m.run(m.clock_hz());
    tap(m, Machine::GK_BASIC); m.run(m.clock_hz() / 2);
    const size_t state = m.state_size(), lcd = state + Machine::RamSize;
    auto start = snapshot(m);
    auto first = sum(m);
    if (m.off()) return fail(m, "the machine turned off");
    // 答え（3.）は 3 行目（ドットの 16〜23 行）の右端に出る。
    size_t lit = 0;
    for (size_t i = lcd + 16 * 144; i < lcd + 24 * 144; i++) lit += first[i] != 0;
    if (lit == 0) return fail(m, "no answer on the third line");
    std::copy(start.begin() + state, start.end(), m.ram());
    if (!m.state_load(start.data(), state)) return fail(m, "state_load");
    auto second = sum(m);
    if (first != second) {
        size_t at = 0;
        while (first[at] == second[at]) at++;
        printf("first difference at byte %zu (%s)\n", at, at < state ? "the state" : at < lcd ? "RAM" : "the LCD");
        return fail(m, "the run after state_load differs from the run before");
    }
    show(m);
    puts("Core: OK (1+2, state round trip)");
    return 0;
}
