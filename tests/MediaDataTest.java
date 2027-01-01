package vn.umi.codexlink;

import java.io.*;
import java.nio.ByteBuffer;
import java.nio.charset.StandardCharsets;
import java.util.UUID;

public final class MediaDataTest {
    static int checks;
    static void check(boolean ok){checks++;if(!ok)throw new AssertionError("Failed media check "+checks);}
    static byte[] frame(String rid,int at,int bytes){
        return ByteBuffer.allocate(MediaData.HEADER+bytes).put((byte)0x55).put((byte)0x4d).put((byte)1)
            .put(rid.getBytes(StandardCharsets.US_ASCII)).putInt(at).array();
    }
    static void reject(MediaData.Window w,byte[] frame)throws Exception{
        int n=w.received;
        try{w.consume(frame);throw new AssertionError("Unexpected payload");}catch(IOException expected){check(w.received==n);}
    }
    public static void main(String[] args)throws Exception{
        // A silent connection must recover even if no IOException arrives.
        Reconnect.Pulse pulse=new Reconnect.Pulse(200);
        check(!pulse.stale(9699));check(pulse.stale(9700));
        pulse.frame(12000);pulse.changed(12200);
        check(!pulse.stale(15799));check(pulse.stale(15800));
        pulse.frame(15801);pulse.changed(16200);pulse.frame(17800);
        check(!pulse.stale(20000));
        pulse.changed(21000);pulse.changed(22000);
        check(pulse.stale(24600)); // repeated callbacks cannot extend the deadline
        check(Reconnect.backoff(1,true)==800&&Reconnect.backoff(2,true)==1600);
        check(Reconnect.backoff(100,true)==12000&&Reconnect.backoff(7,false)==30000);
        Reconnect.Attempt dial=new Reconnect.Attempt(500,true);
        check(!dial.expired(18499)&&dial.expired(18500));
        Reconnect.Attempt local=new Reconnect.Attempt(600,false);
        check(local.expired(11600)&&!local.expired(11599));
        try(java.net.ServerSocket listener=new java.net.ServerSocket(0,1,java.net.InetAddress.getLoopbackAddress());
            java.net.Socket tcp=new java.net.Socket(listener.getInetAddress(),listener.getLocalPort());
            java.net.Socket peer=listener.accept()){
            java.util.concurrent.FutureTask<Integer> read=new java.util.concurrent.FutureTask<>(()->tcp.getInputStream().read());
            Thread reader=new Thread(read);reader.setDaemon(true);reader.start();
            dial.watch(()->{throw new AssertionError("cancelled previous transport");});
            dial.watch(()->{try{tcp.close();}catch(IOException e){throw new AssertionError(e);}});
            dial.cancel().run();check(dial.cancel()==null&&dial.stopped());
            check(!local.stopped()&&tcp.isClosed());
            try{read.get(2,java.util.concurrent.TimeUnit.SECONDS);throw new AssertionError("blocked socket was not closed");}
            catch(java.util.concurrent.ExecutionException e){check(e.getCause() instanceof IOException);}
            try{dial.watch(()->{});throw new AssertionError("stale dial resumed");}
            catch(InterruptedIOException expected){check(!local.stopped());}
        }
        PcChoice.Delivery wire=new PcChoice.Delivery();
        wire.sending("read","","read",0);
        wire.sending("schedule","list","list",0);
        wire.sending("yogaStatus","","read-yoga",0);
        check(!wire.waiting(0));
        wire.sending("send","","first",20);
        wire.sending("steer","","second",30);
        wire.received("opening","first",false);
        wire.received("accepted","second",true);
        check(wire.waiting(40));
        wire.received("accepted","first",false);
        wire.received("steerResult","other",false);
        check(wire.waiting(45));
        wire.received("steerResult","second",false);
        check(!wire.waiting(50));
        wire.sending("decision","","reply",70);
        wire.received("decisionProgress","reply",false);
        check(wire.waiting(90));
        wire.received("decisionAck","reply",false);
        check(!wire.waiting(91));
        wire.sending("schedule","save","job",95);
        check(wire.waiting(96));
        wire.received("scheduled","job",false);
        check(!wire.waiting(97));
        wire.sending("steerQueued","","manual",110);
        wire.received("error","manual",false);
        check(!wire.waiting(112));
        wire.sending("send","","lost",500);
        check(wire.waiting(54499));
        check(!new PcChoice.Delivery().waiting(505));
        check(!wire.waiting(54500));
        check(PcChoice.choose("remote","auto",false,true)==null);
        check(PcChoice.choose("remote","wifi",true,false)==null);
        check(PcChoice.choose("invalid","wifi",true,true)==null);
        check("auto".equals(PcChoice.choose("","remote",true,false)));
        check("wifi".equals(PcChoice.choose("wifi","remote",true,true)));
        check("remote".equals(PcChoice.choose("remote","wifi",true,true)));
        check("usb".equals(PcChoice.choose("","usb",true,true)));
        check("Máy nhà".equals(PcChoice.nickname(" <Máy nhà>\u202e ")));
        check(PcChoice.nickname("0123456789 0123456789 0123456789 0123456789")==null);
        check(!MediaData.limited(true,false,false,true,true,false));
        check(!MediaData.limited(false,true,true,false,false,true));
        check(MediaData.limited(false,true,false,true,false,false));
        check(MediaData.limited(false,true,true,true,false,true));
        check(MediaData.limited(false,true,true,false,true,true));
        check(MediaData.limited(false,true,true,false,false,false));
        check(MediaData.limited(false,false,false,false,false,true));
        check(!MediaData.permitted(true,true,true,false));
        check(!MediaData.permitted(true,false,false,true));
        check(MediaData.permitted(false,true,false,false));
        check(MediaData.permitted(true,true,false,true));
        check(MediaData.permitted(true,false,true,false));
        check(MediaData.valid("video","video/mp4",199999999));
        check(!MediaData.valid("video","video/mp4",200000000));
        check(!MediaData.valid("video","video/mp4",Long.MAX_VALUE));
        check(!MediaData.valid("image","video/mp4",1234));
        check(!MediaData.valid("image","image/svg+xml",1000));
        check(!MediaData.valid("image","image/png",-1));
        check(MediaData.valid("image","image/webp",50000000));
        check(!MediaData.valid("image","image/png",50000001));
        String rid=UUID.randomUUID().toString();
        MediaData.Window w=new MediaData.Window(rid,MediaData.CHUNK*10+7);
        reject(w,frame(rid,0,MediaData.CHUNK));
        check(w.grant(false)==4);check(w.grant(false)==4);check(w.grant(false)==0);
        check(!w.consume(frame(UUID.randomUUID().toString(),0,77)));
        check(w.received==0);reject(w,frame(rid,17,MediaData.CHUNK));
        reject(w,frame(rid,0,17));reject(w,frame(rid,0,MediaData.CHUNK+1));
        for(int n=0;n<10;n++){
            int offset=w.received;
            check(w.consume(frame(rid,offset,MediaData.CHUNK)));
            reject(w,frame(rid,offset,MediaData.CHUNK));w.grant(false);
        }
        reject(w,frame(rid,w.received,8));
        check(w.consume(frame(rid,w.received,7)));check(w.received==w.size&&w.grant(false)==0);
        w=new MediaData.Window(rid,199999999);
        check(w.grant(true)==1);check(w.grant(true)==0);
        check(w.consume(frame(rid,0,MediaData.CHUNK)));check(w.grant(true)==1);
        check(w.requested-w.received==MediaData.CHUNK);
        File root=new File(args[0]);File tmp=new File(root,"test-media.bin");
        try(RandomAccessFile f=new RandomAccessFile(tmp,"rw")){
            f.write(new byte[]{10,11,12,13,14,15,16,17,18,19});
            MediaData.Range full=MediaData.Range.parse(null,10);
            check(!full.partial&&full.length()==10);
            MediaData.Range suffix=MediaData.Range.parse("bytes=-3",10);
            check(suffix.partial&&suffix.start==7&&suffix.end==9);
            check(MediaData.Range.parse("bytes=3-",10).length()==7);
            check(MediaData.Range.parse("bytes=3-88",10).length()==7);
            for(String value:new String[]{"bytes=4-1","bytes=-0","bytes=-","bytes=10-","bytes=0-4,5-6","bad",
                "bytes=99999999999999999999999-","bytes=-999999999999999999999999999999","bytes=0-1\r\nX: y"})check(MediaData.Range.parse(value,10)==null);
            InputStream one=MediaData.Range.parse("bytes=1-2",10).readFrom(f.getChannel());
            InputStream two=suffix.readFrom(f.getChannel());
            check(one.read()==11&&two.read()==17&&one.read()==12&&one.read()==-1);
            check(two.skip(999)==2&&two.read()==-1);
            one.close();two.close();check(f.getChannel().isOpen());
            one=full.readFrom(f.getChannel());f.getChannel().close();check(one.read()==-1);one.close();
        }
        check(tmp.delete());
        if(File.separatorChar=='/'){
            try(RandomAccessFile f=MediaData.anonymous(root,8192)){
                f.write(new byte[8192]);
                check(f.length()==8192);check(root.list((d,n)->n.startsWith("umi-view-")).length==0);
            }
        }
        System.out.println("Media checks passed: "+checks);
    }
}
