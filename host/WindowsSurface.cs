using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;

namespace UmiLink;

internal sealed record ScreenArea(string Device,Rectangle Bounds);
internal sealed record ScreenFrame(byte[] Jpeg,int Width,int Height,int X,int Y);
internal interface IScreenSurface
{
    bool Interactive {get;}
    ScreenArea[] Areas();
    ScreenFrame Capture(ScreenArea area,bool detail);
    bool Apply(ScreenGesture gesture);
}

// Normalized, complete actions only. A lost connection can never leave a drag
// waiting for a second packet to release the mouse. No shell, clipboard, raw
// virtual key codes or system shortcuts are part of this protocol.
internal sealed record ScreenGesture(string Action,Point Start,Point End=default,int Steps=0,string Text="",ushort Key=0)
{
    internal static ScreenGesture? Parse(JsonElement p,Rectangle area)
    {
        if(area.Width<=0||area.Height<=0)return null;
        bool Coordinate(string field,int size,out int result){
            result=0;var e=p.Get(field);
            if(e.ValueKind!=JsonValueKind.Number||!e.TryGetInt32(out int n)||n is <0 or >10000)return false;
            result=(int)Math.Round(n*(size-1)/10000d);return true;
        }
        Point? Target(string x,string y)=>Coordinate(x,area.Width,out var dx)&&Coordinate(y,area.Height,out var dy)?
            new Point(area.Left+dx,area.Top+dy):null;
        string action=p.Str("action",16);
        if(action=="text"){
            string text=p.Str("text",161);
            if(text.Length is <1 or >160||text.Any(char.IsControl))return null;
            return new(action,default,Text:text);
        }
        if(action=="key"){
            ushort key=p.Str("key",16) switch{"Backspace"=>8,"Tab"=>9,"Enter"=>13,"Escape"=>27,
                "ArrowLeft"=>37,"ArrowUp"=>38,"ArrowRight"=>39,"ArrowDown"=>40,_=>(ushort)0};
            return key==0?null:new(action,default,Key:key);
        }
        if(Target("x","y") is not {} start)return null;
        return action switch{
            "click" or "double" or "right" or "move"=>new(action,start),
            "drag" when Target("toX","toY") is {} end=>new(action,start,end),
            "scroll" when p.Num("steps") is >=-6 and <=6 and not 0=>new(action,start,Steps:(int)p.Num("steps")),
            _=>null
        };
    }
}

internal sealed class WindowsSurface:IScreenSurface
{
    public bool Interactive=>CodexWindow.InteractiveDesktop();
    public ScreenArea[] Areas()=>Forms.Screen.AllScreens.OrderByDescending(s=>s.Primary).ThenBy(s=>s.DeviceName)
        .Select(s=>new ScreenArea(s.DeviceName,s.Bounds)).ToArray();

