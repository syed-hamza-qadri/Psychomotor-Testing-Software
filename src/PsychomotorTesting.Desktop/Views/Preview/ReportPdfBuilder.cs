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
// The page is white with thin lines only (no filled boxes or stripes). Layout rules: a module block is kept in one piece; when it does not fit in the space left on the page
// it moves to the next page. Only a block longer than a whole page is split, and only between rows,
// with the title repeated on the next page. Page numbers are written after the last page is known.
internal static class ReportPdfBuilder
{
    internal const double W=595.276,H=841.89,M=40,ContentWidth=W-2*M;
    private const double FirstTop=88,NextTop=50,BottomLimit=H-66,FooterRule=H-52;
    // Plain white page. Dark grey text, one red accent used only for thin lines and the warning text.
    private const string Ink="0.13 0.13 0.13",Muted="0.42 0.42 0.42",Red="0.706 0.059 0.051",RuleColor="0.82 0.82 0.82",Strong="0.25 0.25 0.25";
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
        internal string[]? Cells;internal bool Header;
    }
    // Table of the Two Hand runs: Run, Attempt, Duration, Excursions, Error duration, Status.
    private static readonly double[] RunColumns=[0,105,185,265,345,445];
    private static readonly System.Text.RegularExpressions.Regex RunLine=new(@"^(Practice )?Run (\d+) / attempt (\d+): ([0-9.]+) s; excursions (\d+); error duration ([0-9.]+)%; (.+)$",System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    private const double RowSize=9.5,LabelWidth=175,RowPad=4.5;

    internal static byte[] Build(AssessmentReport report,byte[] logoJpeg,int logoWidth,int logoHeight,List<PlacedBox>? placed=null)
    {
        var pages=new List<StringBuilder>();
        StringBuilder sb=null!;double y=0;int page=0;
        void Record(double x,double top,double width,double height,string kind)=>placed?.Add(new(page,x,top,width,height,kind));
        void Rect(double x,double top,double w,double h,string color)=>sb.Append($"{color} rg {N(x)} {N(H-top-h)} {N(w)} {N(h)} re f\n");
        void Frame(double x,double top,double w,double h,string color)=>sb.Append($"{color} RG 0.8 w {N(x)} {N(H-top-h)} {N(w)} {N(h)} re S\n");
        void Hair(double top,string color=RuleColor,double thick=.5)=>Rect(M,top,ContentWidth,thick,color);
        void Text(string text,double x,double top,double size,bool bold=false,string color=Ink)
        {
            sb.Append($"{color} rg BT /{(bold?"F2":"F1")} {N(size)} Tf 1 0 0 1 {N(x)} {N(H-top-size)} Tm ({Pdf(text)}) Tj ET\n");
            Record(x,top,HelveticaMetrics.Width(text,size,bold),LineHeight(size),"text");
        }
        string product=string.IsNullOrWhiteSpace(report.Product)?"Psychomotor Testing Software":"Psychomotor Testing Software v"+report.Product;
        string footerLeft=report.Demo?"FICTIONAL SAMPLE - NOT A REAL ASSESSMENT":"CONFIDENTIAL - DEVELOPMENT REVIEW";
        void NewPage()
        {
            sb=new StringBuilder();pages.Add(sb);page=pages.Count;
            if(page==1)
            {
                double lh=34,lw=lh*logoWidth/Math.Max(1,logoHeight);if(lw>130){lw=130;lh=lw*logoHeight/Math.Max(1,logoWidth);}
                sb.Append($"q {N(lw)} 0 0 {N(lh)} {N(M)} {N(H-24-lh)} cm /Logo Do Q\n");Record(M,24,lw,lh,"logo");
                double width=ContentWidth-lw-24,top=26;
                foreach(var line in Lines(report.Organization,11,width,true)){Text(line,W-M-HelveticaMetrics.Width(line,11,true),top,11,true);top+=LineHeight(11);}
                Text("Psychomotor Assessment Report",W-M-HelveticaMetrics.Width("Psychomotor Assessment Report",9,false),top,9,false,Muted);
                Hair(70,Strong,.8);
                y=FirstTop;
            }
            else
            {
                double half=ContentWidth/2-8;
                Text(Fit(report.Organization,8.5,half,false),M,22,8.5,false,Muted);
                string right=Fit(report.Session+" | "+report.Candidate,8.5,half,true);
                Text(right,W-M-HelveticaMetrics.Width(right,8.5,true),22,8.5,true,Muted);
                Hair(38,Strong,.8);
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
            double valueWidth=row.Note?ContentWidth-4:ContentWidth-LabelWidth-6;
            row.LabelLines=row.Note?[]:Lines(row.Label,RowSize,LabelWidth-12,false);
            row.ValueLines=Lines(row.Value,RowSize,valueWidth,false);
            row.Height=Math.Max(row.LabelLines.Length,row.ValueLines.Length)*LineHeight(RowSize)+RowPad*2;
            return row;
        }
        void DrawRow(Row row)
        {
            if(row.Cells is not null)
            {
                if(row.Cells.Length==0){y+=row.Height;return;}
                for(int c=0;c<row.Cells.Length;c++)Text(row.Cells[c],M+RunColumns[c],y+(row.Header?4:3.5),row.Header?7.5:9,!row.Header&&c==0,row.Header?Muted:Ink);
                if(row.Header)Hair(y+row.Height-1,Strong,.8);else Hair(y+row.Height-.5);
                y+=row.Height;return;
            }
            double ty=y+RowPad;
            if(row.Note){foreach(var l in row.ValueLines){Text(l,M,ty,RowSize,false,Muted);ty+=LineHeight(RowSize);}}
            else
            {
                foreach(var l in row.LabelLines){Text(l,M,ty,RowSize,false,Muted);ty+=LineHeight(RowSize);}
                ty=y+RowPad;foreach(var l in row.ValueLines){Text(l,M+LabelWidth,ty,RowSize);ty+=LineHeight(RowSize);}
            }
            Hair(y+row.Height-.5);
            y+=row.Height;
        }
        // Section heading: bold text, a thin line, and a short red mark at the left end of the line.
        double HeadingHeight(double size)=>LineHeight(size)+8;
        void Heading(string text,double size=11.5)
        {
            Text(text,M,y,size,true);
            double line=y+LineHeight(size)+1;
            Hair(line,RuleColor,.6);Rect(M,line-.4,34,1.4,Red);
            y+=HeadingHeight(size);
        }

        // Title, result line and status line of a module block.
        (double Height,string[] Summary,string[] Status) Intro(string summary,string status,double summarySize,bool continued)
        {
            double inner=ContentWidth;
            var s=continued||string.IsNullOrWhiteSpace(summary)?[]:Lines(summary,summarySize,inner,true);
            var st=continued||string.IsNullOrWhiteSpace(status)?[]:Lines(status,8.5,inner,false);
            double h=s.Length*LineHeight(summarySize)+st.Length*LineHeight(8.5)+(s.Length+st.Length>0?6:0);
            return (h,s,st);
        }
        void DrawIntro((double Height,string[] Summary,string[] Status) intro,double summarySize)
        {
            double ty=y;
            foreach(var l in intro.Summary){Text(l,M,ty,summarySize,true);ty+=LineHeight(summarySize);}
            foreach(var l in intro.Status){Text(l,M,ty+1,8.5,false,Muted);ty+=LineHeight(8.5);}
            y+=intro.Height;
        }
        double ChartHeight(double?[] times)=>26+times.Length*13+6;
        void DrawChart(double?[] times)
        {
            Text("Comparable scored run durations (seconds)",M,y+6,9,true);y+=24;
            double max=Math.Max(1,times.Max(x=>x??0)),barLeft=M+44,barWidth=ContentWidth-44-76;
            Rect(barLeft-.5,y,.5,times.Length*13,Strong);
            for(int i=0;i<times.Length;i++)
            {
                Text("Run "+(i+1),M,y+1.5,8.5,false,Muted);
                if(times[i] is double t)
                {
                    Rect(barLeft,y+2.5,Math.Max(1,barWidth*t/max),6,Red);
                    Text(N(Math.Round(t,2))+" s",barLeft+Math.Max(1,barWidth*t/max)+6,y+1.5,8.5,true);
                }
                else Text("not comparable",barLeft+6,y+1.5,8.5,false,Muted);
                y+=13;
            }
            y+=6;
        }

        // One module block, kept in one piece when possible.
        void Block(ReportSection s,bool emphasis=false)
        {
            double titleSize=emphasis?12.5:11.5,summarySize=emphasis?14:10.5;

            var lineList=s.Lines.Where(l=>!string.IsNullOrWhiteSpace(l)).ToList();
            var runMatches=lineList.Select(l=>RunLine.Match(l)).Where(m=>m.Success).ToList();
            var rows=new List<Row>();
            if(runMatches.Count>=2)
            {
                rows.Add(new Row{Cells=["RUN","ATTEMPT","DURATION (S)","EXCURSIONS","ERROR DURATION (%)","STATUS"],Header=true,Height=20});
                foreach(var m in runMatches)
                    rows.Add(new Row{Cells=[(m.Groups[1].Success?"Practice run ":"Run ")+m.Groups[2].Value,m.Groups[3].Value,m.Groups[4].Value,m.Groups[5].Value,m.Groups[6].Value,m.Groups[7].Value],Height=15});
                rows.Add(new Row{Cells=[],Height=8});
                lineList=lineList.Where(l=>!RunLine.IsMatch(l)).ToList();
            }
            rows.AddRange(lineList.Select(MakeRow));
            var first=Intro(
s.Summary,s.Status,summarySize,false);
            double chart=s.RunTimes is {} rt?ChartHeight(rt):0;
            double head=HeadingHeight(titleSize)+first.Height;
            double total=head+rows.Sum(r=>r.Height)+chart+16;
            if(total>Remaining()&&total<=BottomLimit-NextTop)NewPage();
            Ensure(head+rows.Take(2).Sum(r=>r.Height));
            int start=0;bool continued=false;
            while(true)
            {
                double top=y;
                Heading(continued?s.Title+" (continued)":s.Title,titleSize);
                if(!continued)DrawIntro(first,summarySize);
                int index=0;
                while(start<rows.Count&&(rows[start].Height<=Remaining()||(index==0&&continued))){DrawRow(rows[start]);start++;index++;}
                if(start>=rows.Count)
                {
                    if(s.RunTimes is {} times)
                    {
                        if(ChartHeight(times)>Remaining()){Record(M,top,ContentWidth,y-top,"fragment:"+s.Title);NewPage();Heading(s.Title+" (continued)",titleSize);top=y;}
                        DrawChart(times);
                    }
                    y+=16;
                    Record(M,top,ContentWidth,y-top,"fragment:"+s.Title);
                    return;
                }
                Record(M,top,ContentWidth,y-top,"fragment:"+s.Title);
                NewPage();continued=true;
            }
        }

        NewPage();
        Text(report.Demo?"Sample assessment report":"Assessment report",M,y,20,true);y+=LineHeight(20)+4;

        // Warning: a thin red frame and red bold text, no fill.
        var warning=Lines(report.Warning,8.5,ContentWidth-20,true);
        double wh=warning.Length*LineHeight(8.5)+12;
        Frame(M,y,ContentWidth,wh,Red);
        double wy=y+6;foreach(var l in warning){Text(l,M+10,wy,8.5,true,Red);wy+=LineHeight(8.5);}
        y+=wh+16;

        // Candidate details: two columns of label and value.
        Heading("Candidate details");
        double colWidth=(ContentWidth-28)/2,labelW=76;
        var left=new[]{("Candidate",report.Candidate),("Candidate ID",report.CandidateId),("Session",report.Session),("Mode",report.Mode)};
        var right2=new[]{("Date",report.Date),("Status",report.Status),("Norm group",report.Norm),("","")};
        for(int i=0;i<4;i++)
        {
            var a=Lines(left[i].Item2,9.5,colWidth-labelW,true);var b=right2[i].Item1.Length==0?[]:Lines(right2[i].Item2,9.5,colWidth-labelW,true);
            double h=Math.Max(a.Length,Math.Max(1,b.Length))*LineHeight(9.5)+RowPad*2;
            Ensure(h);
            Text(left[i].Item1,M,y+RowPad,9,false,Muted);double ty=y+RowPad;foreach(var l in a){Text(l,M+labelW,ty,9.5,true);ty+=LineHeight(9.5);}
            if(b.Length>0)
            {
                double x2=M+colWidth+28;
                Text(right2[i].Item1,x2,y+RowPad,9,false,Muted);ty=y+RowPad;foreach(var l in b){Text(l,x2+labelW,ty,9.5,true);ty+=LineHeight(9.5);}
            }
            Rect(M,y+h-.5,colWidth,.5,RuleColor);if(b.Length>0)Rect(M+colWidth+28,y+h-.5,colWidth,.5,RuleColor);
            y+=h;
        }
        if(!string.IsNullOrWhiteSpace(report.Reason))
        {
            var reason=Lines(report.Reason,9.5,ContentWidth-labelW,true);
            double h=reason.Length*LineHeight(9.5)+RowPad*2;Ensure(h);
            Text("Interruption",M,y+RowPad,9,false,Muted);double ty=y+RowPad;foreach(var l in reason){Text(l,M+labelW,ty,9.5,true,Red);ty+=LineHeight(9.5);}
            Hair(y+h-.5);y+=h;
        }
        y+=18;

        var combined=report.Sections.FirstOrDefault(s=>s.Title.StartsWith("Combined score",StringComparison.Ordinal));
        var modules=report.Sections.Where(s=>s!=combined).ToArray();

        // Results summary table: module, result, status.
        if(modules.Length>0)
        {
            double c1=ContentWidth*.32,c2=ContentWidth*.40;
            double c3=ContentWidth-c1-c2;
            var table=modules.Select(s=>(T:Lines(s.Title,9.5,c1-10,true),R:Lines(s.Summary,9.5,c2-10,false),S:Lines(s.Status,8.5,c3-4,false))).ToList();
            double Hgt((string[] T,string[] R,string[] S) r)=>Math.Max(r.T.Length*LineHeight(9.5),Math.Max(r.R.Length*LineHeight(9.5),r.S.Length*LineHeight(8.5)))+RowPad*2;
            double total=HeadingHeight(11.5)+20+table.Sum(r=>Hgt(r));
            Ensure(Math.Min(total,HeadingHeight(11.5)+20+2*Hgt(table[0])));
            Heading("Results summary");
            void Header(){Text("MODULE",M,y+3,7.5,true,Muted);Text("RESULT",M+c1,y+3,7.5,true,Muted);Text("STATUS",M+c1+c2,y+3,7.5,true,Muted);Hair(y+16,Strong,.8);y+=20;}
            Header();
            for(int i=0;i<table.Count;i++)
            {
                double h=Hgt(table[i]);
                if(h>Remaining()){NewPage();Header();}
                double ty=y+RowPad;foreach(var l in table[i].T){Text(l,M,ty,9.5,true);ty+=LineHeight(9.5);}
                ty=y+RowPad;foreach(var l in table[i].R){Text(l,M+c1,ty,9.5);ty+=LineHeight(9.5);}
                ty=y+RowPad;foreach(var l in table[i].S){Text(l,M+c1+c2,ty+.5,8.5,false,Muted);ty+=LineHeight(8.5);}
                Hair(y+h-.5);
                y+=h;
            }
            y+=20;
        }

        if(combined is not null)Block(combined,true);

        if(modules.Length>0)
        {
            Ensure(HeadingHeight(12.5)+60);
            Text("Detailed results",M,y,15,true);y+=LineHeight(15)+8;
            foreach(var s in modules)Block(s);
        }

        // Interpretation
        var interpretation=Lines(report.Interpretation,9,ContentWidth,false);
        Ensure(HeadingHeight(11.5)+Math.Min(interpretation.Length,3)*LineHeight(9)+6);
        Heading("Interpretation");
        int pos=0;
        while(pos<interpretation.Length)
        {
            int fit=Math.Max(1,(int)Math.Floor(Remaining()/LineHeight(9)));
            int take=Math.Min(fit,interpretation.Length-pos);
            double ty=y;for(int i=0;i<take;i++){Text(interpretation[pos+i],M,ty,9,false,Muted);ty+=LineHeight(9);}
            y=ty;pos+=take;
            if(pos<interpretation.Length)NewPage();
        }

        // Footer on every page, now that the number of pages is known.
        for(int i=0;i<pages.Count;i++)
        {
            sb=pages[i];page=i+1;
            Hair(FooterRule,Strong,.8);
            Text(footerLeft,M,H-45,7.5,true,Red);
            Text("Powered by "+product+" | EnduraLogics",M,H-34,7.5,false,Muted);
            string right="Session "+report.Session;Text(right,W-M-HelveticaMetrics.Width(right,7.5,false),H-45,7.5,false,Muted);
            string pageText="Page "+page+" of "+pages.Count;Text(pageText,W-M-HelveticaMetrics.Width(pageText,7.5,true),H-34,7.5,true);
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
