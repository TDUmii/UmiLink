package vn.umi.codexlink;

import java.io.*;
import java.nio.ByteBuffer;
import java.nio.channels.FileChannel;
import java.nio.charset.StandardCharsets;
import java.util.Arrays;
import java.util.List;

// Plain Java so the policy, byte limits, frame order and HTTP seek behavior
// can also be exercised without an attached Android device.
final class MediaData {
    static final int HEADER=43,CHUNK=131072,VIDEO_LIMIT=200000000,IMAGE_LIMIT=50000000;
    private static final List<String> IMAGES=Arrays.asList("image/png","image/jpeg","image/webp","image/gif","image/bmp","image/avif");
    private static final List<String> VIDEOS=Arrays.asList("video/mp4","video/webm","video/quicktime");
    static boolean limited(boolean usb,boolean known,boolean wifiOrEthernet,boolean mobile,boolean vpn,boolean unmetered){
        return !usb&&(!known||!wifiOrEthernet||mobile||vpn||!unmetered);
    }
    static boolean permitted(boolean limited,boolean video,boolean allowImages,boolean allowVideo){
        return !limited||(video?allowVideo:allowImages);
    }
    static boolean valid(String kind,String mime,long size){
        return size>0&&("video".equals(kind)?size<VIDEO_LIMIT&&VIDEOS.contains(mime):
            "image".equals(kind)&&size<=IMAGE_LIMIT&&IMAGES.contains(mime));
    }
    static final class Window {
        final String rid;
        final int size;
        int received,requested;
        Window(String id,int length){rid=id;size=length;}
        int grant(boolean limited){
            if(requested>=size)return 0;
            int waiting=requested-received;
            if(limited?waiting>0:waiting>4*CHUNK)return 0;
            int count=Math.min(limited?1:4,(size-requested+CHUNK-1)/CHUNK);
            requested=Math.min(size,requested+CHUNK*count);
            return count;
        }
        // Ignore a late frame from an old view, fail the current transfer if
        // a chunk is duplicated, missing, unsolicited or larger than announced.
        boolean consume(byte[] frame)throws IOException{
            if(frame.length<=HEADER||frame[0]!=0x55||frame[1]!=0x4d||frame[2]!=1)throw new IOException();
            if(!rid.equals(new String(frame,3,36,StandardCharsets.US_ASCII)))return false;
            int start=ByteBuffer.wrap(frame,39,4).getInt();
            int count=frame.length-HEADER;
            if(start!=received||count!=Math.min(CHUNK,size-received)||count>requested-received)throw new IOException();
            received+=count;
            return true;
        }
    }

    static RandomAccessFile anonymous(File cache,int size)throws IOException{
        if(cache.getUsableSpace()<size+16L*1024*1024)throw new IOException("space");
        File name=File.createTempFile("umi-view-",".part",cache);
        RandomAccessFile file=null;
        try{
            file=new RandomAccessFile(name,"rw");
            // Android keeps an open descriptor alive after unlink. No pathname
            // exists by the time the first payload byte can be written.
            if(!name.delete()||name.exists())throw new IOException("unlink");
            return file;
        }catch(IOException|RuntimeException e){
            if(file!=null)try{file.close();}catch(IOException ignored){}
            if(name.exists())name.delete();
            throw e;
        }
    }

    static final class Range {
        final long start,end;
        final boolean partial;
        private Range(long first,long last,boolean slice){start=first;end=last;partial=slice;}
        long length(){return end-start+1;}
        static Range parse(String header,long size){
            if(size<=0)return null;
            if(header==null||header.isEmpty())return new Range(0,size-1,false);
            if(header.length()>70||!header.matches("bytes=[0-9]*-[0-9]*"))return null;
            int split=header.indexOf('-');
            try{
                if(split==6){
                    long suffix=Long.parseLong(header.substring(7));
                    return suffix>0?new Range(Math.max(0,size-suffix),size-1,true):null;
                }
                long start=Long.parseLong(header.substring(6,split));
                long end=split==header.length()-1?size-1:Math.min(size-1,Long.parseLong(header.substring(split+1)));
                if(start>end||start>=size)return null;
                return new Range(start,end,true);
            }catch(NumberFormatException e){return null;}
        }
        InputStream readFrom(final FileChannel channel){
            return new InputStream(){
                private long at=start;
                private boolean closed;
                @Override public int available(){return closed||!channel.isOpen()?0:(int)Math.max(0,end-at+1);}
                @Override public int read()throws IOException{
                    byte[] single=new byte[1];return read(single,0,1)<0?-1:single[0]&255;
                }
                @Override public int read(byte[] b,int off,int len)throws IOException{
                    if(len==0)return 0;
                    int count=Math.min(len,available());
                    if(count<=0)return -1;
                    int n=channel.read(ByteBuffer.wrap(b,off,count),at);
                    if(n>0)at+=n;
                    return n;
                }
                @Override public long skip(long n){long take=Math.max(0,Math.min(n,available()));at+=take;return take;}
                @Override public void close(){closed=true;}
            };
        }
    }
}
