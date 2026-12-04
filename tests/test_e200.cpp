// E200 系・G813 のコアの試験：ROM を起動し、キーを押して液晶を文字の絵で出す（環境変数 KIND で系統：1 = E200 系（G813 も）、2 = G815）。
// 使い方: test_e200 <ROM> [キー番号 ...]   （キー番号は g850.h の GK_*。0 は 1 秒待つ）
//         test_e200 <ROM> probe <前に押すキー番号,...>   （状態を保存し、キーを 1 つずつ押した直後の液晶を出す）
#include "../src/native/g850.h"
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <string>
#include <vector>
using g850::Machine;
static void show(Machine &m, int rows = 32) {
    uint8_t px[144 * 48];
    m.pixels(px);
    for (int y = 0; y < rows; y++) {
        if (y % 8 == 7) continue;
        for (int x = 0; x < 144; x++) if (x % 6 != 5) putchar(px[y * 144 + x] ? '#' : '.'); else putchar(' ');
        putchar('\n');
    }
    uint32_t s = m.symbols();
    printf("symbols:");
    for (int i = 0; i < Machine::SymbolCount; i++) if (s >> i & 1) printf(" %s", Machine::symbol_name(i));
    printf("  PC=%04X off=%d\n", m.reg(8), m.off());
}
// ROM の 5x7 の字形（20h から 1 字 5 バイト）。'A' の形（7C 12 11 12 7C）から探す
static std::vector<uint8_t> romv;
static int font = -1;
static void find_font() {
    const uint8_t a[5] = {0x7c, 0x12, 0x11, 0x12, 0x7c};
    for (size_t i = 0; i + 5 <= romv.size(); i++)
        if (!memcmp(&romv[i], a, 5)) { font = int(i) - (0x41 - 0x20) * 5; return; }
}
static void text(Machine &m) {
    uint8_t px[144 * 48];
    m.pixels(px);
    for (int row = 0; row < 4; row++) {
        std::string line;
        for (int col = 0; col < 24; col++) {
            uint8_t c5[5];
            for (int x = 0; x < 5; x++) { uint8_t b = 0; for (int y = 0; y < 7; y++) if (px[(row * 8 + y) * 144 + col * 6 + x]) b |= 1 << y; c5[x] = b; }
            char ch = '?';
            if (font >= 0) for (int c = 0x20; c < 0x100; c++) if (!memcmp(&romv[font + (c - 0x20) * 5], c5, 5)) { ch = c < 0x80 ? char(c) : '~'; break; }
            if (!c5[0] && !c5[1] && !c5[2] && !c5[3] && !c5[4]) ch = ' ';
            line += ch;
        }
        printf("|%s|\n", line.c_str());
    }
    uint32_t s = m.symbols();
    printf("symbols:");
    for (int i = 0; i < Machine::SymbolCount; i++) if (s >> i & 1) printf(" %s", Machine::symbol_name(i));
    printf("\n");
}
static const int Hz = 4000000;
static void tap(Machine &m, int k) { m.key(k, true); m.run(Hz / 10); m.key(k, false); m.run(Hz / 10); }
int main(int argc, char **argv) {
    if (argc < 2) return 2;
    FILE *f = fopen(argv[1], "rb");
    if (!f) return 2;
    std::vector<uint8_t> rom(1 << 20);
    size_t n = fread(rom.data(), 1, rom.size(), f);
    fclose(f);
    romv.assign(rom.begin(), rom.begin() + n);
    find_font();
    Machine m;
    if (!m.init(g850::Kind(atoi(getenv("KIND")?getenv("KIND"):"1")), rom.data(), n)) { puts("init failed"); return 1; }
    m.boot();
    m.run(Hz * 2);
    if (argc >= 3 && !strcmp(argv[2], "probe")) {
        if (argc >= 4) for (char *p = strtok(argv[3], ","); p; p = strtok(nullptr, ",")) { int k = atoi(p); if (k) tap(m, k); else m.run(Hz); }
        m.run(Hz);
        printf("== start\n"); text(m);
        std::vector<uint8_t> st(m.state_size());
        m.state_save(st.data());
        for (int k = 1; k < Machine::GK_COUNT; k++) {
            m.state_load(st.data(), st.size());
            tap(m, k);
            m.run(Hz / 2);
            printf("== key %d\n", k);
            text(m);
        }
        return 0;
    }
    for (int i = 2; i < argc; i++) { int k = atoi(argv[i]); if (k) tap(m, k); else m.run(Hz); }
    m.run(Hz);
    show(m);
    text(m);
    return 0;
}
