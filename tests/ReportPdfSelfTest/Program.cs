using PsychomotorTesting.Desktop.Views.Preview;

// Builds the report with the real builder, away from Windows, and checks the layout rules.
// Usage: dotnet run --project tests/ReportPdfSelfTest [logo.jpg width height [output folder]]
int failures=0;
void Check(bool ok,string message){if(!ok){failures++;Console.WriteLine("FAIL: "+message);}else Console.WriteLine("PASS: "+message);}
byte[] logo;int lw=1,lh=1;
if(args.Length>=3&&File.Exists(args[0])){logo=File.ReadAllBytes(args[0]);lw=int.Parse(args[1]);lh=int.Parse(args[2]);}
else logo=Convert.FromBase64String("/9j/4AAQSkZJRgABAQEASABIAAD/2wBDAP//////////////////////////////////////////////////////////////////////////////////////wgALCAABAAEBAREA/8QAFBABAAAAAAAAAAAAAAAAAAAAAP/aAAgBAQABPxA=");
string? outDir=args.Length>=4?args[3]:null;
if(outDir is not null)Directory.CreateDirectory(outDir);

Check(ReportFontFiles.Load(false) is {Length:>1000}&&ReportFontFiles.Load(true) is {Length:>1000},"report font files are compiled into the program");
Check(System.Text.Encoding.Latin1.GetString(ReportPdfBuilder.Build(new AssessmentReport("Org","C","ID","S","D","M","N","St","","W","I",[],false),logo,lw,lh)).Contains("/FontFile2"),"the PDF embeds the Inter font files, not the Helvetica fallback");

static ReportSection S(string title,string summary,string status,params string[] lines)=>new(title,summary,status,lines);
var durations=new double?[]{38.9,35.2,33.8,31.7,30.1,29.5,27.8,26.1,24.2,22.1};
var runLines=durations.Select((d,i)=>$"Run {i+1} / attempt 1: {d} s; excursions {4-i/3}; error duration {Math.Round(4.5-i*0.32,2)}%; Completed").ToList();
runLines.Add("Mean duration of the ten runs: 29.84 s");runLines.Add("Mean error duration of the ten runs: 3.06 %");
runLines.Add("Time improvement from run 1 to run 10: 43.2%");runLines.Add("Error duration reduction: 2.88 percentage points");runLines.Add("Excursion reduction: 3");
var sections=new[]{
    S("Determination","365 / 405 correct on time","Completed | Synthetic example","Normal: correct 126/135, delayed 5, incorrect 2, missed 2.","Stress: correct 112/135, delayed 12, incorrect 6, missed 5.","Recovery: correct 127/135, delayed 4, incorrect 2, missed 2."),
    S("Signal Detection","37 / 40 targets detected","Completed | Synthetic example","Targets detected: 37","Targets presented: 40","Missed targets: 3","False alarm intervals: 2","Detection rate: 92.5%","Median hit time: 0.82 s","Detection sensitivity (d prime): 3.31"),
    new("Two Hand Coordination","10 runs completed","Completed | Synthetic example",runLines.ToArray(),durations),
    S("Time and Movement Anticipation","48 trials completed","Completed | Synthetic example","Median absolute time deviation: 0.72 s","Median position deviation: 36 design units"),
    S("Cognitrone","192 / 200 correct | 96% accuracy","Completed | Synthetic example","Correct responses: 192","Accuracy: 96%","Correct matches: 77","Correct rejections: 115","Incorrect rejections: 3","False alarms: 5","Omissions: 0","Working time: 16.2 min","Mean response time: 4.86 s"),
    S("Overall assessment","77.00 % | Grade B | Average","Fictional example | Fictional normalised scores","Determination Test: 80.00 % | B+ | Good","Signal Detection: 75.00 % | B | Average","Two Hand Coordination: 85.00 % | A | Very Good","Time and Movement Anticipation: 65.00 % | C+ | Below Average","Cognitrone: 80.00 % | B+ | Good","Areas requiring review: Time and Movement Anticipation.","Equal weight of 20 % for each of the five modules. Overall = average of the five module scores.","A grade C or C+ marks an area for review. It is not a fitness determination.")};
var sample=new AssessmentReport("Allied Rental Services Limited","Example Candidate","FICTIONAL-001","SAMPLE-0001","2026-12-20","Full assessment","Drivers (example)","Completed","","FICTIONAL SAMPLE - NOT A REAL ASSESSMENT",
    "Results are descriptive and provisional. No approved occupational norms are installed. Console and display timing have not been physically calibrated. Do not use this report for fitness, hiring or safety decisions.",sections,true,"0.20.0");

