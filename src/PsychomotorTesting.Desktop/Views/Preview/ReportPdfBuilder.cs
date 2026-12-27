using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
namespace PsychomotorTesting.Desktop.Views.Preview;

// Where a piece of the report was placed. Only used by the self test to prove nothing leaves the page
// and that a block is not cut in two without a reason.
internal sealed record PlacedBox(int Page,double X,double Top,double Width,double Height,string Kind);

// Builds the assessment report as an A4 PDF. The text is set in Inter (the same font as the application),
// embedded in the file as a small Latin subset, so the PDF looks the same on every computer and needs no
// window or Windows service. If the font files are missing from the build, the standard Helvetica is used instead.
// The page is white with thin lines; colour is used sparingly (red accent, one light tint for the warning,
// table headings and the combined score, green or red for the status words). Layout rules: a module block is kept in one piece; when it does not fit in the space left on the page
// it moves to the next page. Only a block longer than a whole page is split, and only between rows,
// with the title repeated on the next page. Page numbers are written after the last page is known.
internal static class ReportPdfBuilder
{
    internal const double W=595.276,H=841.89,M=40,ContentWidth=W-2*M;
    private const double FirstTop=88,NextTop=50,BottomLimit=H-66,FooterRule=H-52;
    // Plain white page. Dark grey text, one red accent used only for thin lines and the warning text.
    private const string Ink="0.11 0.12 0.14",Muted="0.40 0.42 0.45",Red="0.706 0.059 0.051",RuleColor="0.84 0.84 0.85",Strong="0.25 0.26 0.28";
    private const string Tint="0.988 0.929 0.929",Panel="0.957 0.953 0.953",Green="0.078 0.431 0.224",DarkRed="0.549 0.047 0.047";
    private static string StatusColor(string status)=>status.StartsWith("Completed",StringComparison.OrdinalIgnoreCase)?Green:
        status.Contains("ncomplete",StringComparison.OrdinalIgnoreCase)||status.Contains("nterrupt",StringComparison.OrdinalIgnoreCase)?Red:Muted;
    private static string N(double v)=>v.ToString("0.###",CultureInfo.InvariantCulture);

    internal static bool CanRender(AssessmentReport r)=>new[]{r.Organization,r.Candidate,r.CandidateId,r.Session,r.Date,r.Mode,r.Norm,r.Status,r.Reason,r.Warning,r.Interpretation}
        .Concat(r.Sections.SelectMany(s=>new[]{s.Title,s.Summary,s.Status}.Concat(s.Lines))).All(ReportFontMetrics.Supported);

