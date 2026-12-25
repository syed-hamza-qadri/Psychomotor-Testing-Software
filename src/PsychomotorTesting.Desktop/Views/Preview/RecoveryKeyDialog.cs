using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static PsychomotorTesting.Desktop.Views.Preview.PreviewUi;
namespace PsychomotorTesting.Desktop.Views.Preview;
internal sealed class RecoveryKeyDialog:Window
{
    internal string KeyText{get;private set;}="";
    internal RecoveryKeyDialog(Window? owner,string? generated)
    {
        if(owner?.IsVisible==true)Owner=owner;Title=generated!=null?"Portable backup recovery key":"Restore portable backup";
        WindowStartupLocation=Owner!=null?WindowStartupLocation.CenterOwner:WindowStartupLocation.CenterScreen;
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=Owner==null;
        AllowsTransparency=true;Background=Brushes.Transparent;Width=590;SizeToContent=SizeToContent.Height;ApplyTheme(this);
        var field=Input(generated??"",510);field.FontFamily=new FontFamily("Consolas");field.MaxLength=64;field.IsReadOnly=generated!=null;
        var message=Note(generated!=null?"Store this recovery key securely, separately from the backup. It cannot be recovered if lost. Anyone with both the backup and key can restore the database.":"Enter the 64-character recovery key. Restore only works in a new application data profile; existing data is never overwritten.");
        var error=Note("");var ack=Check("I have securely recorded the recovery key.");
        var content=Stack(Text(Title,22,true),Gap(),message,Gap(),field,Gap());
        if(generated!=null)
        {
            content.Children.Add(Button("Copy recovery key",()=>{try{Clipboard.SetText(field.Text);error.Text="Copied. Clear the clipboard when finished.";}catch{error.Text="Clipboard is busy; select and copy the key manually.";}}));
            content.Children.Add(ack);
        }
        content.Children.Add(error);content.Children.Add(Gap());
        content.Children.Add(Row(Button("Cancel",()=>DialogResult=false),Button(generated!=null?"Create backup":"Restore",()=>{
            if(generated!=null&&ack.IsChecked!=true){error.Text="Confirm the recovery key has been recorded.";return;}
            if(field.Text.Length!=64||!field.Text.All(char.IsAsciiHexDigit)){error.Text="Enter a valid 64-character hexadecimal recovery key.";return;}
            KeyText=field.Text;DialogResult=true;
        },true)));
        Content=new Border{Background=Brushes.White,CornerRadius=new CornerRadius(18),BorderBrush=B("#EBE3E1"),BorderThickness=new Thickness(1),Padding=new Thickness(24),Margin=new Thickness(10),Child=content};
    }
}
