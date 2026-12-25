using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
namespace PsychomotorTesting.Desktop.Views.Preview;

// Where a piece of the report was placed. Only used by the self test to prove nothing leaves the page
// and that a block is not cut in two without a reason.
internal sealed record PlacedBox(int Page,double X,double Top,double Width,double Height,string Kind);

// Builds the assessment report as an A4 PDF using only the standard fonts Helvetica and Helvetica-Bold.
// No window, font file or Windows service is needed, so the result is the same on every computer.
// Layout rules: a module block is kept in one piece; when it does not fit in the space left on the page
// it moves to the next page. Only a block longer than a whole page is split, and only between rows,
// with the title repeated on the next page. Page numbers are written after the last page is known.
internal static class ReportPdfBuilder
{
    internal const double W=595.276,H=841.89,M=40,ContentWidth=W-2*M;
    private const double FirstTop=96,NextTop=52,BottomLimit=H-58,FooterRule=H-46;
    private const string Ink="0.145 0.137 0.129",Muted="0.40 0.37 0.35",Red="0.706 0.059 0.051",RuleColor="0.88 0.86 0.84",
        Pale="0.968 0.964 0.957",Zebra="0.986 0.984 0.981",Soft="0.985 0.93 0.92",Dark="0.59 0.12 0.07",White="1 1 1";
    private static string N(double v)=>v.ToString("0.###",CultureInfo.InvariantCulture);

    internal static bool CanRender(AssessmentReport r)=>new[]{r.Organization,r.Candidate,r.CandidateId,r.Session,r.Date,r.Mode,r.Norm,r.Status,r.Reason,r.Warning,r.Interpretation}
        .Concat(r.Sections.SelectMany(s=>new[]{s.Title,s.Summary,s.Status}.Concat(s.Lines))).All(HelveticaMetrics.Supported);

    private static IEnumerable<string> Wrap(string value,double size,double width,bool bold)
    {
        foreach(string para in (value??"").Replace("\r","").Replace("\t"," ").Split('\n'))
        {
            string line="";
            foreach(string word in para.Split(' ',StringSplitOptions.RemoveEmptyEntries))
            {
                string candidate=line.Length>0?line+" "+word:word;
                if(HelveticaMetrics.Width(candidate,size,bold)<=width){line=candidate;continue;}
                if(line.Length>0){yield return line;line="";}
                foreach(char c in word)
                {
                    if(line.Length>0&&HelveticaMetrics.Width(line+c,size,bold)>width){yield return line;line="";}
                    line+=c;
                }
            }
            yield return line;
        }
    }
    private static string[] Lines(string value,double size,double width,bool bold)=>Wrap(value,size,width,bold).ToArray();
    // One line that is cut with three dots when it is too long (used in the page header, which has a single line).
    private static string Fit(string value,double size,double width,bool bold)
    {
        value=(value??"").Replace("\r"," ").Replace("\n"," ").Replace("\t"," ");
        if(HelveticaMetrics.Width(value,size,bold)<=width)return value;
        while(value.Length>1&&HelveticaMetrics.Width(value+"...",size,bold)>width)value=value[..^1];
        return value.TrimEnd()+"...";
    }
    private static double LineHeight(double size)=>size*1.32;

    // PDF string with WinAnsi bytes. Characters outside printable ASCII are written as octal escapes.
    private static string Pdf(string s)
    {
        var sb=new StringBuilder();
        foreach(char c in s)
        {
            int code=HelveticaMetrics.Code(c);if(code<0)code='?';
            if(c=='\\'||c=='('||c==')')sb.Append('\\').Append(c);
            else if(code>=32&&code<=126)sb.Append((char)code);
            else sb.Append('\\').Append(Convert.ToString(code,8).PadLeft(3,'0'));
        }
        return sb.ToString();
    }

    private sealed class Row
    {
        internal string Label="",Value="";internal bool Note;internal double Height;internal string[] LabelLines=[],ValueLines=[];
    }
    private const double RowSize=9.5,LabelWidth=185,RowPad=5;

