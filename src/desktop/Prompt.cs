// SPDX-License-Identifier: GPL-2.0-or-later
namespace PokeCom;

/// <summary>1行の入力を聞く小さなウィンドウ。</summary>
internal static class Prompt
{
    /// <summary>1行の入力を聞く（取り消しなら null）。</summary>
    /// <param name="owner">親のウィンドウ</param>
    /// <param name="title">題</param>
    /// <param name="question">質問</param>
    /// <param name="value">初めに入れておく値</param>
    internal static string? Ask(IWin32Window owner,string title,string question,string value) {
        using var form=new Form{Text=title,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,StartPosition=FormStartPosition.CenterParent,Font=Fonts.Ui,ClientSize=new Size(420,120),BackColor=Theme.Window,ForeColor=Theme.Text};
        if(ThemedForm.AppIcon is {} icon)form.Icon=icon;
        var label=new Label{Text=question,AutoSize=true,MaximumSize=new Size(390,0),Location=new Point(16,14)};
        var box=new TextBox{Width=140,Font=Fonts.Mono,Text=value,Location=new Point(16,50)};
        var ok=new Button{Text="OK",DialogResult=DialogResult.OK,Location=new Point(236,82),AutoSize=true};
        var cancel=new Button{Text=L.T("キャンセル","Cancel"),DialogResult=DialogResult.Cancel,Location=new Point(320,82),AutoSize=true};
        form.Controls.AddRange([label,box,ok,cancel]);form.AcceptButton=ok;form.CancelButton=cancel;
        return form.ShowDialog(owner)==DialogResult.OK?box.Text:null;
    }
}
