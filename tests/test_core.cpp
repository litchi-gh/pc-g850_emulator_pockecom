// コアの簡単な試験：ROM を起動して液晶を文字で表示する。キーを押してみる。
// 使い方: test_core <ROM>
#include "../src/native/g850.h"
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
static void tap(Machine &m, int k) { m.key(k, true); m.run(9000000 / 20); m.key(k, false); m.run(9000000 / 20); }
int main(int argc, char **argv) {
    if (argc < 2) return 2;
    FILE *f = fopen(argv[1], "rb");
    if (!f) return 2;
    std::vector<uint8_t> rom(1 << 20);
    size_t n = fread(rom.data(), 1, rom.size(), f);
    fclose(f);
    Machine m;
    if (!m.init(g850::Kind::G850, rom.data(), n)) { puts("init failed"); return 1; }
    m.boot();
    m.run(9000000 * 2);
    show(m);
    // MEMORY CLEAR? に Y、のあと 1+2 =
    tap(m, Machine::GK_Y); m.run(9000000);
    show(m);
    tap(m, Machine::GK_BASIC); tap(m, Machine::GK_1); tap(m, Machine::GK_PLUS); tap(m, Machine::GK_2); tap(m, Machine::GK_RETURN);
    m.run(9000000);
    show(m);
    return 0;
}
