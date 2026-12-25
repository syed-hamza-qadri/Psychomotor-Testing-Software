using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace PsychomotorTesting.Desktop.Views.Preview;

// The logo as a JPEG, ready to put in the PDF.
internal sealed record ReportLogo(byte[] Jpeg,int Width,int Height);

// Saves the report made by ReportPdfBuilder (standard fonts, Latin text). Text the standard fonts cannot show
// (for example Arabic script) is handled by the Unicode renderer in ReportPdfWriter, so no text is lost.
internal static class VectorReportPdf
{
    private static ReportLogo? _logo;
    internal static bool CanRender(AssessmentReport report)=>ReportPdfBuilder.CanRender(report);

    // Needs the window thread (it uses WPF images), so it is called there and kept for later reports.
    internal static ReportLogo PrepareLogo()
    {
        if(_logo is not null)return _logo;
        var logo=new BitmapImage(new Uri("pack://application:,,,/Assets/Images/AlliedLogo.png",UriKind.Absolute));
        // JPEG has no transparency, so the logo is drawn on white first (otherwise clear pixels can turn black).
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()){dc.DrawRectangle(Brushes.White,null,new Rect(0,0,logo.PixelWidth,logo.PixelHeight));dc.DrawImage(logo,new Rect(0,0,logo.PixelWidth,logo.PixelHeight));}
        var onWhite=new RenderTargetBitmap(logo.PixelWidth,logo.PixelHeight,96,96,PixelFormats.Pbgra32);onWhite.Render(visual);
        var jpeg=new JpegBitmapEncoder{QualityLevel=95};jpeg.Frames.Add(BitmapFrame.Create(onWhite));
        using var image=new MemoryStream();jpeg.Save(image);
        return _logo=new ReportLogo(image.ToArray(),logo.PixelWidth,logo.PixelHeight);
    }

    // Does not touch any window object when the logo is given, so it can run on a background thread.
    internal static void Save(string path,AssessmentReport report,ReportLogo? logo=null)
    {
        logo??=PrepareLogo();
        // The whole document is built in memory first, so a failure never leaves a half written file.
        byte[] pdf=ReportPdfBuilder.Build(report,logo.Jpeg,logo.Width,logo.Height);
        bool created=false;
        try{using var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);created=true;f.Write(pdf);f.Flush(true);}
        catch{if(created)try{File.Delete(path);}catch(Exception ex){DiagnosticLog.Fault("report-partial-file-delete",ex);}throw;}
    }
}
