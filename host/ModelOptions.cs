namespace UmiLink;

// Only model names, advertised choices and effective preferences are sent to the client.
// Never forward the rest of config/read (providers, auth, paths or tool settings).
internal sealed record ModelOptions(string Id,string Name,string[] Efforts,string Effort,bool Default,string[] Tiers,string Tier)
{
    private static string SpeedId(string? speed)=>speed?.Trim().ToLowerInvariant() switch {
        "fast" or "priority"=>"priority","ultrafast"=>"ultrafast","default" or "standard"=>"default",_=>""
    };
    public static ModelOptions[] Read(JsonElement result,JsonElement config)
    {
        var preferred=config.Str("model",100);
        var all=result.Values("data").Where(m=>!m.Is("hidden")&&m.Str("id",100)!="").ToArray();
        bool hasPreferred=all.Any(m=>m.Str("id",100)==preferred);
        bool allowSpeed=config.Get("features").Get("fast_mode").ValueKind!=JsonValueKind.False;
        return all.Select(m=>{
            var id=m.Str("id",100);
            var selected=hasPreferred?id==preferred:m.Is("isDefault");
            var efforts=m.Values("supportedReasoningEfforts").Select(e=>e.Str("reasoningEffort",40))
                .Where(e=>e.Length>0).Distinct().ToArray();
            var effort=selected?config.Str("model_reasoning_effort",40):"";
            if(!efforts.Contains(effort))effort=m.Str("defaultReasoningEffort",40);
            if(!efforts.Contains(effort))effort=efforts.FirstOrDefault()??"";
            var available=m.Values("serviceTiers").Select(x=>x.Str("id",32)).ToArray();
            if(available.Length==0)
                available=m.Values("additionalSpeedTiers").Where(t=>t.ValueKind==JsonValueKind.String).Select(t=>t.GetString()!).ToArray();
            var tiers=allowSpeed ? available.Select(SpeedId).Where(t=>t is "priority" or "ultrafast")
                .Distinct().OrderBy(t=>t=="priority"?0:1).ToArray() : Array.Empty<string>();
            var tier=SpeedId(config.Str("service_tier",32));
            if(tier=="")tier=SpeedId(m.Str("defaultServiceTier",32));
            return new ModelOptions(id,Json.SafeName(m.Str("displayName")),efforts,effort,selected,tiers,tiers.Contains(tier)?tier:"default");
        }).ToArray();
    }
    public (string Effort,string Tier) Resolve(JsonElement selection)
    {
        var effort=selection.Str("effort",40);
        if(effort.Length==0)effort=Effort;
        if(effort!=""&&!Efforts.Contains(effort))throw new InvalidOperationException("Mô hình này không hỗ trợ mức suy luận đã chọn. Hãy chọn lại.");
        var requested=selection.Str("serviceTier",32);
        var tier=requested==""?Tier:SpeedId(requested);
        if(tier!="default"&&!Tiers.Contains(tier))throw new InvalidOperationException("Mô hình này không hỗ trợ chế độ tốc độ đã chọn. Hãy chọn lại.");
        return (effort,tier);
    }
    public void Apply(Dictionary<string,object?> parameters,string effort,string tier,bool turn,bool liveUpdates=false)
    {
        parameters["model"]=Id;
        if(!turn)
        {
            // These are session overrides, never changes to the user's config file.
            var config=new Dictionary<string,object?>{["features.default_mode_request_user_input"]=true};
            // Only Umi Link's own writer can publish turn/settings/update. A
            // temporary Desktop seed releases its writer before any real turn.
            if(liveUpdates)config["features.step_model_switching"]=true;
            if(effort!="")config["model_reasoning_effort"]=effort;
            parameters["config"]=config;
        }
        else if(effort!="")parameters["effort"]=effort;
        // Explicit "default" turns Fast back off on a thread where it was previously used.
        parameters["serviceTier"]=tier;
    }
}
