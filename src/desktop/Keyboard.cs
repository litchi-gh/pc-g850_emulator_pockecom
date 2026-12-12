// SPDX-License-Identifier: GPL-2.0-or-later
namespace PokeCom;

internal static partial class Keyboard
{
    /// <summary>文字にならない PC のキーと、本体のキーの対応（Delete は DEL で、MainForm が扱う。Keyboard.Delete）。</summary>
    internal static readonly Dictionary<Keys,string> Special=new() {
        [Keys.Enter]="ENTER",[Keys.Back]="BS",[Keys.Insert]="INS",[Keys.Tab]="TAB",
        [Keys.Left]="LEFT",[Keys.Right]="RIGHT",[Keys.Up]="UP",[Keys.Down]="DOWN",
        [Keys.Escape]="ON/BRK",[Keys.F1]="BASIC",[Keys.F2]="TEXT",[Keys.F3]="CLS",[Keys.F4]="2ndF",[Keys.F5]="ANS",
        [Keys.F6]="CONST",[Keys.F7]="MDF",[Keys.F8]="KANA",[Keys.F9]="CAPS",[Keys.Home]="CLS"
    };
}
