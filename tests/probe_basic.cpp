// BASIC のプログラムが RAM にどう入るかを調べる試験。
// 使い方: probe_basic <ROM> <kind 0=G850 1=E200> <出力.ram> [行 ...]
//   ROM を起動して MEMORY CLEAR に Y、PRO モードで行を打ち込み、RAM 32KB をファイルに書く。行が無ければ空のまま書く。
#include "../src/native/g850.h"
#include <cctype>
#include <cstdio>
#include <cstring>
#include <vector>
using g850::Machine;
static int hz = 8000000;
static void tap(Machine &m, int k, bool shift = false) {
    if (shift) { m.key(Machine::GK_SHIFT, true); m.run(hz / 50); }
    m.key(k, true); m.run(hz / 30); m.key(k, false); m.run(hz / 30);
    if (shift) { m.key(Machine::GK_SHIFT, false); m.run(hz / 50); }
}
static void type(Machine &m, char c) {
    using M = Machine;
    static const char *top = "QWERTYU", *mid = "ASDFGHJK", *low = "ZXCVBNM";
    if (isalpha((unsigned char)c)) {
        c = char(toupper(c));
        const char *letters = "QWERTYUASDFGHJKZXCVBNM";
        const int codes[] = {M::GK_Q, M::GK_W, M::GK_E, M::GK_R, M::GK_T, M::GK_Y, M::GK_U, M::GK_A, M::GK_S, M::GK_D, M::GK_F,
                             M::GK_G, M::GK_H, M::GK_J, M::GK_K, M::GK_Z, M::GK_X, M::GK_C, M::GK_V, M::GK_B, M::GK_N, M::GK_M};
        const char *p = strchr(letters, c);
        if (p) { tap(m, codes[p - letters]); return; }
        if (c == 'I') { tap(m, M::GK_I); return; }
        if (c == 'O') { tap(m, M::GK_O); return; }
        if (c == 'P') { tap(m, M::GK_P); return; }
        if (c == 'L') { tap(m, M::GK_L); return; }
    }
    (void)top; (void)mid; (void)low;
    switch (c) {
    case '0': tap(m, M::GK_0); return; case '1': tap(m, M::GK_1); return; case '2': tap(m, M::GK_2); return;
    case '3': tap(m, M::GK_3); return; case '4': tap(m, M::GK_4); return; case '5': tap(m, M::GK_5); return;
    case '6': tap(m, M::GK_6); return; case '7': tap(m, M::GK_7); return; case '8': tap(m, M::GK_8); return;
    case '9': tap(m, M::GK_9); return;
    case ' ': tap(m, M::GK_SPACE); return; case '+': tap(m, M::GK_PLUS); return; case '-': tap(m, M::GK_MINUS); return;
    case '*': tap(m, M::GK_ASTER); return; case '/': tap(m, M::GK_SLASH); return; case '(': tap(m, M::GK_LKAKKO); return;
    case ')': tap(m, M::GK_RKAKKO); return; case '=': tap(m, M::GK_EQUAL); return; case ',': tap(m, M::GK_COMMA); return;
    case ';': tap(m, M::GK_SEMICOLON); return; case '.': tap(m, M::GK_PERIOD); return; case '^': tap(m, M::GK_HAT); return;
    case '!': tap(m, M::GK_Q, true); return; case '"': tap(m, M::GK_W, true); return; case '#': tap(m, M::GK_E, true); return;
    case '$': tap(m, M::GK_R, true); return; case '%': tap(m, M::GK_T, true); return; case '&': tap(m, M::GK_Y, true); return;
    case '\'': tap(m, M::GK_U, true); return; case '<': tap(m, M::GK_I, true); return; case '>': tap(m, M::GK_O, true); return;
    case '@': tap(m, M::GK_P, true); return; case '[': tap(m, M::GK_A, true); return; case ']': tap(m, M::GK_S, true); return;
    case ':': tap(m, M::GK_SEMICOLON, true); return; case '?': tap(m, M::GK_COMMA, true); return;
    case '\n': tap(m, M::GK_RETURN); m.run(hz / 5); return;
    }
    fprintf(stderr, "no key for '%c'\n", c);
}
int main(int argc, char **argv) {
    if (argc < 4) return 2;
    FILE *f = fopen(argv[1], "rb");
    if (!f) return 2;
    std::vector<uint8_t> rom(1 << 20);
    size_t n = fread(rom.data(), 1, rom.size(), f);
    fclose(f);
    int kind = atoi(argv[2]);
    hz = kind ? 4000000 : 8000000;
    Machine m;
    if (!m.init(g850::Kind(kind), rom.data(), n)) { puts("init failed"); return 1; }
    m.boot();
    m.run(hz * 2);
    tap(m, Machine::GK_Y); m.run(hz);
    if (kind) { tap(m, Machine::GK_RETURN); m.run(hz / 2); }
    // PRO モード（G850 は BASIC キーを押すたびに RUN ⇔ PRO、E200 は BASIC の位置のキー（E220 では BASIC と刻印、番号 26））
    tap(m, kind ? Machine::GK_TEXT : Machine::GK_BASIC); m.run(hz / 2);
    if (!kind) { tap(m, Machine::GK_BASIC); m.run(hz / 2); }
    // 行は引数で渡すか、"@ファイル" でファイルから読む（シェルが引数の " を落とすことがあるため）
    for (int i = 4; i < argc; i++) {
        if (argv[i][0] == '@') {
            FILE *lf = fopen(argv[i] + 1, "rb");
            if (!lf) return 2;
            // "!BASIC" の行は BASIC キー（G850 の RUN ⇔ PRO）を押す
            char buf[512];
            while (fgets(buf, sizeof buf, lf)) {
                if (!strncmp(buf, "!BASIC", 6)) { tap(m, Machine::GK_BASIC); m.run(hz / 2); continue; }
                for (char *q = buf; *q; q++) if (*q != '\r') type(m, *q);
            }
            fclose(lf);
            continue;
        }
        for (const char *p = argv[i]; *p; p++) type(m, *p);
        type(m, '\n');
    }
    m.run(hz);
    FILE *o = fopen(argv[3], "wb");
    fwrite(m.ram(), 1, Machine::RamSize, o);
    fclose(o);
    // 画面（確かめるため）
    uint8_t px[144 * 48];
    m.pixels(px);
    uint32_t s = m.symbols();
    printf("symbols:");
    for (int i = 0; i < Machine::SymbolCount; i++) if (s >> i & 1) printf(" %s", Machine::symbol_name(i));
    printf("\n");
    return 0;
}
