namespace UmiLink;

// Request only Codex's quota view. Never pass an account identifier, tier,
// login state, reset credits, or provider response through to a peer.
internal sealed partial class CodexEngine
{
    internal event Action? QuotaChanged;
    private long lastLimitEvent;
    internal async Task<CockpitStats.Snapshot?> ReadPersonalQuota()
    {
        var source=rpc;
        if(status!="ready"||!source.Alive)return null;
        try{
            var limits=await source.Request("account/rateLimits/read",new{excludeResetCreditDetails=true},12);
            return source==rpc?PersonalQuota.Parse(limits,Json.Now):null;
        }catch(Exception){return null;}
    }
}

internal static class PersonalQuota
{
    internal static CockpitStats.Snapshot? Parse(JsonElement result,long now)
    {
        var standard=result.Get("rateLimitsByLimitId").Get("codex");
        if(standard.ValueKind!=JsonValueKind.Object)standard=result.Get("rateLimits");
        if(standard.ValueKind!=JsonValueKind.Object||standard.Str("limitId") is not ("" or "codex"))return null;
        int? five=null,week=null;
        long fiveReset=0,weekReset=0;
        foreach(var slot in new[]{"primary","secondary"}){
            var window=standard.Get(slot);
            var fraction=window.Get("usedPercent");
            if(fraction.ValueKind!=JsonValueKind.Number||!fraction.TryGetDouble(out var used)||!double.IsFinite(used)||used is <0 or >100)continue;
            var remaining=(int)Math.Round(100-used,MidpointRounding.AwayFromZero);
            long seconds=window.Num("resetsAt");
            var at=seconds is >0 and <32_503_680_000L?seconds*1000:0;
            switch(window.Num("windowDurationMins")){
                case 300: five=remaining;fiveReset=at;break;
                case 10080: week=remaining;weekReset=at;break;
            }
        }
        if(five==null&&week==null)return null;
        return new(true,"personal",1,1,five,week,null,0,now,[],"",fiveReset,weekReset);
    }
}