    private static IEnumerable<string> Wrap(string value,double size,double width,bool bold)
    {
        foreach(string para in (value??"").Replace("\r","").Replace("\t"," ").Split('\n'))
        {
            string line="";
            foreach(string word in para.Split(' ',StringSplitOptions.RemoveEmptyEntries))
            {
                string candidate=line.Length>0?line+" "+word:word;
                if(ReportFontMetrics.Width(candidate,size,bold)<=width){line=candidate;continue;}
                if(line.Length>0){yield return line;line="";}
                foreach(char c in word)
                {
                    if(line.Length>0&&ReportFontMetrics.Width(line+c,size,bold)>width){yield return line;line="";}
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
        if(ReportFontMetrics.Width(value,size,bold)<=width)return value;
        while(value.Length>1&&ReportFontMetrics.Width(value+"...",size,bold)>width)value=value[..^1];
        return value.TrimEnd()+"...";
    }
    private static double LineHeight(double size)=>size*1.32;

    // PDF string with WinAnsi bytes. Characters outside printable ASCII are written as octal escapes.
    private static string Pdf(string s)
    {
        var sb=new StringBuilder();
        foreach(char c in s)
        {
            int code=ReportFontMetrics.Code(c);if(code<0)code='?';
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
        void Hair(double top,string color=RuleColor,double thick=.5)=>Rect(M,top,ContentWidth,thick,color);
        void Text(string text,double x,double top,double size,bool bold=false,string color=Ink)
        {
            sb.Append($"{color} rg BT /{(bold?"F2":"F1")} {N(size)} Tf 1 0 0 1 {N(x)} {N(H-top-size)} Tm ({Pdf(text)}) Tj ET\n");
            Record(x,top,ReportFontMetrics.Width(text,size,bold),LineHeight(size),"text");
        }
        string product=string.IsNullOrWhiteSpace(report.Product)?"Psychomotor Testing Software":"Psychomotor Testing Software v"+report.Product;
        string footerLeft=report.Demo?"FICTIONAL SAMPLE - NOT A REAL ASSESSMENT":"CONFIDENTIAL - DEVELOPMENT REVIEW";
        void NewPage()
        {
            sb=new StringBuilder();pages.Add(sb);page=pages.Count;
            Rect(0,0,W,5,Red);
            if(page==1)
            {
                double lh=34,lw=lh*logoWidth/Math.Max(1,logoHeight);if(lw>130){lw=130;lh=lw*logoHeight/Math.Max(1,logoWidth);}
                sb.Append($"q {N(lw)} 0 0 {N(lh)} {N(M)} {N(H-24-lh)} cm /Logo Do Q\n");Record(M,24,lw,lh,"logo");
                double width=ContentWidth-lw-24,top=26;
                foreach(var line in Lines(report.Organization,11,width,true)){Text(line,W-M-ReportFontMetrics.Width(line,11,true),top,11,true);top+=LineHeight(11);}
                Text("Psychomotor Assessment Report",W-M-ReportFontMetrics.Width("Psychomotor Assessment Report",9,false),top,9,false,Muted);
                Hair(70,Strong,.8);
                y=FirstTop;
            }
            else
            {
                double half=ContentWidth/2-8;
                Text(Fit(report.Organization,8.5,half,false),M,22,8.5,false,Muted);
                string right=Fit(report.Session+" | "+report.Candidate,8.5,half,true);
                Text(right,W-M-ReportFontMetrics.Width(right,8.5,true),22,8.5,true,Muted);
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
                if(row.Header)Rect(M,y,ContentWidth,row.Height-2,Panel);
                for(int c=0;c<row.Cells.Length;c++)
                    Text(row.Cells[c],M+RunColumns[c]+(row.Header?6:6),y+(row.Header?5:3.5),row.Header?7.5:9,row.Header||c==0,row.Header?Strong:c==row.Cells.Length-1?StatusColor(row.Cells[c]):Ink);
                if(!row.Header)Hair(y+row.Height-.5);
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
        (double Height,string[] Summary,string[] Status) Intro(string summary,string status,double summarySize,bool continued,double indent=0)
        {
            double inner=ContentWidth-indent;
            var s=continued||string.IsNullOrWhiteSpace(summary)?[]:Lines(summary,summarySize,inner,true);
            var st=continued||string.IsNullOrWhiteSpace(status)?[]:Lines(status,8.5,inner,false);
            double h=s.Length*LineHeight(summarySize)+st.Length*LineHeight(8.5)+(s.Length+st.Length>0?6:0);
            return (h,s,st);
        }
        void DrawIntro((double Height,string[] Summary,string[] Status) intro,double summarySize,bool panel=false,string statusText="")
        {
            double ty=y,x=M;
            if(panel){Rect(M,y,ContentWidth,intro.Height+4,Panel);Rect(M,y,3,intro.Height+4,Red);x=M+14;ty=y+4;}
            foreach(var l in intro.Summary){Text(l,x,ty,summarySize,true);ty+=LineHeight(summarySize);}
            foreach(var l in intro.Status){Text(l,x,ty+1,8.5,false,StatusColor(statusText));ty+=LineHeight(8.5);}
            y+=intro.Height+(panel?6:0);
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
                    Rect(barLeft,y+2.5,barWidth,6,"0.94 0.94 0.95");
                    Rect(barLeft,y+2.5,Math.Max(1,barWidth*t/max),6,Red);
                    Text(N(Math.Round(t,2))+" s",barLeft+barWidth+8,y+1.5,8.5,true);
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
            var first=Intro(s.Summary,s.Status,summarySize,false,emphasis?14:0);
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
                if(!continued)DrawIntro(first,summarySize,emphasis,s.Status);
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
        Text(report.Demo?"Sample Assessment Report":"Assessment Report",M,y,20,true);y+=LineHeight(20)+4;

        // Warning: light red tint with a red bar on the left and dark red text.
        var warning=Lines(report.Warning,8.5,ContentWidth-26,true);
        double wh=warning.Length*LineHeight(8.5)+12;
        Rect(M,y,ContentWidth,wh,Tint);Rect(M,y,3,wh,Red);
        double wy=y+6;foreach(var l in warning){Text(l,M+14,wy,8.5,true,DarkRed);wy+=LineHeight(8.5);}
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
                Text(right2[i].Item1,x2,y+RowPad,9,false,Muted);ty=y+RowPad;foreach(var l in b){Text(l,x2+labelW,ty,9.5,true,right2[i].Item1=="Status"?StatusColor(right2[i].Item2):Ink);ty+=LineHeight(9.5);}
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

        var combined=report.Sections.FirstOrDefault(s=>s.Title.StartsWith("Overall assessment",StringComparison.Ordinal));
        var modules=report.Sections.Where(s=>s!=combined).ToArray();

        // Results summary table: module, result, status.
        if(modules.Length>0)
        {
            double c1=ContentWidth*.32,c2=ContentWidth*.40;
            double c3=ContentWidth-c1-c2;
            var table=modules.Select(s=>(T:Lines(s.Title,9.5,c1-16,true),R:Lines(s.Summary,9.5,c2-16,false),S:Lines(s.Status,8.5,c3-10,false))).ToList();
            double Hgt((string[] T,string[] R,string[] S) r)=>Math.Max(r.T.Length*LineHeight(9.5),Math.Max(r.R.Length*LineHeight(9.5),r.S.Length*LineHeight(8.5)))+RowPad*2;
            double total=HeadingHeight(11.5)+20+table.Sum(r=>Hgt(r));
            Ensure(Math.Min(total,HeadingHeight(11.5)+20+2*Hgt(table[0])));
            Heading("Results summary");
            void Header(){Rect(M,y,ContentWidth,18,Panel);Text("MODULE",M+6,y+5,7.5,true,Strong);Text("RESULT",M+c1+6,y+5,7.5,true,Strong);Text("STATUS",M+c1+c2+6,y+5,7.5,true,Strong);y+=20;}
            Header();
            for(int i=0;i<table.Count;i++)
            {
                double h=Hgt(table[i]);
                if(h>Remaining()){NewPage();Header();}
                double ty=y+RowPad;foreach(var l in table[i].T){Text(l,M+6,ty,9.5,true);ty+=LineHeight(9.5);}
                ty=y+RowPad;foreach(var l in table[i].R){Text(l,M+c1+6,ty,9.5);ty+=LineHeight(9.5);}
                ty=y+RowPad;foreach(var l in table[i].S){Text(l,M+c1+c2+6,ty+.5,8.5,false,StatusColor(modules[i].Status));ty+=LineHeight(8.5);}
                Hair(y+h-.5);
                y+=h;
            }
            y+=20;
        }

        if(combined is not null)Block(combined,true);

        if(modules.Length>0)
        {
            Ensure(HeadingHeight(12.5)+60);
            Text("Detailed Results",M,y,15,true);y+=LineHeight(15)+8;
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
            string right="Session "+report.Session;Text(right,W-M-ReportFontMetrics.Width(right,7.5,false),H-45,7.5,false,Muted);
            string pageText="Page "+page+" of "+pages.Count;Text(pageText,W-M-ReportFontMetrics.Width(pageText,7.5,true),H-34,7.5,true);
        }
        return Assemble(pages.Select(p=>p.ToString()).ToList(),logoJpeg,logoWidth,logoHeight);
    }

    private const int FirstPageObject=11;

    private static byte[] Assemble(List<string> contents,byte[] logoJpeg,int logoWidth,int logoHeight)
    {
        using var pdf=new MemoryStream();
        void A(string s)=>pdf.Write(Encoding.ASCII.GetBytes(s));
        int count=FirstPageObject-1+contents.Count*2;var offsets=new long[count+1];
        void Obj(int id,string body){offsets[id]=pdf.Position;A($"{id} 0 obj\n{body}\nendobj\n");}
        void Stream(int id,string dictionary,byte[] data)
        {offsets[id]=pdf.Position;A($"{id} 0 obj\n<< {dictionary} /Length {data.Length} >>\nstream\n");pdf.Write(data);A("\nendstream\nendobj\n");}
        // Simple TrueType font with WinAnsi encoding: the font object, its descriptor and the compressed font file (objects 7 to 10).
        void WriteFont(int id,string name,byte[] file,bool semi)
        {
            int descriptor=id==3?7:9,fontFile=descriptor+1;
            var widths=string.Join(" ",Enumerable.Range(32,224).Select(c=>ReportFontMetrics.WidthOfCode(c,semi)));
            Obj(id,$"<< /Type /Font /Subtype /TrueType /BaseFont /{name} /FirstChar 32 /LastChar 255 /Widths [{widths}] /Encoding /WinAnsiEncoding /FontDescriptor {descriptor} 0 R >>");
            Obj(descriptor,$"<< /Type /FontDescriptor /FontName /{name} /Flags 32 /FontBBox [{(semi?"-771 -331 2583 1111":"-739 -322 2583 1108")}] /ItalicAngle 0 /Ascent 969 /Descent -241 /CapHeight 727 /StemV {(semi?110:80)} /FontFile2 {fontFile} 0 R >>");
            using var packedFont=new MemoryStream();
            using(var z=new ZLibStream(packedFont,CompressionLevel.Optimal,true))z.Write(file);
            Stream(fontFile,$"/Filter /FlateDecode /Length1 {file.Length}",packedFont.ToArray());
        }
        A("%PDF-1.4\n");pdf.Write(new byte[]{37,226,227,207,211,10});
        Obj(1,"<< /Type /Catalog /Pages 2 0 R /Lang (en) >>");
        Obj(2,$"<< /Type /Pages /Count {contents.Count} /Kids [{string.Join(" ",Enumerable.Range(0,contents.Count).Select(i=>$"{FirstPageObject+i*2} 0 R"))}] >>");
        var regular=ReportFontFiles.Load(false);var semi=ReportFontFiles.Load(true);
        if(regular is null||semi is null)
        {
            Obj(3,"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
            Obj(4,"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
            for(int unused=7;unused<=10;unused++)Obj(unused,"null");
        }
        else
        {
            WriteFont(3,"Inter-Regular",regular,false);
            WriteFont(4,"Inter-SemiBold",semi,true);
        }
        Stream(5,$"/Type /XObject /Subtype /Image /Width {logoWidth} /Height {logoHeight} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode",logoJpeg);
        Obj(6,"<< /Title (Assessment Report) /Producer (ARSL Psychomotor Testing) >>");
        for(int i=0;i<contents.Count;i++)
        {
            int id=FirstPageObject+2*i;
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
