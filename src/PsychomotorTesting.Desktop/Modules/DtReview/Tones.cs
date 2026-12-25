using System.IO;
using System.Runtime.InteropServices;
namespace DtReview;
internal static class Tones
{
    [DllImport("winmm.dll",EntryPoint="PlaySoundW",ExactSpelling=true,SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySound(IntPtr sound,IntPtr module,uint flags);
    private static readonly object Gate=new();
    private static GCHandle low,high;
    public static bool Preload()
    {
        lock(Gate)
        {
            if(low.IsAllocated&&high.IsAllocated)return true;
            try
            {
                low=GCHandle.Alloc(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"Audio","low.wav")),GCHandleType.Pinned);
                high=GCHandle.Alloc(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"Audio","high.wav")),GCHandleType.Pinned);return true;
            }
            catch{if(low.IsAllocated)low.Free();if(high.IsAllocated)high.Free();return false;}
        }
    }
    public static bool Play(string control)
    {
        lock(Gate)
        {
            if(!Preload())return false;
            return PlaySound((control=="AUDIOLOW"?low:high).AddrOfPinnedObject(),IntPtr.Zero,0x0004u|0x0001u|0x0002u);
        }
    }
    public static void Stop(){lock(Gate)PlaySound(IntPtr.Zero,IntPtr.Zero,0);}
    public static void Release(){lock(Gate){if(!PlaySound(IntPtr.Zero,IntPtr.Zero,0))return;if(low.IsAllocated)low.Free();if(high.IsAllocated)high.Free();}}
}
