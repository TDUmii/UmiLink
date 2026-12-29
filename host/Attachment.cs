namespace UmiLink;

// One user-picked, locally resized JPEG. Never accept filesystem paths or remote URLs.
internal static class Attachment
{
    internal const int MaxBytes=750_000;
    private const string Prefix="data:image/jpeg;base64,";
    private static InvalidDataException Invalid()=>new("Ảnh không hợp lệ hoặc quá lớn. Hãy chọn ảnh khác.");
    internal static IEnumerable<JsonElement> Inline(JsonElement item)
    {
        if(item.Str("type")!="userMessage")yield break;
        foreach(var c in item.Values("content"))
        {
            if(c.Str("type")!="image"||c.Get("url").ValueKind!=JsonValueKind.String)continue;
            var s=c.Get("url").GetString();
            if(s is not {Length:>32 and <=1_650_000})continue;
            if(s.StartsWith(Prefix,StringComparison.Ordinal)||s.StartsWith("data:image/png;base64,",StringComparison.Ordinal)
                ||s.StartsWith("data:image/webp;base64,",StringComparison.Ordinal))yield return c;
        }
    }
    internal static object[] Input(JsonElement p,string text)
    {
        object input=new {type="text",text,text_elements=Array.Empty<object>()};
        var field=p.Get("image");
        if(field.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)return [input];
        if(field.ValueKind!=JsonValueKind.String)throw Invalid();
        string data=field.GetString()!;
        if(data=="")return [input];
        if(!data.StartsWith(Prefix,StringComparison.Ordinal)||data.Length>Prefix.Length+MaxBytes/3*4)throw Invalid();
        byte[] jpg;
        try{jpg=Convert.FromBase64String(data[Prefix.Length..]);}catch(FormatException){throw Invalid();}
        if(jpg.Length<24||jpg.Length>MaxBytes||jpg[0]!=0xff||jpg[1]!=0xd8||jpg[^2]!=0xff||jpg[^1]!=0xd9)throw Invalid();
        bool dimensions=false;
        for(int i=2;i+8<jpg.Length;)
        {
            if(jpg[i++]!=255)throw Invalid();
            while(i<jpg.Length&&jpg[i]==255)i++;
            if(i+7>=jpg.Length)throw Invalid();
            int type=jpg[i++];
            if(type==0xda)break;
            int n=(jpg[i]<<8)|jpg[i+1];
            if(n<2||i+n>jpg.Length)throw Invalid();
            if(type==0xc0||type==0xc1||type==0xc2)
            {
                int h=(jpg[i+3]<<8)|jpg[i+4],w=(jpg[i+5]<<8)|jpg[i+6];
                if(n<8||w<1||h<1||w>1920||h>1920)throw Invalid();
                dimensions=true;break;
            }
            i+=n;
        }
        if(!dimensions)throw Invalid();
        return [input,new {type="image",url=data}];
    }
}
