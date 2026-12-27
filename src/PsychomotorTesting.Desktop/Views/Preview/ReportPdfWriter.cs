using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PsychomotorTesting.Desktop.Views.Preview;

// Renders Unicode text and the corporate logo using the installed WPF fonts.
// A dependency-free PDF container embeds each finished A4 page as a high-resolution image.
internal static class ReportPdfWriter
{
    private const double Width=794,Height=1123,Dpi=192,Margin=46,Bottom=1035;
    private static readonly Brush Ink=PreviewUi.Ink,Muted=PreviewUi.Muted,Red=PreviewUi.Red,
        Pale=PreviewUi.B("#F7F6F4"),Rule=PreviewUi.B("#E6E1DD"),Warning=PreviewUi.B("#8F251E");
    private sealed record Page(byte[] Data,int PixelWidth,int PixelHeight);
    // Saving on a background thread keeps the window and the spinner moving while a long report is written.
    // Only the Latin text path can do this, because the Unicode path draws with window objects.
    internal static async Task SaveAsync(string path,AssessmentReport report)
    {
        if(!VectorReportPdf.CanRender(report)){Save(path,report);return;}
        var logo=VectorReportPdf.PrepareLogo();
        await Task.Run(()=>VectorReportPdf.Save(path,report,logo));
    }
    internal static void Save(string path,AssessmentReport report)
    {
        if(VectorReportPdf.CanRender(report)){VectorReportPdf.Save(path,report);return;}
        var pages=Render(report);
        // Build the complete document before opening a destination file.
        using var pdf=new MemoryStream();
        void Ascii(string s)=>pdf.Write(Encoding.ASCII.GetBytes(s));
        var count=2+pages.Count*3;
        var offsets=new long[count+1];
        void Obj(int n,string value){offsets[n]=pdf.Position;Ascii($"{n} 0 obj\n{value}\nendobj\n");}
        void Stream(int n,string dictionary,byte[] bytes)
        {
            offsets[n]=pdf.Position;Ascii($"{n} 0 obj\n<< {dictionary} /Length {bytes.Length} >>\nstream\n");
            pdf.Write(bytes);Ascii("\nendstream\nendobj\n");
        }
        Ascii("%PDF-1.4\n");
        pdf.Write(new byte[]{37,226,227,207,211,10});
        Obj(1,"<< /Type /Catalog /Pages 2 0 R >>");
        Obj(2,$"<< /Type /Pages /Count {pages.Count} /Kids [{string.Join(" ",Enumerable.Range(0,pages.Count).Select(i=>$"{3+i*3} 0 R"))}] >>");
        for(int i=0;i<pages.Count;i++)
        {
            var n=3+i*3;var page=pages[i];
            Obj(n,$"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595.276 841.890] /Resources << /XObject << /Im0 {n+1} 0 R >> >> /Contents {n+2} 0 R >>");
            Stream(n+1,$"/Type /XObject /Subtype /Image /Width {page.PixelWidth} /Height {page.PixelHeight} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode",page.Data);
            Stream(n+2,"",Encoding.ASCII.GetBytes("q\n595.276 0 0 841.890 0 0 cm\n/Im0 Do\nQ\n"));
        }
        var start=pdf.Position;
        Ascii($"xref\n0 {count+1}\n0000000000 65535 f \n");
        for(int i=1;i<=count;i++)Ascii(offsets[i].ToString("D10",CultureInfo.InvariantCulture)+" 00000 n \n");
        Ascii($"trailer\n<< /Size {count+1} /Root 1 0 R >>\nstartxref\n{start}\n%%EOF\n");
        // Never overwrite a previous export. Remove only a newly created partial file if writing fails.
        bool created=false;
        try
        {
            using var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            created=true;pdf.Position=0;pdf.CopyTo(f);f.Flush(true);
        }
        catch{if(created)try{File.Delete(path);}catch(Exception ex){DiagnosticLog.Fault("report-partial-file-delete",ex);}throw;}
    }

