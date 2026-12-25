namespace PsychomotorTesting.Desktop.Views.Preview;

// Advance widths (1000 units per em) of the report font Inter (Regular and SemiBold, SIL Open Font License),
// indexed by the WinAnsi code (0 to 255). They are read from the same font files that are embedded in the PDF
// (Assets\Fonts\Report), so text is measured without WPF or any Windows font. Line breaks are therefore the
// same on every computer and the layout can be tested away from Windows.
internal static class ReportFontMetrics
{
    private static readonly short[] Regular={0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,281,288,466,633,642,982,644,300,365,365,501,662,288,460,288,360,631,407,610,618,646,593,620,566,619,620,288,302,662,662,662,511,966,690,654,730,722,601,590,746,743,269,571,672,565,903,753,765,639,765,644,642,646,744,690,985,682,679,629,365,360,365,471,456,323,562,612,571,612,583,370,613,591,242,242,549,242,876,591,600,612,612,376,528,327,591,562,818,546,562,552,426,333,426,662,0,667,0,241,390,421,864,491,491,413,1335,642,384,1005,0,629,0,0,261,261,440,440,562,500,1000,505,611,528,384,1000,0,552,679,281,288,571,611,725,550,270,568,591,914,454,583,662,0,666,478,456,662,442,446,323,586,603,288,268,304,482,583,802,847,882,511,690,690,690,690,690,690,994,730,601,601,601,601,269,269,269,269,735,753,765,765,765,765,765,662,765,744,744,744,744,679,636,616,562,562,562,562,562,562,917,571,583,583,583,583,242,242,242,242,583,591,600,600,600,600,600,662,600,591,591,591,591,562,612,562};
    private static readonly short[] Bold={0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,252,321,523,644,650,1004,663,326,373,373,540,673,319,465,319,379,660,423,623,636,666,612,640,576,640,640,319,329,673,673,673,543,999,728,659,737,722,605,588,749,746,277,580,703,565,922,759,769,645,773,652,650,660,736,728,1020,720,713,652,373,379,373,481,469,351,574,624,583,624,591,389,625,612,262,262,569,262,900,612,609,624,624,397,549,353,612,587,839,569,588,566,455,359,455,673,0,679,0,272,438,480,956,552,552,444,1372,650,416,1014,0,652,0,0,294,294,507,501,503,500,1000,503,630,549,416,992,0,566,713,252,321,583,629,749,563,316,568,612,914,460,634,673,0,664,452,458,673,454,463,351,614,600,319,332,324,487,634,831,870,907,543,728,728,728,728,728,728,1013,737,605,605,605,605,277,277,277,277,751,759,769,769,769,769,769,673,769,736,736,736,736,713,658,644,574,574,574,574,574,574,913,583,591,591,591,591,262,262,262,262,594,612,609,609,609,609,609,673,609,612,612,612,612,588,624,588};
    private static readonly Dictionary<char,byte> Extra=new()
    {
        ['\u20AC']=0x80,['\u201A']=0x82,['\u0192']=0x83,['\u201E']=0x84,['\u2026']=0x85,['\u2020']=0x86,['\u2021']=0x87,['\u02C6']=0x88,
        ['\u2030']=0x89,['\u0160']=0x8A,['\u2039']=0x8B,['\u0152']=0x8C,['\u017D']=0x8E,['\u2018']=0x91,['\u2019']=0x92,['\u201C']=0x93,
        ['\u201D']=0x94,['\u2022']=0x95,['\u2013']=0x96,['\u2014']=0x97,['\u02DC']=0x98,['\u2122']=0x99,['\u0161']=0x9A,['\u203A']=0x9B,
        ['\u0153']=0x9C,['\u017E']=0x9E,['\u0178']=0x9F
    };
    // WinAnsi byte of a character, or -1 when the report font cannot show it.
    internal static int Code(char c)
    {
        if(c>=' '&&c<='~')return c;
        if(c>=0xA0&&c<=0xFF)return c;
        return Extra.TryGetValue(c,out var b)?b:-1;
    }
    internal static bool Supported(string s)
    {
        foreach(char c in s)if(c is not ('\n' or '\r' or '\t')&&Code(c)<0)return false;
        return true;
    }
    internal static int WidthOfCode(int code,bool bold)=>(bold?Bold:Regular)[code];
    internal static double Width(string s,double size,bool bold)
    {
        var table=bold?Bold:Regular;double total=0;
        foreach(char c in s){int code=Code(c);total+=code<0?table['?']:table[code];}
        return total*size/1000.0;
    }
}

// The two font files that are embedded in the PDF (Inter Regular and SemiBold, Latin subset of about 18 KB each,
// made from the fonts in Assets\Fonts and stored in Assets\Fonts\Report). They are compiled into the program as
// resources; null is returned when a file is missing, and the report then falls back to Helvetica.
internal static class ReportFontFiles
{
    private static readonly byte[]?[] Cache=new byte[]?[2];
    internal static byte[]? Load(bool semiBold)
    {
        int index=semiBold?1:0;
        if(Cache[index] is { } cached)return cached;
        string name="PsychomotorTesting.ReportFont."+(semiBold?"SemiBold":"Regular")+".ttf";
        using var stream=typeof(ReportFontFiles).Assembly.GetManifestResourceStream(name);
        if(stream is null)return null;
        using var memory=new System.IO.MemoryStream();stream.CopyTo(memory);
        return Cache[index]=memory.ToArray();
    }
}
