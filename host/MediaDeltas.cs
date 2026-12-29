namespace UmiLink;

// The history projection will supply a sanitized completed message and media
// descriptors. Don't stream the embedded bytes first, even if the provider
// splits a data URI over many notifications.
internal sealed class MediaDeltas
{
    private readonly Dictionary<(string Thread,string Item),string> waiting=new();
    private readonly object gate=new();
    private static readonly string[] Prefixes=["data:image/","data:video/"];
    internal string Feed(string thread,string item,string delta)
    {
        lock(gate){
            var key=(thread,item);
            if(waiting.TryGetValue(key,out var held)&&held=="!")return "";
            var text=held+delta;
            int pending=0,start=text.Length;
            foreach(var prefix in Prefixes){
                int i=text.IndexOf(prefix,StringComparison.OrdinalIgnoreCase);
                if(i>=0)start=Math.Min(start,i);
                for(int n=Math.Min(text.Length,prefix.Length-1);n>pending;n--){
                    if(!text.AsSpan(text.Length-n).Equals(prefix.AsSpan(0,n),StringComparison.OrdinalIgnoreCase))continue;
                    pending=n;break;
                }
            }
            if(start<text.Length){waiting[key]="!";return text[..start];}
            if(pending==0){waiting.Remove(key);return text;}
            waiting[key]=text[^pending..];return text[..^pending];
        }
    }
    internal void Complete(string thread,string? item=null)
    {
        lock(gate){
            if(item!=null)waiting.Remove((thread,item));
            else foreach(var key in waiting.Keys.Where(k=>k.Thread==thread).ToArray())waiting.Remove(key);
        }
    }
    internal void Reset(){lock(gate)waiting.Clear();}
}
