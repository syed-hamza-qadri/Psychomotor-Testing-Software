using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static PsychomotorTesting.Desktop.Views.Preview.PreviewUi;

namespace PsychomotorTesting.Desktop.Views.Preview;

internal sealed class LogoutConfirmationWindow : Window
{
    internal LogoutConfirmationWindow(Window owner)
    {
        Owner=owner;
        Title="Confirm logout";
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        WindowStyle=WindowStyle.None;
        ResizeMode=ResizeMode.NoResize;
        ShowInTaskbar=false;
        AllowsTransparency=true;
        Background=Brushes.Transparent;
        Width=440;
        SizeToContent=SizeToContent.Height;
        ApplyTheme(this);
        var cancel=Button("Stay signed in",()=>DialogResult=false);
        cancel.IsCancel=true;
        var confirm=Button("Log out",()=>DialogResult=true,true);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        cancel.Margin=new Thickness(0,0,10,0);
        actions.Children.Add(cancel);actions.Children.Add(confirm);
        var title=Text("Log out?",22,true);
        var panel=Stack(title,Gap(8),Note("You will return to the sign-in screen. Unsaved changes will not be kept."),Gap(26),actions);
        Content=new Border{Background=Brushes.White,BorderBrush=B("#EBE3E1"),BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(18),Padding=new Thickness(28),Margin=new Thickness(10),Child=panel,
            Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Color.FromRgb(30,25,22),BlurRadius=18,ShadowDepth=3,Opacity=.23}};
        Loaded+=(_,_)=>cancel.Focus();
    }
}
