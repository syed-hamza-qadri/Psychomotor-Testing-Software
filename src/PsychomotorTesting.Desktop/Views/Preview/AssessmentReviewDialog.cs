using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PsychomotorTesting.Desktop.Modules;
using static PsychomotorTesting.Desktop.Views.Preview.PreviewUi;
namespace PsychomotorTesting.Desktop.Views.Preview;
internal sealed class AssessmentReviewDialog:Window
{
    internal string Reason{get;private set;}="Operator closed the session prompt.";
    internal AssessmentReviewDialog(Window owner,string title,string message,string primary="Continue",bool reasonRequired=false)
    {
        Owner=owner;Title=title;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;
        AllowsTransparency=true;Background=Brushes.Transparent;Width=540;SizeToContent=SizeToContent.Height;
        ApplyTheme(this);
        var body=Stack(Text(title,22,true),Gap(8),Note(message),Gap(18));
        if(reasonRequired)
        {
            var reasons=Select(EndReasons.All,EndReasons.Default,440);
            var other=Input("",440);other.MaxLength=350;other.Visibility=Visibility.Collapsed;
            reasons.SelectionChanged+=(_,_)=>other.Visibility=reasons.SelectedIndex==EndReasons.OtherIndex?Visibility.Visible:Visibility.Collapsed;
            var error=Note("");
            body.Children.Add(Field("Reason for ending assessment",reasons));body.Children.Add(other);body.Children.Add(error);
            body.Children.Add(Row(Button("Cancel",()=>DialogResult=false),Button("End session",()=>{
                if(reasons.SelectedIndex==EndReasons.OtherIndex&&string.IsNullOrWhiteSpace(other.Text)){error.Text="Enter the reason.";return;}
                Reason=reasons.SelectedIndex==EndReasons.OtherIndex?"Other: "+other.Text.Trim().Replace("\r"," ").Replace("\n"," ").Replace("\t"," "):(string)reasons.SelectedItem;
                DialogResult=true;
            },true)));
        }
        else
        {
            body.Children.Add(Row(Button("End session",()=>{
                var confirmation=new AssessmentReviewDialog(this,"End assessment?","Completed results are retained. A full assessment ended for a break, illness or technical issue can be resumed within 24 hours. Any other reason marks it incomplete.",reasonRequired:true);
                if(confirmation.ShowDialog()==true){Reason=confirmation.Reason;DialogResult=false;}
            }),Button(primary,()=>DialogResult=true,true)));
        }
        Content=new Border{Background=Brushes.White,BorderBrush=B("#EBE3E1"),BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(18),Padding=new Thickness(28),Margin=new Thickness(10),Child=body,
            Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Color.FromRgb(30,25,22),BlurRadius=18,ShadowDepth=3,Opacity=.23}};
    }
}