void Verify(string name,AssessmentReport report,bool expectSplit=false)
{
    var placed=new List<PlacedBox>();
    var bytes=ReportPdfBuilder.Build(report,logo,lw,lh,placed);
    if(outDir is not null)File.WriteAllBytes(Path.Combine(outDir,name+".pdf"),bytes);
    var text=System.Text.Encoding.Latin1.GetString(bytes);
    Check(text.StartsWith("%PDF-1.4")&&text.TrimEnd().EndsWith("%%EOF"),name+": PDF header and trailer");
    int pages=placed.Max(p=>p.Page);
    Check(System.Text.RegularExpressions.Regex.Matches(text,"/Type /Page /Parent").Count==pages,name+": page objects match the pages used ("+pages+")");
    var outside=placed.Where(p=>p.Kind=="text"&&(p.X<ReportPdfBuilder.M-0.5||p.X+p.Width>ReportPdfBuilder.W-ReportPdfBuilder.M+0.5)).ToList();
    Check(outside.Count==0,name+": no text outside the side margins"+(outside.Count>0?" e.g. "+outside[0]:""));
    var low=placed.Where(p=>p.Kind=="text"&&p.Top<ReportPdfBuilder.H-52&&p.Top+p.Height>ReportPdfBuilder.H-60).ToList();
    Check(low.Count==0,name+": no body text runs into the footer"+(low.Count>0?" e.g. "+low[0]:""));
    var high=placed.Where(p=>p.Top<0).ToList();
    Check(high.Count==0,name+": nothing above the page");
    var fragments=placed.Where(p=>p.Kind.StartsWith("fragment:")).GroupBy(p=>p.Kind).ToList();
    foreach(var g in fragments)
    {
        bool split=g.Count()>1;
        if(!expectSplit)Check(!split,name+": block not cut: "+g.Key[9..]);
        foreach(var f in g)if(f.Top+f.Height>ReportPdfBuilder.H-52)Check(false,name+": block end above footer "+g.Key);
    }
    if(expectSplit)Check(fragments.Any(g=>g.Count()>1),name+": a block longer than one page is split between rows");
    Check(placed.Where(p=>p.Kind=="text").Select(p=>p.Page).Distinct().Count()==pages,name+": no empty page");
}
Verify("sample",sample);
Check(ReportPdfBuilder.CanRender(sample),"sample can be rendered with the report font");

var longLines=Enumerable.Range(1,160).Select(i=>$"Item {i}: value {i*3} with a long explanation text that wraps over more than one line in the value column so row heights differ for item {i}").ToArray();
var many=Enumerable.Range(1,25).Select(i=>S("Module "+i,"Result "+i+" of many with some words to wrap around the summary column of the table","Completed | Input",new[]{"Alpha: "+i,"Beta: "+(i*2),"Plain note without a colon that is long enough to wrap onto a second line inside the block of module "+i+".","Gamma: "+new string('x',300)})).ToList();
many.Add(new("Very long block","160 rows","Completed",longLines,durations));
Verify("stress",sample with{Sections=many.ToArray(),Candidate="A Candidate With An Extremely Long Name That Needs To Wrap Over Several Lines Of The Card "+new string('N',60),Reason="Operator ended the test early. "+new string('r',200)},expectSplit:true);
Verify("empty",sample with{Sections=[],Reason="",Interpretation=""});
Verify("one",sample with{Sections=[S("Only","One","Completed")]});
Verify("special",sample with{Product="1.1.0",Candidate="Zoë (Ünal) \\ back\\slash – dash — em ’quote’ “double” … ·",Sections=[S("Test (brackets)","Résumé \\ ( ) naïve","Completed · input","Label (a): value ) with ( parens \\ and é")]});
Check(!ReportPdfBuilder.CanRender(sample with{Candidate="\u0627\u062D\u0645\u062F"}),"Arabic script is not rendered by the report font, so the Unicode renderer is used");
Check(ReportPdfBuilder.CanRender(sample with{Candidate="Zoë – ’ “ ” … € Ünal"}),"Latin letters with accents and common punctuation are supported");
// Load: many reports one after the other (for example an administrator exporting reports all day).
{
    var watch=System.Diagnostics.Stopwatch.StartNew();long before=GC.GetTotalMemory(true);int bytesTotal=0;
    for(int i=0;i<500;i++)bytesTotal+=ReportPdfBuilder.Build(sample with{Session="LOAD-"+i,Candidate="Candidate "+i},logo,lw,lh).Length;
    watch.Stop();long after=GC.GetTotalMemory(true);
    Console.WriteLine($"Load: 500 four page reports in {watch.ElapsedMilliseconds} ms ({watch.ElapsedMilliseconds/500.0:0.0} ms each), {bytesTotal/500/1024} KB each, memory growth {(after-before)/1024} KB.");
    Check(watch.ElapsedMilliseconds/500.0<100,"a report is built in under 100 ms on average");
    Check(after-before<20_000_000,"memory does not grow with the number of reports");
    var big=sample with{Sections=many.Concat(Enumerable.Range(1,200).Select(i=>S("Extra "+i,"R","S","A: 1","B: 2"))).ToArray()};
    watch.Restart();var bigBytes=ReportPdfBuilder.Build(big,logo,lw,lh);watch.Stop();
    Console.WriteLine($"Load: a report with {big.Sections.Length} modules built in {watch.ElapsedMilliseconds} ms, {bigBytes.Length/1024} KB.");
    Check(watch.ElapsedMilliseconds<3000,"a report with more than 200 modules is built in under 3 seconds");
}
Console.WriteLine(failures==0?"Report PDF self test passed.":failures+" failure(s).");
return failures==0?0:1;
