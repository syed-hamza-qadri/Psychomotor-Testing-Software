using System.IO;
using System.Text;
namespace PsychomotorTesting.Desktop;

// Operations and exception types only. Never write passwords, CNICs, names,
// SQL statements, paths from exceptions, payloads or raw exception messages.
internal static class DiagnosticLog
{
    private static readonly object Gate=new();
    private static readonly Dictionary<string,(long At,int Skipped)> Recent=new();
    internal static void Fault(string operation,Exception ex)
    {
        try
        {
            lock(Gate)
            {
                // The same fault repeated by a timer (every few milliseconds) is written once per two seconds.
                string key=operation+"|"+ex.GetType().FullName;long now=Environment.TickCount64;int skipped=0;
                if(Recent.TryGetValue(key,out (long At,int Skipped) last))
                {
                    if(now-last.At<2000){Recent[key]=(last.At,last.Skipped+1);return;}
                    skipped=last.Skipped;
                }
                if(Recent.Count>200)Recent.Clear();
                Recent[key]=(now,0);
                string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"EnduraLogics","ARSL-Psychomotor","Diagnostics");
                Directory.CreateDirectory(root);string path=Path.Combine(root,"application.log");
                if(File.Exists(path)&&new FileInfo(path).Length>2_000_000)File.Move(path,path+".previous",true);
                File.AppendAllText(path,$"{DateTimeOffset.UtcNow:O} {operation} {ex.GetType().FullName} HRESULT=0x{ex.HResult:X8}{(skipped>0?$" repeated={skipped}":"")}\n",Encoding.UTF8);
            }
        }
        catch{/* diagnostics cannot prevent shutdown or reveal personal data */}
    }
}
