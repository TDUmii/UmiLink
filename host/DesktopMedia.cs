using System.Net.Http.Headers;

namespace UmiLink;

// A WebView2-only resource. The name is random for every open and expires
// with the viewer. No documents, file paths or external URIs are navigated.
internal sealed class DesktopMedia
{
    private string request="",path="";
    private long generation;
    private MediaSource? file;
    internal async Task Open(JsonElement p,CodexEngine engine,Action<object> send)
    {
        var rid=p.Str("rid",80);
        if(!Guid.TryParseExact(rid,"D",out _))return;
        Close();
        request=rid;
        var tag=generation;
        bool Current()=>tag==Volatile.Read(ref generation);
        try{
            var source=await Task.Run(()=>engine.OpenMedia(p,Current));
            if(!Current()){source.Dispose();return;}
            file=source;
            path="media/"+Json.Id();
            send(new {kind="mediaReady",rid,url=path});
        }catch{
            if(Current())send(new{kind="mediaError",rid,message=MediaTransfer.CannotOpen});
        }
    }
    internal void Close(string? rid=null)
    {
        if(rid!=null&&rid!=request)return;
        Interlocked.Increment(ref generation);
        request=path="";file?.Dispose();file=null;
    }
    internal sealed record Response(Stream? Body,int Status,string Reason,string Headers);
    internal Response? Get(string resource,string range)
    {
        if(file==null||resource!=path)return null;
        return Serve(file,range);
    }
    internal static Response Serve(MediaSource source,string range)
    {
        var size=source.View.Size;
        string headers="Content-Type: "+source.View.Mime+"\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nAccept-Ranges: bytes";
        long start=0,end=size-1;
        bool partial=range.Length>0;
        if(partial){
            Response Invalid()=>new(null,416,"Range Not Satisfiable",headers+"\r\nContent-Range: bytes */"+size+"\r\nContent-Length: 0");
            if(range.Length>100||!RangeHeaderValue.TryParse(range,out var parsed)||parsed.Unit!="bytes"||parsed.Ranges.Count!=1)return Invalid();
            var requested=parsed.Ranges.First();
            if(requested.From is long from){start=from;end=Math.Min(end,requested.To??end);}
            else if(requested.To is >0)start=Math.Max(0,size-requested.To.Value);
            else return Invalid();
            if(start>end||start<0||start>=size)return Invalid();
            headers+=$"\r\nContent-Range: bytes {start}-{end}/{size}";
        }
        var body=new Section(source,start,end-start+1);
        return new(body,partial?206:200,partial?"Partial Content":"OK",headers+"\r\nContent-Length: "+body.Length);
    }
    private sealed class Section(MediaSource source,long start,long count):Stream
    {
        private long at;
        public override long Length=>count;
        public override bool CanRead=>true;
        public override bool CanSeek=>true;
        public override bool CanWrite=>false;
        public override long Position{get=>at;set=>at=value>=0&&value<=count?value:throw new IOException();}
        public override void Flush(){}
        public override int Read(byte[] buffer,int offset,int length)
        {
            int take=(int)Math.Min(count-at,length);
            if(take==0)return 0;
            try{source.Read(start+at,buffer.AsSpan(offset,take));at+=take;return take;}
            catch(Exception){return 0;}
        }
        public override long Seek(long offset,SeekOrigin origin)=>
            Position=checked(offset+(origin switch{SeekOrigin.Begin=>0,SeekOrigin.Current=>at,SeekOrigin.End=>count,_=>throw new IOException()}));
        public override void SetLength(long value)=>throw new NotSupportedException();
        public override void Write(byte[] buffer,int offset,int length)=>throw new NotSupportedException();
    }
}
