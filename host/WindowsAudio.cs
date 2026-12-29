using System.Runtime.InteropServices;

namespace UmiLink;

// Identifiers are local only. They pin a gesture to the endpoint the user saw
// even if a headset is plugged in before the phone's command reaches Windows.
internal sealed record AudioEndpoint(string Id,bool Muted,int Volume);
internal sealed record AudioSnapshot(AudioEndpoint? Speaker,AudioEndpoint? Mic)
{
    internal object View(string ticket)=>new{ticket,volume=Speaker?.Volume,speaker=Speaker?.Muted,mic=Mic?.Muted};
}
internal sealed record AudioChange(string Target,int Value)
{
    internal bool Capture=>Target=="mic";
    internal static AudioChange? Parse(JsonElement p)
    {
        var key=p.Get("target");
        var value=p.Get("value");
        if(key.ValueKind!=JsonValueKind.String)return null;
        return key.GetString() switch{
            "volume" when value.ValueKind==JsonValueKind.Number&&value.TryGetInt32(out int n)&&n is >=0 and <=100=>new("volume",n),
            "speaker" or "mic" when value.ValueKind is JsonValueKind.True or JsonValueKind.False=>new(key.GetString()!,value.GetBoolean()?1:0),
            _=>null
        };
    }
}

internal interface IWindowsAudio
{
    AudioSnapshot Read();
    bool Apply(AudioChange change,AudioSnapshot previous,Func<Func<bool>,bool> authorized);
}

// Windows Core Audio, default console playback and recording endpoints.
// There is no capture client or audio stream. Each COM object is acquired
// and released on the same worker thread, including device-change failures.
internal sealed class WindowsAudio : IWindowsAudio
{
    [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] private class Enumerator {}
    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevices {
        [PreserveSig] int EnumAudioEndpoints(int flow,uint mask,out IntPtr result);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
    }
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevice {
        [PreserveSig] int Activate(in Guid iid,uint context,IntPtr parameters,[MarshalAs(UnmanagedType.IUnknown)] out object result);
        [PreserveSig] int OpenPropertyStore(uint access,out IntPtr store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IVolume {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr callback);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr callback);
        [PreserveSig] int GetChannelCount(out uint count);
        [PreserveSig] int SetMasterVolumeLevel(float level,IntPtr context);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level,IntPtr context);
        [PreserveSig] int GetMasterVolumeLevel(out float level);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint channel,float level,IntPtr context);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel,float level,IntPtr context);
        [PreserveSig] int GetChannelVolumeLevel(uint channel,out float level);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel,out float level);
        [PreserveSig] int SetMute(int mute,IntPtr context);
        [PreserveSig] int GetMute(out int mute);
    }
    private static void Release(object? rcw){if(rcw!=null&&Marshal.IsComObject(rcw))Marshal.ReleaseComObject(rcw);}
    private static AudioEndpoint? Endpoint(bool capture,Func<AudioEndpoint,IVolume,bool>? commit=null)
    {
        object? devices=null,activated=null;
        IDevice? device=null;
        try{
            devices=new Enumerator();
            if(((IDevices)devices).GetDefaultAudioEndpoint(capture?1:0,0,out device)<0||device==null||
                device.GetId(out var id)<0||string.IsNullOrEmpty(id))return null;
            var iid=typeof(IVolume).GUID;
            if(device.Activate(in iid,23,IntPtr.Zero,out activated)<0||activated is not IVolume volume||
               volume.GetMute(out var mute)<0)return null;
            float level=0;
            if(!capture&&(volume.GetMasterVolumeLevelScalar(out level)<0||!float.IsFinite(level)||level is <0 or >1))return null;
            var endpoint=new AudioEndpoint(id,mute!=0,(int)Math.Round(level*100));
            if(commit!=null&&!commit(endpoint,volume))return null;
            return endpoint;
        }
        catch(Exception e)when(e is COMException or InvalidCastException or InvalidComObjectException or UnauthorizedAccessException){return null;}
        finally{Release(activated);Release(device);Release(devices);}
    }
    public AudioSnapshot Read()=>new(Endpoint(false),Endpoint(true));
    public bool Apply(AudioChange change,AudioSnapshot previous,Func<Func<bool>,bool> authorized)
    {
        var expected=change.Capture?previous.Mic:previous.Speaker;
        if(expected==null)return false;
        return Endpoint(change.Capture,(endpoint,volume)=>{
            if(endpoint!=expected)return false;
            return authorized(()=>change.Target switch{
                "volume" when change.Value is >=0 and <=100=>volume.SetMasterVolumeLevelScalar(change.Value/100f,IntPtr.Zero)>=0,
                "speaker" or "mic" when change.Value is 0 or 1=>volume.SetMute(change.Value,IntPtr.Zero)>=0,
                _=>false
            });
        })!=null;
    }
}