    internal static byte[] Build(AssessmentReport report,byte[] logoJpeg,int logoWidth,int logoHeight,List<PlacedBox>? placed=null)
    {
        var pages=new List<StringBuilder>();
        StringBuilder sb=null!;double y=0;int page=0;
        void Record(double x,double top,double width,double height,string kind)=>placed?.Add(new(page,x,top,width,height,kind));
        void Rect(double x,double top,double w,double h,string color)=>sb.Append($"{color} rg {N(x)} {N(H-top-h)} {N(w)} {N(h)} re f\n");
        void Frame(double x,double top,double w,double h,string color)=>sb.Append($"{color} RG 0.6 w {N(x)} {N(H-top-h)} {N(w)} {N(h)} re S\n");
        void Text(string text,double x,double top,double size,bool bold=false,string color=Ink)
        {
            sb.Append($"{color} rg BT /{(bold?"F2":"F1")} {N(size)} Tf 1 0 0 1 {N(x)} {N(H-top-size)} Tm ({Pdf(text)}) Tj ET\n");
            Record(x,top,HelveticaMetrics.Width(text,size,bold),LineHeight(size),"text");
        }
        string footerLeft=report.Demo?"FICTIONAL SAMPLE - NOT A REAL ASSESSMENT":"CONFIDENTIAL - DEVELOPMENT REVIEW";
        void NewPage()
        {
            sb=new StringBuilder();pages.Add(sb);page=pages.Count;
            if(page==1)
            {
                Rect(0,0,W,6,Red);
                double lh=40,lw=lh*logoWidth/Math.Max(1,logoHeight);if(lw>150){lw=150;lh=lw*logoHeight/Math.Max(1,logoWidth);}
                sb.Append($"q {N(lw)} 0 0 {N(lh)} {N(M)} {N(H-20-lh)} cm /Logo Do Q\n");Record(M,20,lw,lh,"logo");
                double x=M+lw+22,top=22,width=W-M-x;
                foreach(var line in Lines(report.Organization,13,width,true)){Text(line,x,top,13,true);top+=LineHeight(13);}
                Text("Psychomotor Testing",x,top+1,10,false,Muted);
                Rect(M,76,ContentWidth,.7,RuleColor);
                y=FirstTop;
            }
            else
            {
                Rect(0,0,W,3,Red);
                double half=ContentWidth/2-8;
                Text(Fit(report.Organization+" | Psychomotor Testing",8.5,half,false),M,20,8.5,false,Muted);
                string right=Fit(report.Session+" | "+report.Candidate,8.5,half,true);
                Text(right,W-M-HelveticaMetrics.Width(right,8.5,true),20,8.5,true,Muted);
                Rect(M,36,ContentWidth,.7,RuleColor);
                y=NextTop;
            }
        }
        double Remaining()=>BottomLimit-y;
        void Ensure(double h){if(h>Remaining())NewPage();}

        Row MakeRow(string line)
        {
            var row=new Row();
            int cut=line.IndexOf(": ",StringComparison.Ordinal);
            if(cut>0&&cut<=48){row.Label=line[..cut];row.Value=line[(cut+2)..];}
            else{row.Note=true;row.Value=line;}
            double valueWidth=row.Note?ContentWidth-20:ContentWidth-LabelWidth-26;
            row.LabelLines=row.Note?[]:Lines(row.Label,RowSize,LabelWidth-18,false);
            row.ValueLines=Lines(row.Value,RowSize,valueWidth,false);
            row.Height=Math.Max(row.LabelLines.Length,row.ValueLines.Length)*LineHeight(RowSize)+RowPad*2;
            return row;
        }
        void DrawRow(Row row,int index)
        {
            if(index%2==1)Rect(M,y,ContentWidth,row.Height,Zebra);
            if(row.Note)
            {
                double ty=y+RowPad;foreach(var l in row.ValueLines){Text(l,M+10,ty,RowSize,false,Muted);ty+=LineHeight(RowSize);}
            }
            else
            {
                double ty=y+RowPad;foreach(var l in row.LabelLines){Text(l,M+10,ty,RowSize,false,Muted);ty+=LineHeight(RowSize);}
                ty=y+RowPad;foreach(var l in row.ValueLines){Text(l,M+LabelWidth+8,ty,RowSize);ty+=LineHeight(RowSize);}
            }
            Rect(M,y+row.Height-.4,ContentWidth,.4,RuleColor);
            y+=row.Height;
        }
        void Heading(string text,double size=13)
        {
            Text(text,M,y,size,true);y+=LineHeight(size)+5;
        }

        // Header band of a block: red edge, title, one line result and status.
        (double Height,string[] Title,string[] Summary,string[] Status) Band(string title,string summary,string status,double titleSize,double summarySize,bool continued)
        {
            double inner=ContentWidth-26;
            var t=Lines(continued?title+" (continued)":title,titleSize,inner,true);
            var s=continued||string.IsNullOrWhiteSpace(summary)?[]:Lines(summary,summarySize,inner,true);
            var st=continued||string.IsNullOrWhiteSpace(status)?[]:Lines(status,9,inner,false);
            double h=14+t.Length*LineHeight(titleSize)+s.Length*LineHeight(summarySize)+st.Length*LineHeight(9)+(s.Length+st.Length>0?4:0);
            return (h,t,s,st);
        }
        void DrawBand((double Height,string[] Title,string[] Summary,string[] Status) band,double titleSize,double summarySize)
        {
            Rect(M,y,ContentWidth,band.Height,Pale);Rect(M,y,3.5,band.Height,Red);
            double ty=y+7;
            foreach(var l in band.Title){Text(l,M+14,ty,titleSize,true);ty+=LineHeight(titleSize);}
            foreach(var l in band.Summary){Text(l,M+14,ty+2,summarySize,true);ty+=LineHeight(summarySize);}
            foreach(var l in band.Status){Text(l,M+14,ty+3,9,false,Muted);ty+=LineHeight(9);}
            y+=band.Height;
        }
        double ChartHeight(double?[] times)=>30+times.Length*14+4;
        void DrawChart(double?[] times)
        {
            Text("Comparable scored run durations (seconds)",M,y+8,10,true);y+=28;
            double max=Math.Max(1,times.Max(x=>x??0)),barLeft=M+50,barWidth=ContentWidth-50-70;
            for(int i=0;i<times.Length;i++)
            {
                Text("Run "+(i+1),M+10,y+1,8.5,false,Muted);
                Rect(barLeft,y+2,barWidth,9,"0.94 0.93 0.92");
                if(times[i] is double t)
                {
                    Rect(barLeft,y+2,Math.Max(1,barWidth*t/max),9,Red);
                    Text(N(Math.Round(t,2))+" s",barLeft+barWidth+8,y+1,8.5,true);
                }
                else Text("not comparable",barLeft+barWidth+8,y+1,8.5,false,Muted);
                y+=14;
            }
            y+=4;
        }

        // One module block, kept in one piece when possible.
        void Block(ReportSection s,bool emphasis=false)
        {
            double titleSize=emphasis?15:13,summarySize=emphasis?13:10.5;
            var rows=s.Lines.Where(l=>!string.IsNullOrWhiteSpace(l)).Select(MakeRow).ToList();
            var first=Band(s.Title,s.Summary,s.Status,titleSize,summarySize,false);
            double chart=s.RunTimes is {} rt?ChartHeight(rt):0;
            double total=first.Height+rows.Sum(r=>r.Height)+chart+12;
            if(total>Remaining()&&total<=BottomLimit-NextTop)NewPage();
            Ensure(first.Height+rows.Take(2).Sum(r=>r.Height));
            int start=0;bool continued=false;
            while(true)
            {
                var band=continued?Band(s.Title,"","",13,10.5,true):first;
                double top=y;
                DrawBand(band,titleSize,summarySize);
                int index=0;
                while(start<rows.Count&&(rows[start].Height<=Remaining()||(index==0&&continued))){DrawRow(rows[start],index);start++;index++;}
                if(start>=rows.Count)
                {
                    if(s.RunTimes is {} times)
                    {
                        if(ChartHeight(times)>Remaining()){Record(M,top,ContentWidth,y-top,"fragment:"+s.Title);NewPage();Heading(s.Title+" (continued)");}
                        DrawChart(times);
                    }
                    y+=12;
                    Record(M,top,ContentWidth,y-top,"fragment:"+s.Title);
                    return;
                }
                Record(M,top,ContentWidth,y-top,"fragment:"+s.Title);
                NewPage();continued=true;
            }
        }

        NewPage();
        Text(report.Demo?"Sample assessment report":"Assessment report",M,y,22,true);y+=LineHeight(22)+4;

        // Warning banner
        var warning=Lines(report.Warning,9.5,ContentWidth-26,true);
        double wh=warning.Length*LineHeight(9.5)+14;
        Rect(M,y,ContentWidth,wh,Soft);Rect(M,y,3.5,wh,Red);
        double wy=y+7;foreach(var l in warning){Text(l,M+14,wy,9.5,true,Dark);wy+=LineHeight(9.5);}
        y+=wh+12;

        // Candidate card
        var cells=new[]{("Candidate",report.Candidate),("Candidate ID",report.CandidateId),("Session",report.Session),("Date",report.Date),("Mode",report.Mode),("Status",report.Status)};
        double colWidth=(ContentWidth-24)/3;
        var layout=new List<(string L,string[] V)>();
        foreach(var (label,value) in cells)layout.Add((label,Lines(value,10.5,colWidth-8,true)));
        double row1=Math.Max(layout[0].V.Length,Math.Max(layout[1].V.Length,layout[2].V.Length)),row2=Math.Max(layout[3].V.Length,Math.Max(layout[4].V.Length,layout[5].V.Length));
        var norm=Lines(report.Norm,10.5,ContentWidth-24,true);
        var reason=string.IsNullOrWhiteSpace(report.Reason)?[]:Lines(report.Reason,10.5,ContentWidth-24,true);
        double cardHeight=12+(row1*LineHeight(10.5)+16)+(row2*LineHeight(10.5)+16)+(norm.Length*LineHeight(10.5)+16)+(reason.Length>0?reason.Length*LineHeight(10.5)+16:0);
        Ensure(cardHeight+10);
        Rect(M,y,ContentWidth,cardHeight,Pale);Frame(M,y,ContentWidth,cardHeight,RuleColor);
        double cy=y+10;
        void Cells(int from,double rowLines)
        {
            for(int c=0;c<3;c++)
            {
                var (label,v)=layout[from+c];double x=M+12+c*(colWidth+0);
                Text(label.ToUpperInvariant(),x,cy,7.5,true,Muted);
                double vy=cy+11;foreach(var l in v){Text(l,x,vy,10.5,true);vy+=LineHeight(10.5);}
            }
            cy+=rowLines*LineHeight(10.5)+16;
        }
        Cells(0,row1);Cells(3,row2);
        Text("CURRENT NORM GROUP",M+12,cy,7.5,true,Muted);{double vy=cy+11;foreach(var l in norm){Text(l,M+12,vy,10.5,true);vy+=LineHeight(10.5);}cy+=norm.Length*LineHeight(10.5)+16;}
        if(reason.Length>0){Text("INTERRUPTION",M+12,cy,7.5,true,Muted);double vy=cy+11;foreach(var l in reason){Text(l,M+12,vy,10.5,true,Dark);vy+=LineHeight(10.5);}}
        y+=cardHeight+16;

        var combined=report.Sections.FirstOrDefault(s=>s.Title.StartsWith("Combined score",StringComparison.Ordinal));
        var modules=report.Sections.Where(s=>s!=combined).ToArray();

        // Results summary table: module, result, status. Kept together when it fits.
        if(modules.Length>0)
        {
            double c1=ContentWidth*.30,c2=ContentWidth*.38,c3=ContentWidth-c1-c2;
            var table=modules.Select(s=>(T:Lines(s.Title,9.5,c1-16,true),R:Lines(s.Summary,9.5,c2-16,false),S:Lines(s.Status,9,c3-14,false))).ToList();
            double Hgt((string[] T,string[] R,string[] S) r)=>Math.Max(r.T.Length*LineHeight(9.5),Math.Max(r.R.Length*LineHeight(9.5),r.S.Length*LineHeight(9)))+12;
            double total=LineHeight(13)+5+24+table.Sum(r=>Hgt(r));
            Ensure(Math.Min(total,LineHeight(13)+5+24+3*Hgt(table[0])));
            Heading("Results summary");
            void Header(){Rect(M,y,ContentWidth,22,Ink);Text("MODULE",M+10,y+7,7.5,true,White);Text("RESULT",M+c1+8,y+7,7.5,true,White);Text("STATUS",M+c1+c2+8,y+7,7.5,true,White);y+=22;}
            Header();
            for(int i=0;i<table.Count;i++)
            {
                double h=Hgt(table[i]);
                if(h>Remaining()){NewPage();Header();}
                if(i%2==1)Rect(M,y,ContentWidth,h,Zebra);
                double ty=y+6;foreach(var l in table[i].T){Text(l,M+10,ty,9.5,true);ty+=LineHeight(9.5);}
                ty=y+6;foreach(var l in table[i].R){Text(l,M+c1+8,ty,9.5);ty+=LineHeight(9.5);}
                ty=y+6;foreach(var l in table[i].S){Text(l,M+c1+c2+8,ty+.5,9,false,Muted);ty+=LineHeight(9);}
                Rect(M,y+h-.4,ContentWidth,.4,RuleColor);
                y+=h;
            }
            y+=18;
        }

        if(combined is not null)Block(combined,true);

        if(modules.Length>0)
        {
            Ensure(LineHeight(13)+5+60);
            Heading("Detailed results");y+=2;
            foreach(var s in modules)Block(s);
        }

        // Interpretation, kept together
        var interpretation=Lines(report.Interpretation,9.5,ContentWidth-26,false);
        double ih=interpretation.Length*LineHeight(9.5)+14;
        Ensure(LineHeight(13)+5+Math.Min(ih,LineHeight(9.5)*4+14));
        Heading("Interpretation");
        int pos=0;
        while(pos<interpretation.Length)
        {
            int fit=Math.Max(1,(int)Math.Floor((Remaining()-14)/LineHeight(9.5)));
            int take=Math.Min(fit,interpretation.Length-pos);
            double h=take*LineHeight(9.5)+14;
            Rect(M,y,ContentWidth,h,Pale);Rect(M,y,3.5,h,RuleColor);
            double ty=y+7;for(int i=0;i<take;i++){Text(interpretation[pos+i],M+14,ty,9.5,false,Muted);ty+=LineHeight(9.5);}
            y+=h;pos+=take;
            if(pos<interpretation.Length)NewPage();
        }

        // Footer on every page, now that the number of pages is known.
        for(int i=0;i<pages.Count;i++)
        {
            sb=pages[i];page=i+1;
            Rect(M,FooterRule,ContentWidth,.7,RuleColor);
            Text(footerLeft,M,H-36,8,true);
            string right="Session "+report.Session+" | Page "+page+" of "+pages.Count;
            Text(right,W-M-HelveticaMetrics.Width(right,8,false),H-36,8);
        }
        return Assemble(pages.Select(p=>p.ToString()).ToList(),logoJpeg,logoWidth,logoHeight);
    }

