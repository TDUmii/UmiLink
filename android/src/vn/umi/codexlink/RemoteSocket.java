package vn.umi.codexlink;

import org.java_websocket.client.WebSocketClient;
import org.java_websocket.drafts.Draft_6455;
import org.java_websocket.handshake.ServerHandshake;
import java.io.*;
import java.net.*;
import java.nio.ByteBuffer;
import java.util.Arrays;
import java.util.Collections;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicBoolean;
import javax.net.ssl.SSLParameters;

// Adapt WSS frames to the platform TLS client. The self-contained socket pair is
// closed to the network, and transports only the inner authenticated TLS records.
final class RemoteSocket extends WebSocketClient {
    private final Socket pipe;
    private final AtomicBoolean ending=new AtomicBoolean();
    private volatile boolean accepted;
    private volatile Exception failure;
    private RemoteSocket(String host,Socket bridge)throws Exception{
        super(new URI("wss://"+host+"/umi/v1"),new Draft_6455(Collections.emptyList(),4*1024*1024),
            Collections.singletonMap("User-Agent","UmiLink/1.4"),10000);
        pipe=bridge;
        setTcpNoDelay(true);setConnectionLostTimeout(36);
    }
    @Override protected void onSetSSLParameters(SSLParameters options){options.setEndpointIdentificationAlgorithm("HTTPS");}
    @Override public void onOpen(ServerHandshake handshake){
        if(ending.get()){close(1000);return;}
        accepted=handshake.getHttpStatus()==101;
    }
    @Override public void onMessage(String message){end();}
    @Override public void onMessage(ByteBuffer bytes){
        try{
            if(!accepted||bytes.remaining()>4*1024*1024)throw new IOException();
            OutputStream sink=pipe.getOutputStream();
            if(bytes.hasArray())sink.write(bytes.array(),bytes.arrayOffset()+bytes.position(),bytes.remaining());
            else{byte[] b=new byte[bytes.remaining()];bytes.get(b);sink.write(b);}
        }catch(Exception e){end();}
    }
    @Override public void onError(Exception e){failure=e;end();}
    @Override public void onClose(int code,String reason,boolean remote){end();}
    private void end(){
        if(!ending.compareAndSet(false,true))return;
        try{pipe.close();}catch(Exception ignored){}
        try{if(isOpen())close(1000);}catch(Exception ignored){}
        try{Socket s=getSocket();if(s!=null)s.close();}catch(Exception ignored){}
    }
    private void writeLoop(){
        try{
            InputStream src=pipe.getInputStream();
            byte[] buf=new byte[32768];int count;
            while(isOpen()&&(count=src.read(buf))>0){
                send(Arrays.copyOf(buf,count));
                // Never enqueue unbounded video or image data on a slow mobile link.
                long until=Link.now()+9000;
                while(hasBufferedData()&&isOpen()){
                    if(Link.now()>until)throw new IOException();
                    Thread.sleep(2);
                }
            }
        }catch(Exception ignored){}
        finally{end();}
    }
    static Socket open(String server)throws Exception{return open(server,null);}
    static Socket open(String server,Reconnect.Attempt attempt)throws Exception {
        if(!RemoteRoutes.validName(server))throw new IOException();
        InetAddress local=InetAddress.getByName("127.0.0.1");
        Socket inner=new Socket(),bridge=null;
        RemoteSocket tunnel=null;
        try{
            try(ServerSocket listener=new ServerSocket()){
                listener.bind(new InetSocketAddress(local,0),1);listener.setSoTimeout(1200);
                inner.bind(new InetSocketAddress(local,0));
                inner.connect(listener.getLocalSocketAddress(),1200);
                bridge=listener.accept();
                if(!inner.getLocalSocketAddress().equals(bridge.getRemoteSocketAddress()))throw new IOException();
                bridge.setTcpNoDelay(true);inner.setTcpNoDelay(true);
            }
            tunnel=new RemoteSocket(server,bridge);
            if(attempt!=null)attempt.watch(tunnel::end);
            if(!tunnel.connectBlocking(12,TimeUnit.SECONDS)||!tunnel.accepted||attempt!=null&&attempt.stopped()){
                Exception cause=tunnel.failure;
                if(cause!=null)throw cause;
                throw new IOException();
            }
            Thread writer=new Thread(tunnel::writeLoop,"Umi Remote TLS");writer.setDaemon(true);writer.start();
            return inner;
        }catch(Exception e){
            if(tunnel!=null)tunnel.end();
            try{inner.close();if(bridge!=null)bridge.close();}catch(Exception ignored){}
            throw e;
        }
    }
}
