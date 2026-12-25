using System.IO;
using System.Text;
namespace PsychomotorTesting.Desktop;

// Operations and exception types only. Never write passwords, CNICs, names,
// SQL statements, paths from exceptions, payloads or raw exception messages.
internal static class DiagnosticLog
{
    private static readonly object Gate=new();
    internal static void Fault(string operation,Exception ex)
    {
        try
        {
            lock(Gate)
            {
                string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"EnduraLogics","ARSL-Psychomotor","Diagnostics");
                Directory.CreateDirectory(root);string path=Path.Combine(root,"application.log");
                if(File.Exists(path)&&new FileInfo(path).Length>2_000_000)File.Move(path,path+".previous",true);
                File.AppendAllText(path,$"{DateTimeOffset.UtcNow:O} {operation} {ex.GetType().FullName} HRESULT=0x{ex.HResult:X8}\n",Encoding.UTF8);
            }
        }
        catch{/* diagnostics cannot prevent shutdown or reveal personal data */}
    }
}
