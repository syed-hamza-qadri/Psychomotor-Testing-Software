using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static PsychomotorTesting.Desktop.Views.Preview.PreviewUi;

namespace PsychomotorTesting.Desktop.Views.Preview;

internal static class ThemedDialog
{
    internal static bool Confirm(Window? owner,string title,string message,string action="Continue")
        => Show(owner,title,message,action,true);
    internal static void Info(Window? owner,string title,string message)
        => Show(owner,title,message,"OK",false);
    private static bool Show(Window? owner,string title,string message,string action,bool confirm)
    {
        var w=new Window{Title=title,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
            AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,Width=490,
            SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterScreen};
        var parent=owner;
        if(parent?.IsVisible!=true)parent=parent?.Owner;
        if(parent?.IsVisible==true){w.Owner=parent;w.WindowStartupLocation=WindowStartupLocation.CenterOwner;}
        ApplyTheme(w);
        var ok=Button(action,()=>w.DialogResult=true,true);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        Button? cancel=null;
        if(confirm){cancel=Button("Cancel",()=>w.DialogResult=false);cancel.IsCancel=true;cancel.Margin=new Thickness(0,0,10,0);actions.Children.Add(cancel);}
        else ok.IsCancel=true;
        actions.Children.Add(ok);
        var content=Stack(Text(title,22,true),Gap(8),Note(message),Gap(24),actions);
        w.Content=new Border{Background=Brushes.White,BorderBrush=B("#EBE3E1"),BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(18),Padding=new Thickness(28),Margin=new Thickness(10),Child=content,
            Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Color.FromRgb(30,25,22),BlurRadius=18,ShadowDepth=3,Opacity=.23}};
        w.Loaded+=(_,_)=>{(cancel??ok).Focus();};
        return w.ShowDialog()==true;
    }
}
