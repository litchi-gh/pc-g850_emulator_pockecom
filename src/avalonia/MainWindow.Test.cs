// SPDX-License-Identifier: GPL-2.0-or-later
// The hooks the Windows program gives its --shot, --smoke-test and --manual-shots (src/desktop/Program.cs, MainForm's
// Test... members), for this window: Shot.cs and SmokeTest.cs (this folder) use them. Nothing here saves settings or state.
// Windows 版が --shot・--smoke-test・--manual-shots に用意しているもの（src/desktop/Program.cs の MainForm の Test...）を、このウィンドウ用にした。
// このフォルダの Shot.cs・SmokeTest.cs が使う。設定や状態は保存しない。
using Avalonia.Controls;
using Avalonia.Input;
using PcKey=Avalonia.Input.Key;
namespace PokeCom;

internal sealed partial class MainWindow
{
    /// <summary>試験用：本体を seconds 秒分まとめて動かし、描き直す（Windows 版の TestRun）。</summary>
    internal void TestRun(double seconds){RunCycles((int)(KeyInput<HoldBy>.CpuHz*seconds));Draw();}
    // The sound check: frames of a 60th of a second, as the window runs them; the samples made should
    // be 48,000 a second (more means the machine ran ahead of real time and the surplus is cut).
    // 音の確認：1/60 秒ずつ動かし、作られたサンプル数を数える（1秒に 48,000 のはず。多ければ本体が実時間より先に進み、余りが捨てられる）。
    /// <summary>試験用：seconds 秒分動かして、作られたサンプル数と進んだサイクル数を返す。</summary>
    internal (long Samples,ulong Cycles) TestSound(double seconds) {
        var core=TestCore;long samples=0;ulong start=core.Cycles;
        // What the steps before left in the queue is not counted.
        // 前の手順でたまった分は数えない。
        while(Native.g850_audio(core.Handle,soundBuffer,soundBuffer.Length)>0){}
        int count=(int)(seconds*60);
        for(int i=0;i<count;i++){RunCycles(core.ClockHz/60);samples+=Native.g850_audio(core.Handle,soundBuffer,soundBuffer.Length);}
        Draw();return (samples,core.Cycles-start);
    }
    internal void TestPressed(string key,bool down)=>surface.SetPressed(key,down);
    internal void TestView(string name)=>SetView(Enum.Parse<WindowView>(name,true));
    internal void TestModel(string model)=>SetAppearance(model);
    internal void TestAfterimage(bool on,bool real=false)=>surface.SetAfterimage(on,real);
    internal void TestResetPin()=>ResetPin();
    internal Cassette TestCassette=>cassette;
    internal void TestPause()=>TogglePause();
    /// <summary>試験用：本体の seconds 秒を録画して、MP4 を path に移す（保存先は聞かない）。</summary>
    internal async Task TestRecord(double seconds,string path) {
        // The sound made before the start is not part of the recording.
        Native.g850_audio(TestCore.Handle,soundBuffer,soundBuffer.Length);
        var r=await Recorder.Start();recorder=r;
        try {
            for(int i=0;i<seconds*Recorder.Fps;i++){RunCycles(TestCore.ClockHz/Recorder.Fps);r.Audio(soundBuffer,Native.g850_audio(TestCore.Handle,soundBuffer,soundBuffer.Length));Draw();}
        }
        finally{recorder=null;}
        File.Move(await r.Stop(),path,true);
    }
    internal string TestExport(string path)=>WriteProgram(path,TestCore.Basic.List(TestCore));
    /// <summary>試験用：設定を変えて適用する（「設定」の窓の適用と同じ。試験では保存しない）。</summary>
    internal void TestSettings(Func<HardwareSettings,HardwareSettings> edit){ReleaseKeys();ApplySettings(edit(settings));}
    internal HardwareSettings TestCurrentSettings=>settings;
    /// <summary>試験用：データのフォルダ。</summary>
    internal string TestRoot=>root;
    /// <summary>試験用：その外観のときのウィンドウのタイトル。</summary>
    internal static string TestTitle(string model)=>TitleOf(model);
    // The new version as an automatic check finds it (CheckForUpdate without the network): a skipped one is passed over.
    // 自動の確認で見つけた新しい版として知らせる（CheckForUpdate のネットにつながない部分）。通知しないことにした版は知らせない。
    /// <summary>試験用：新しい版をツールバーとメニューに知らせる。</summary>
    internal void TestShowUpdate(Release release)=>Announce(release,false);
    /// <summary>試験用：お知らせの「このバージョンは通知しない」。</summary>
    internal void TestSkipUpdate()=>SkipUpdate();
    /// <summary>試験用：ツールバーのお知らせが見えているか、その文字、右クリックのメニューにあるか。</summary>
    internal (bool Visible,string Text,bool InMenu) TestUpdateNotice=>(updateNotice?.IsVisible==true,
        updateNotice?.Content is StackPanel row && row.Children[1] is TextBlock label?label.Text??"":"",
        available is {} a && TestMenu().Contains(L.T($"新しいバージョン {a.Tag}",$"New version {a.Tag}")));
    /// <summary>試験用：PC のキーを押す・離す（押すときに text があれば、その文字も打つ）。</summary>
    /// <param name="key">PC のキー。</param>
    /// <param name="down">押すなら true。</param>
    /// <param name="text">押したキーが打つ文字（なければ null）。</param>
    internal void TestPcKey(PcKey key,bool down,string? text=null) {
        var modifiers=PcShiftHeld || key is PcKey.LeftShift?KeyModifiers.Shift:KeyModifiers.None;
        RaiseEvent(new KeyEventArgs{RoutedEvent=down?KeyDownEvent:KeyUpEvent,Key=key,KeyModifiers=modifiers});
        if(down && text is not null)RaiseEvent(new TextInputEventArgs{RoutedEvent=TextInputEvent,Text=text});
    }
    /// <summary>試験用：PC の Shift だけで本体の SHIFT を押したままにしているか。</summary>
    internal bool TestPcShiftHeld=>PcShiftHeld;
    /// <summary>試験用：画面の SHIFT を ms ミリ秒押して離す（ボタンを離したときの扱いまで）。</summary>
    /// <param name="ms">押している時間（ミリ秒）。</param>
    internal void TestClickShift(long ms){input.Click("SHIFT",false);input.ClickUp("SHIFT",ms>=LongPressMs);}
    /// <summary>試験用：画面でクリックした SHIFT が押したままか。</summary>
    internal bool TestShiftClicked=>input.Held.Contains(Keyboard.Codes["SHIFT"]);
    /// <summary>試験用：画面のキーを押したままにする・離す（SHIFT を押している間のほかのキー）。</summary>
    /// <param name="name">キーの名前。</param>
    /// <param name="down">押すなら true。</param>
    internal void TestHoldKey(string name,bool down){var by=new HoldBy(PcKey.None,"test");if(down)input.Hold(by,Keyboard.Codes[name],-1);else input.Unhold(by);}
    /// <summary>試験用：右クリックのメニューを作って開く（マニュアルの画像用）。</summary>
    internal ContextMenu TestOpenMenu() {
        var menu=surface.ContextMenu??=new ContextMenu();
        FillMenu(menu,commands);menu.Open(surface);return menu;
    }
}