    private static byte[] Assemble(List<string> contents,byte[] logoJpeg,int logoWidth,int logoHeight)
    {
        using var pdf=new MemoryStream();
        void A(string s)=>pdf.Write(Encoding.ASCII.GetBytes(s));
        int count=6+contents.Count*2;var offsets=new long[count+1];
        void Obj(int id,string body){offsets[id]=pdf.Position;A($"{id} 0 obj\n{body}\nendobj\n");}
        void Stream(int id,string dictionary,byte[] data)
        {offsets[id]=pdf.Position;A($"{id} 0 obj\n<< {dictionary} /Length {data.Length} >>\nstream\n");pdf.Write(data);A("\nendstream\nendobj\n");}
        A("%PDF-1.4\n");pdf.Write(new byte[]{37,226,227,207,211,10});
        Obj(1,"<< /Type /Catalog /Pages 2 0 R /Lang (en) >>");
        Obj(2,$"<< /Type /Pages /Count {contents.Count} /Kids [{string.Join(" ",Enumerable.Range(0,contents.Count).Select(i=>$"{7+i*2} 0 R"))}] >>");
        Obj(3,"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
        Obj(4,"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
        Stream(5,$"/Type /XObject /Subtype /Image /Width {logoWidth} /Height {logoHeight} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode",logoJpeg);
        Obj(6,"<< /Title (Assessment report) /Producer (ARSL Psychomotor Testing) >>");
        for(int i=0;i<contents.Count;i++)
        {
            int id=7+2*i;
            Obj(id,$"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {N(W)} {N(H)}] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> /XObject << /Logo 5 0 R >> >> /Contents {id+1} 0 R >>");
            using var packed=new MemoryStream();
            using(var z=new ZLibStream(packed,CompressionLevel.Optimal,true))z.Write(Encoding.ASCII.GetBytes(contents[i]));
            Stream(id+1,"/Filter /FlateDecode",packed.ToArray());
        }
        long xref=pdf.Position;A($"xref\n0 {count+1}\n0000000000 65535 f \n");
        for(int i=1;i<=count;i++)A(offsets[i].ToString("D10",CultureInfo.InvariantCulture)+" 00000 n \n");
        A($"trailer\n<< /Size {count+1} /Root 1 0 R /Info 6 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return pdf.ToArray();
    }
}
