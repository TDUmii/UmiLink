using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace UmiLink;

// ADB on Windows omits the usb: field. Match Android transports against
// present USB device instances, never against a TCP endpoint or list order.
internal static class UsbTargets
{
    internal sealed record Device(string Serial,string Transport,bool Yoga,bool Ready);
    internal sealed record Selection(Device? Phone,Device? Tablet,bool Multiple,bool Unauthorized);
    internal static Selection Select(string listing,IEnumerable<string> present)
    {
        var physical=present.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rows=new List<Device>();
        foreach(var line in listing.Split('\n')){
            var parts=line.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
            if(parts.Length<2||!physical.Contains(parts[0])||!Serial(parts[0]))continue;
            var ids=parts.Where(a=>a.StartsWith("transport_id:",StringComparison.Ordinal)).ToArray();
            if(ids.Length!=1||!Regex.IsMatch(ids[0],@"\Atransport_id:[1-9][0-9]{0,17}\z"))continue;
            var yoga=parts.Contains("model:Lenovo_YB1_X90F")&&parts.Contains("device:yeti");
            rows.Add(new(parts[0],ids[0]["transport_id:".Length..],yoga,parts[1]=="device"));
        }
        var devices=rows.Where(d=>d.Ready).ToArray();
        if(devices.DistinctBy(d=>d.Serial,StringComparer.OrdinalIgnoreCase).Count()!=devices.Length||
           devices.DistinctBy(d=>d.Transport).Count()!=devices.Length)return new(null,null,true,false);
        var phones=devices.Where(d=>!d.Yoga).ToArray();
        var tablets=devices.Where(d=>d.Yoga).ToArray();
        return new(phones.Length==1?phones[0]:null,tablets.Length==1?tablets[0]:null,
            phones.Length>1||tablets.Length>1,rows.Any(d=>!d.Ready));
    }
    private static bool Serial(string serial)=>serial!="unknown"&&!serial.StartsWith("emulator-",StringComparison.OrdinalIgnoreCase)&&
        !serial.Contains("_adb-tls-",StringComparison.OrdinalIgnoreCase)&&Regex.IsMatch(serial,@"\A[a-zA-Z0-9_.-]{4,80}\z");

    private const uint PresentUsb=0x100|1; // CM_GETIDLIST_FILTER_PRESENT | ENUMERATOR
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    private static extern uint CM_Get_Device_ID_List_SizeW(out uint count,string filter,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    private static extern uint CM_Get_Device_ID_ListW(string filter,[Out] char[] buffer,uint count,uint flags);
    internal static string[] PresentSerials()
    {
        if(CM_Get_Device_ID_List_SizeW(out var count,"USB",PresentUsb)!=0||count is 0 or >1_048_576)return [];
        var buffer=new char[count];
        if(CM_Get_Device_ID_ListW("USB",buffer,count,PresentUsb)!=0)return [];
        return new string(buffer).Split('\0',StringSplitOptions.RemoveEmptyEntries)
            .Where(instance=>instance.StartsWith(@"USB\VID_",StringComparison.OrdinalIgnoreCase))
            .Select(instance=>instance[(instance.LastIndexOf('\\')+1)..]).Where(Serial).ToArray();
    }

    internal static async Task<Selection> Discover(Func<string[],CancellationToken,Task<string>> run,CancellationToken ct)
    {
        var list=await run(["devices","-l"],ct);
        var pair=Select(list,PresentSerials());
        if(pair.Phone!=null||pair.Tablet!=null||pair.Multiple||pair.Unauthorized)return pair;
        if(!list.Contains("transport_id:",StringComparison.Ordinal))return pair;
        // Some drivers expose a different PnP ID. -d is safe only for a
        // single physical transport, and its serial must still match the list.
        var single=await run(["-d","get-serialno"],ct);
        return Select(list,[single]);
    }
}