    private static List<Page> Render(AssessmentReport report)
    {
        var pages=new List<Page>();
        DrawingVisual visual=null!;DrawingContext dc=null!;double y=0;
        var font=new FontFamily("Segoe UI");
        FormattedText Format(string text,double size,Brush brush,bool bold,double maxWidth)
        {
            var ft=new FormattedText(text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                new Typeface(font,FontStyles.Normal,bold?FontWeights.SemiBold:FontWeights.Normal,FontStretches.Normal),size,brush,Dpi/96);
            ft.MaxTextWidth=Math.Max(1,maxWidth);return ft;
        }
        void Draw(string text,double x,double top,double maxWidth,double size,Brush brush,bool bold=false)
            =>dc.DrawText(Format(text,size,brush,bold,maxWidth),new Point(x,top));
        void Rect(Brush b,double x,double top,double width,double h)=>dc.DrawRectangle(b,null,new Rect(x,top,width,h));
        void EndPage()
        {
            Rect(Rule,Margin,1060,Width-2*Margin,1);
            Draw(report.Demo?"FICTIONAL SAMPLE · NOT A REAL ASSESSMENT":"CONFIDENTIAL · DEVELOPMENT REVIEW",Margin,1073,540,12,Muted,true);
            Draw("Page "+(pages.Count+1),690,1073,65,12,Muted);
            dc.Close();
            int px=(int)Math.Ceiling(Width*Dpi/96),py=(int)Math.Ceiling(Height*Dpi/96);
            var bmp=new RenderTargetBitmap(px,py,Dpi,Dpi,PixelFormats.Pbgra32);bmp.Render(visual);
            var encoder=new JpegBitmapEncoder{QualityLevel=95};encoder.Frames.Add(BitmapFrame.Create(bmp));
            using var ms=new MemoryStream();encoder.Save(ms);pages.Add(new(ms.ToArray(),px,py));
        }
        void StartPage()
        {
            visual=new DrawingVisual();dc=visual.RenderOpen();
            Rect(Brushes.White,0,0,Width,Height);Rect(Red,0,0,Width,8);
            var logo=new BitmapImage(new Uri("pack://application:,,,/Assets/Images/AlliedLogo.png",UriKind.Absolute));
            var lw=200d;var lh=lw*logo.PixelHeight/logo.PixelWidth;
            if(lh>70){lw*=70/lh;lh=70;}
            dc.DrawImage(logo,new Rect(Margin,30,lw,lh));
            var org=Format(report.Organization,16,Ink,true,Width-300-Margin);
            dc.DrawText(org,new Point(300,32));
            Draw("Psychomotor Testing",300,36+org.Height,Width-300-Margin,14,Muted);
            y=Math.Max(113,66+org.Height);
            Draw(report.Demo?"Sample Assessment Report":"Assessment Report",Margin,y,Width-2*Margin,28,Ink,true);y+=43;
            var msg=Format(report.Warning,13,Warning,true,Width-2*Margin-28);
            dc.DrawRoundedRectangle(PreviewUi.B("#FBEDEA"),null,new Rect(Margin,y,Width-2*Margin,msg.Height+20),8,8);
            dc.DrawText(msg,new Point(Margin+14,y+10));y+=msg.Height+36;
            if(pages.Count>0)
            {
                var identity=Format(report.Session+" · "+report.Candidate,14,Muted,true,Width-2*Margin);
                dc.DrawText(identity,new Point(Margin,y));y+=identity.Height+15;
            }
        }
        void Ensure(double h){if(y+h>Bottom){EndPage();StartPage();}}
        void Line(string text,double size=15,bool bold=false,Brush? brush=null,double indent=0)
        {
            var f=Format(text,size,brush??Ink,bold,Width-2*Margin-indent);
            Ensure(f.Height+7);
            dc.DrawText(f,new Point(Margin+indent,y));y+=f.Height+7;
        }
        void Section(ReportSection section)
        {
            var title=Format(section.Title,18,Ink,true,Width-2*Margin-32);
            var block=Format(section.Summary,15,Ink,true,Width-2*Margin-32);
            var state=Format(section.Status,12,Muted,false,Width-2*Margin-32);
            // Keep header with its first detail; continuation pages repeat report identity.
            var first=section.Lines.Length>0?Format(section.Lines[0],14,Ink,false,Width-2*Margin-16).Height:0;
            Ensure(title.Height+block.Height+state.Height+first+70);
            double head=title.Height+block.Height+state.Height+34;
            dc.DrawRoundedRectangle(Pale,null,new Rect(Margin,y,Width-2*Margin,head),9,9);
            Rect(Red,Margin+1,y+10,4,head-20);
            dc.DrawText(title,new Point(Margin+16,y+10));
            dc.DrawText(block,new Point(Margin+16,y+title.Height+15));
            dc.DrawText(state,new Point(Margin+16,y+title.Height+block.Height+20));
            y+=head+9;
            foreach(var detail in section.Lines)
            {
                var f=Format(detail,14,Ink,false,Width-2*Margin-16);
                if(y+f.Height+7>Bottom){EndPage();StartPage();Line(section.Title+" — continued",15,true,Red);}
                dc.DrawText(f,new Point(Margin+8,y));y+=f.Height+7;
            }
            y+=13;
        }
        StartPage();
        Line(report.Candidate,23,true);
        Line("Candidate ID: "+report.CandidateId+"   |   Session: "+report.Session,14,false,Muted);
        Line("Date: "+report.Date+"   |   "+report.Mode+"   |   "+report.Status,14,false,Muted);
        Line("Current norm group: "+report.Norm,14,false,Muted);
        Line("Scoring version: "+PsychomotorTesting.Core.Scoring.ScoringSpec.Version,14,false,Muted);
        if(!string.IsNullOrWhiteSpace(report.Reason))Line("Interruption: "+report.Reason,14,false,Warning);
        y+=13;
        foreach(var section in report.Sections)Section(section);
        Ensure(100);Line("Interpretation",18,true);Line(report.Interpretation,13,false,Muted);
        EndPage();return pages;
    }
}
