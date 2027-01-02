using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace UmiLink;

// The raw counters, network generation and system drive never enter the protocol.
[StructLayout(LayoutKind.Sequential)]
internal struct SensorReading
{
    public ulong Tick, Idle, Kernel, User, Ram, Available, Drive, Free, Rx, Tx, Generation;
    public int Battery, Mains;
}

internal sealed record PcVitals(int? Cpu,long? Memory,long? Available,long? Drive,long? Free,
    long? Down,long? Up,int? Battery,bool? Mains,long Uptime)
{
    private static long? MiB(ulong n)=>n>long.MaxValue?null:(long)(n>>20);
    private static long? Rate(ulong n,ulong prior,ulong elapsed)
        =>n<prior||elapsed==0?null:(long)Math.Min(1e13,(n-prior)*1000d/elapsed);
    internal static PcVitals Between(SensorReading a,SensorReading b)
    {
        var elapsed=b.Tick>a.Tick?b.Tick-a.Tick:0;
        bool valid=a.Tick!=0&&elapsed is >=200 and <=15000;
        bool same=valid&&a.Generation!=0&&a.Generation==b.Generation;
        int? cpu=null;
        if(valid&&a.Kernel>0&&b.Kernel>=a.Kernel&&b.User>=a.User&&b.Idle>=a.Idle){
            double total=(double)(b.Kernel-a.Kernel)+(b.User-a.User);
            var idle=b.Idle-a.Idle;
            if(total>0&&idle<=total)cpu=(int)Math.Round(100*(1-idle/total));
        }
        bool memory=b.Ram>0&&b.Available<=b.Ram,drive=b.Drive>0&&b.Free<=b.Drive;
        return new(cpu,memory?MiB(b.Ram):null,memory?MiB(b.Available):null,
            drive?MiB(b.Drive):null,drive?MiB(b.Free):null,
            same?Rate(b.Rx,a.Rx,elapsed):null,same?Rate(b.Tx,a.Tx,elapsed):null,
            b.Battery is >=0 and <=100?b.Battery:null,b.Mains is 0 or 1?b.Mains==1:null,(long)(b.Tick/1000));
    }
}

internal sealed class PcSensors
{
    private SensorReading previous;
    private PcVitals? sample;
    private long last;
    private readonly object gate=new();
    private bool useNative=Bundled;
#if UMI_NATIVE
    internal const bool Bundled=true;
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.System32)]
    [DllImport("umi_sensors.dll",ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)]
    private static extern int umi_sample_v1(out SensorReading value,uint bytes);
    internal static bool Native(out SensorReading value)=>umi_sample_v1(out value,(uint)Marshal.SizeOf<SensorReading>())==1;
#else
    internal const bool Bundled=false;
    internal static bool Native(out SensorReading value){value=default;return false;}
#endif
    internal PcVitals Read()
    {
        lock(gate){
            var now=Environment.TickCount64;
            if(sample!=null&&now-last<800)return sample;
            SensorReading next=default;
            if(useNative){
                try{useNative=Native(out next);}
                catch(Exception e)when(e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException){useNative=false;}
            }
            if(!useNative)next=Managed();
            sample=PcVitals.Between(previous,next);
            // An initial system or network query can itself take longer than
            // the cache window. Give the finished sample its full lifetime.
            last=Environment.TickCount64;previous=next;
            return sample;
        }
    }

    // Development builds can run without Cargo. Also a reference implementation
    // for measuring the complete FFI call and checking counter units.
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryInfo {
        public uint Length, Load;
        public ulong Total,Available,PageFile,PageFree,Virtual,VirtualFree,Extended;
    }
    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MemoryInfo info);
    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out FILETIME idle,out FILETIME kernel,out FILETIME user);
    private static ulong Time(FILETIME f)=>((ulong)(uint)f.dwHighDateTime<<32)|(uint)f.dwLowDateTime;
    internal static SensorReading Managed()
    {
        var r=new SensorReading{Tick=(ulong)Environment.TickCount64,Battery=-1,Mains=-1};
        if(GetSystemTimes(out var idle,out var kernel,out var user)){
            r.Idle=Time(idle);r.Kernel=Time(kernel);r.User=Time(user);
        }
        var memory=new MemoryInfo{Length=(uint)Marshal.SizeOf<MemoryInfo>()};
        if(GlobalMemoryStatusEx(ref memory)){r.Ram=memory.Total;r.Available=memory.Available;}
        try{
            var drive=new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
            r.Drive=(ulong)drive.TotalSize;r.Free=(ulong)drive.AvailableFreeSpace;
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
        try{
            var power=System.Windows.Forms.SystemInformation.PowerStatus;
            if((power.BatteryChargeStatus&System.Windows.Forms.BatteryChargeStatus.NoSystemBattery)==0&&power.BatteryLifePercent is >=0 and <=1)
                r.Battery=(int)Math.Round(power.BatteryLifePercent*100);
            r.Mains=(int)power.PowerLineStatus;
        }catch(InvalidOperationException){}
        try{
            foreach(var n in NetworkInterface.GetAllNetworkInterfaces()){
                if(n.OperationalStatus!=OperationalStatus.Up||n.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)continue;
                var stats=n.GetIPStatistics();
                r.Rx+=(ulong)stats.BytesReceived;r.Tx+=(ulong)stats.BytesSent;
                r.Generation^=(uint)StringComparer.Ordinal.GetHashCode(n.Id);
            }
        }catch(NetworkInformationException){r.Generation=0;}
        return r;
    }
}
