using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace PsychomotorTesting.Desktop.Views.Preview;

// Standard PDF text operators for Latin/ASCII reports. Non-ASCII candidate or
// company text is handled by the existing Unicode WPF renderer without data loss.
internal static class VectorReportPdf
{
    private const double W=595.276,H=841.89,M=36;
    private static string Normalize(string s)=>s.Replace("—","-").Replace("–","-").Replace("·"," | ").Replace("•"," | ").Replace("→"," to ").Replace("’","'").Replace("“","\"").Replace("”","\"");
    private static bool Supported(string s)=>Normalize(s).All(c=>c is '\n' or '\r' or '\t'||c is >= ' ' and <= '~');
    internal static bool CanRender(AssessmentReport r)=>new[]{r.Organization,r.Candidate,r.CandidateId,r.Session,r.Date,r.Mode,r.Norm,r.Status,r.Reason,r.Warning,r.Interpretation}
        .Concat(r.Sections.SelectMany(s=>new[]{s.Title,s.Summary,s.Status}.Concat(s.Lines))).All(Supported);
    private static string N(double v)=>v.ToString("0.###",CultureInfo.InvariantCulture);
    private static string Escape(string s)=>s.Replace("\\","\\\\").Replace("(","\\(").Replace(")","\\)");
    private static IEnumerable<string> Wrap(string value,double size,double width,bool bold)
    {
        // Arial has compatible standard Helvetica metrics; extra 8% width margin
        // prevents minor differences between PDF reader font substitutions.
        var font=new Typeface(new FontFamily("Arial"),FontStyles.Normal,bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal);
        bool Fits(string s)=>new FormattedText(s,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,font,size,Brushes.Black,1).WidthIncludingTrailingWhitespace<=width*.92;
        foreach(string para in Normalize(value).Replace("\r","").Replace("\t"," ").Split('\n'))
        {
            string line="";
            foreach(string word in para.Split(' ',StringSplitOptions.RemoveEmptyEntries))
            {
                string candidate=line.Length>0?line+" "+word:word;
                if(Fits(candidate)){line=candidate;continue;}
                if(line.Length>0){yield return line;line="";}
                foreach(char c in word){if(line.Length>0&&!Fits(line+c)){yield return line;line="";}line+=c;}
            }
            yield return line;
        }
    }
    internal static void Save(string path,AssessmentReport report)
    {
        var contents=new List<byte[]>();StringBuilder sb=null!;double y=0;
        void Text(string text,double x,double baseline,double size,bool bold=false,string color="0.145 0.137 0.129")
            =>sb.Append($"{color} rg BT /{(bold?"F2":"F1")} {N(size)} Tf 1 0 0 1 {N(x)} {N(H-baseline)} Tm ({Escape(text)}) Tj ET\n");
        void Rect(double x,double top,double w,double h,string color)=>sb.Append($"{color} rg {N(x)} {N(H-top-h)} {N(w)} {N(h)} re f\n");
        void End()
        {
            Rect(M,H-51,W-2*M,.7,"0.88 0.86 0.84");
            Text(report.Demo?"FICTIONAL SAMPLE - NOT A REAL ASSESSMENT":"CONFIDENTIAL - DEVELOPMENT REVIEW",M,H-33,9,true);
            Text("Page "+(contents.Count+1),W-84,H-33,9);
            contents.Add(Encoding.ASCII.GetBytes(sb.ToString()));
        }
        void Start()
        {
            sb=new StringBuilder();Rect(0,0,W,6,"0.706 0.059 0.051");
            sb.Append($"q 170 0 0 45 {N(M)} {N(H-75)} cm /Logo Do Q\n");
            y=31;foreach(var line in Wrap(report.Organization,13,W-2*M-185,true)){Text(line,M+185,y,13,true);y+=16;}
            Text("Psychomotor Testing",M+185,y+1,11,false,"0.40 0.37 0.35");
            y=Math.Max(101,y+22);
            Text(report.Demo?"Sample assessment report":"Assessment report",M,y,23,true);y+=17;
            var warning=Wrap(report.Warning,10,W-2*M-22,true).ToArray();
            Rect(M,y,W-2*M,warning.Length*14+14,"0.985 0.93 0.92");
            y+=14;foreach(var line in warning){Text(line,M+11,y,10,true,"0.59 0.12 0.07");y+=14;}y+=12;
            if(contents.Count>0)Line(report.Session+" | "+report.Candidate,10,true);
        }
        void Ensure(double h){if(y+h>H-69){End();Start();}}
        void Line(string value,double size=11,bool bold=false,double indent=0,string color="0.145 0.137 0.129")
        {
            foreach(var line in Wrap(value,size,W-2*M-indent,bold))
            {Ensure(size+7);Text(line,M+indent,y+size,size,bold,color);y+=size+5;}
        }
        Start();
        Line(report.Candidate,18,true);Line("Candidate ID: "+report.CandidateId+" | Session: "+report.Session);
        Line("Date: "+report.Date+" | "+report.Mode+" | "+report.Status);
        Line("Current norm group: "+report.Norm);
        if(!string.IsNullOrWhiteSpace(report.Reason))Line("Interruption: "+report.Reason,11,true);
        y+=9;
        foreach(var s in report.Sections)
        {
            var title=Wrap(s.Title,14,W-2*M-20,true).ToArray();
            var summary=Wrap(s.Summary,12,W-2*M-20,true).ToArray();
            var state=Wrap(s.Status,10,W-2*M-20,false).ToArray();
            double header=title.Length*18+summary.Length*16+state.Length*14+20;
            Ensure(header+33);
            Rect(M,y,W-2*M,header,"0.968 0.964 0.957");Rect(M,y+4,3,header-8,"0.706 0.059 0.051");
            y+=9;
            foreach(var t in title){Text(t,M+12,y+14,14,true);y+=18;}
            foreach(var t in summary){Text(t,M+12,y+12,12,true);y+=16;}
            foreach(var t in state){Text(t,M+12,y+10,10,false,"0.40 0.37 0.35");y+=14;}
            y+=14;
            foreach(var line in s.Lines)Line(line,10,false,8);
            if(s.RunTimes is {} times)
            {
                Ensure(22+13*times.Length);Line("Comparable scored run durations (seconds)",12,true);
                double max=Math.Max(1,times.Max(x=>x??0)),barWidth=W-2*M-130;
                for(int i=0;i<times.Length;i++)
                {
                    Text("Run "+(i+1),M+8,y+9,9);
                    Rect(M+65,y+2,barWidth,9,"0.94 0.93 0.92");
                    if(times[i] is double t){Rect(M+65,y+2,barWidth*t/max,9,"0.706 0.059 0.051");Text(N(t)+" s",M+barWidth+73,y+9,9);}
                    else Text("N/A",M+barWidth+73,y+9,9);
                    y+=13;
                }
            }
            y+=9;
        }
        Ensure(19+15*Wrap(report.Interpretation,10,W-2*M,false).Count());
        Line("Interpretation",14,true);Line(report.Interpretation,10,false,0,"0.40 0.37 0.35");End();
        var logo=new BitmapImage(new Uri("pack://application:,,,/Assets/Images/AlliedLogo.png",UriKind.Absolute));
        var jpeg=new JpegBitmapEncoder{QualityLevel=95};jpeg.Frames.Add(BitmapFrame.Create(logo));
        using var image=new MemoryStream();jpeg.Save(image);
        using var pdf=new MemoryStream();
        void A(string s)=>pdf.Write(Encoding.ASCII.GetBytes(s));
        int count=5+contents.Count*2;var offsets=new long[count+1];
        void Obj(int id,string body){offsets[id]=pdf.Position;A($"{id} 0 obj\n{body}\nendobj\n");}
        void Stream(int id,string dictionary,byte[] data)
        {offsets[id]=pdf.Position;A($"{id} 0 obj\n<< {dictionary} /Length {data.Length} >>\nstream\n");pdf.Write(data);A("\nendstream\nendobj\n");}
        A("%PDF-1.4\n");pdf.Write(new byte[]{37,226,227,207,211,10});
        Obj(1,"<< /Type /Catalog /Pages 2 0 R >>");
        Obj(2,$"<< /Type /Pages /Count {contents.Count} /Kids [{string.Join(" ",Enumerable.Range(0,contents.Count).Select(i=>$"{6+i*2} 0 R"))}] >>");
        Obj(3,"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
        Obj(4,"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
        Stream(5,$"/Type /XObject /Subtype /Image /Width {logo.PixelWidth} /Height {logo.PixelHeight} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode",image.ToArray());
        for(int i=0;i<contents.Count;i++)
        {
            int id=6+2*i;Obj(id,$"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {N(W)} {N(H)}] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> /XObject << /Logo 5 0 R >> >> /Contents {id+1} 0 R >>");
            Stream(id+1,"",contents[i]);
        }
        long xref=pdf.Position;A($"xref\n0 {count+1}\n0000000000 65535 f \n");
        for(int i=1;i<=count;i++)A(offsets[i].ToString("D10",CultureInfo.InvariantCulture)+" 00000 n \n");
        A($"trailer\n<< /Size {count+1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        bool created=false;
        try{using var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);created=true;pdf.Position=0;pdf.CopyTo(f);f.Flush(true);}
        catch{if(created)try{File.Delete(path);}catch{}throw;}
    }
}