    [DllImport("user32.dll")] private static extern nint GetDC(nint hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint hwnd,nint dc);
    [DllImport("gdi32.dll")] private static extern int SetStretchBltMode(nint dc,int mode);
    [DllImport("gdi32.dll")] private static extern bool StretchBlt(nint dest,int x,int y,int width,int height,nint source,
        int left,int top,int w,int h,uint operation);
    internal static Size SizeFor(Size size,bool detail)
    {
        if(size.Width<=0||size.Height<=0)throw new InvalidDataException();
        double ratio=Math.Min(1,(detail?1440d:960d)/Math.Max(size.Width,size.Height));
        return new(Math.Max(1,(int)Math.Round(size.Width*ratio)),Math.Max(1,(int)Math.Round(size.Height*ratio)));
    }
    private static readonly Lazy<ImageCodecInfo> Jpeg=new(()=>ImageCodecInfo.GetImageEncoders().First(x=>x.FormatID==ImageFormat.Jpeg.Guid));
    internal static byte[] Encode(Bitmap bitmap,bool detail)
    {
        const int maximum=245_760;
        using var bytes=new MemoryStream();
        foreach(long quality in detail?new long[]{64,42,22,10}:new long[]{47,30,15,8}){
            bytes.SetLength(0);
            using var options=new EncoderParameters(1);
            options.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,quality);
            bitmap.Save(bytes,Jpeg.Value,options);
            if(bytes.Length is >0 and <=maximum)return bytes.ToArray();
        }
        throw new InvalidDataException();
    }
    public ScreenFrame Capture(ScreenArea area,bool detail)
    {
        if(!Interactive)throw new InvalidOperationException();
        Rectangle r=area.Bounds;
        var size=SizeFor(r.Size,detail);
        using var bmp=new Bitmap(size.Width,size.Height,PixelFormat.Format24bppRgb);
        // Scale at the source. Even a 4K display never allocates a full-size
        // screenshot, and no frame is backed by a file or the clipboard.
        using(var g=Graphics.FromImage(bmp)){
            nint from=GetDC(0);
            if(from==0)throw new InvalidOperationException();
            try{
                nint to=g.GetHdc();
                try{
                    SetStretchBltMode(to,4); // HALFTONE
                    if(!StretchBlt(to,0,0,bmp.Width,bmp.Height,from,r.Left,r.Top,r.Width,r.Height,0x00CC0020))
                        throw new InvalidOperationException();
                }finally{g.ReleaseHdc(to);}
            }finally{ReleaseDC(0,from);}
        }
        var pos=Forms.Cursor.Position;
        int x=-1,y=-1;
        if(r.Contains(pos)){
            x=(int)Math.Round((pos.X-r.Left)*10000d/Math.Max(1,r.Width-1));
            y=(int)Math.Round((pos.Y-r.Top)*10000d/Math.Max(1,r.Height-1));
        }
        return new(Encode(bmp,detail),bmp.Width,bmp.Height,x,y);
    }

    [StructLayout(LayoutKind.Sequential)] private struct Mouse
    {
        public int X,Y,Data;
        public uint Flags,Time;
        public nuint Extra;
    }
    [StructLayout(LayoutKind.Sequential)] private struct Keyboard
    {
        public ushort Key,Scan;
        public uint Flags,Time;
        public nuint Extra;
    }
    [StructLayout(LayoutKind.Explicit)] private struct Payload
    {
        [FieldOffset(0)] public Mouse Mouse;
        [FieldOffset(0)] public Keyboard Keyboard;
    }
    [StructLayout(LayoutKind.Sequential)] private struct Input { public uint Type;public Payload Data; }
    [DllImport("user32.dll")] private static extern uint SendInput(uint count,[In] Input[] input,int size);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(Point pt);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint hwnd,uint flags);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd,out uint pid);
    private static bool External(nint window)
    {
        var root=GetAncestor(window,2);
        return root!=0&&GetWindowThreadProcessId(root,out uint pid)!=0&&pid!=Environment.ProcessId;
    }
    internal static int Absolute(int delta,int width)=>Math.Clamp((int)((delta*65536L+32768L)/width),0,65535);
    private static Input Button(uint flag,int wheel=0)=>new(){Data=new(){Mouse=new(){Flags=flag,Data=wheel}}};
    private static Input Move(Point p,Rectangle bounds)=>new(){Data=new(){Mouse=new(){
        X=Absolute(p.X-bounds.X,bounds.Width),Y=Absolute(p.Y-bounds.Y,bounds.Height),Flags=0xC001}}};
    private static Input Key(ushort vk,ushort scan,uint flags)=>new(){Type=1,Data=new(){Keyboard=new(){Key=vk,Scan=scan,Flags=flags}}};
    public bool Apply(ScreenGesture g)
    {
        // Do not convert a tap into a modifier shortcut, disturb a local drag,
        // or let a shared screen approve Umi Link's own consent dialogs.
        if(!Interactive||new[]{1,2,4,16,17,18,91,92}.Any(key=>GetAsyncKeyState(key)<0))return false;
        var inputs=new List<Input>();
        bool keyboard=g.Action is "text" or "key";
        if(keyboard){
            if(!External(GetForegroundWindow()))return false;
            if(g.Action=="text"){
                foreach(char c in g.Text){inputs.Add(Key(0,c,4));inputs.Add(Key(0,c,6));}
            }else{
                uint extended=g.Key is >=37 and <=40?1u:0u;
                inputs.Add(Key(g.Key,0,extended));inputs.Add(Key(g.Key,0,extended|2));
            }
        }else{
            var bounds=Forms.SystemInformation.VirtualScreen;
            if(!bounds.Contains(g.Start)||!External(WindowFromPoint(g.Start)))return false;
            inputs.Add(Move(g.Start,bounds));
            switch(g.Action){
                case "move":break;
                case "double":inputs.Add(Button(2));inputs.Add(Button(4));goto case "click";
                case "click":inputs.Add(Button(2));inputs.Add(Button(4));break;
                case "right":inputs.Add(Button(8));inputs.Add(Button(16));break;
                case "scroll":inputs.Add(Button(0x800,g.Steps*120));break;
                case "drag":
                    if(!bounds.Contains(g.End)||!External(WindowFromPoint(g.End)))return false;
                    inputs.Add(Button(2));
                    for(int i=1;i<=12;i++)inputs.Add(Move(new(g.Start.X+(g.End.X-g.Start.X)*i/12,g.Start.Y+(g.End.Y-g.Start.Y)*i/12),bounds));
                    inputs.Add(Button(4));break;
                default:return false;
            }
        }
        var batch=inputs.ToArray();int size=Marshal.SizeOf<Input>();
        if(batch.Length==0||!Interactive)return false;
        uint written=SendInput((uint)batch.Length,batch,size);
        if(written>0&&written<batch.Length){
            if(keyboard&&written%2==1)SendInput(1,[batch[written]],size);
            else if(!keyboard&&g.Action is "click" or "right" or "double" or "drag")SendInput(1,[batch[^1]],size);
        }
        return written==batch.Length;
    }
}
