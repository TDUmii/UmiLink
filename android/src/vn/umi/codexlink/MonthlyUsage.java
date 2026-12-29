package vn.umi.codexlink;

import java.io.EOFException;
import java.io.IOException;
import java.io.InputStream;
import java.time.Instant;
import java.time.YearMonth;
import java.time.ZoneId;

// Kept independent of Android so rollover, overhead, large totals and denial
// can be tested with a fixed clock. All sizes use decimal MB like file previews.
final class MonthlyUsage {
    static final long MB=1_000_000L, MAX_MB=100_000L, MIN_SESSION=16_384L;
    static final int READ_BLOCK=8192;
    interface Receipt {void received(int wireBytes,boolean more)throws IOException;}
    static int frameCost(int size){return size+68+size/48;}
    // A chat snapshot may be several MB. Charge data as it arrives so a
    // partial frame or a disconnect cannot bypass the allowance. Include
    // framing once, independent of how the socket fragments the payload.
    static void readFrame(InputStream in,byte[] dst,Receipt receipt)throws IOException{
        int offset=0,accounted=0;
        while(offset<dst.length){
            int n=in.read(dst,offset,Math.min(READ_BLOCK,dst.length-offset));
            if(n<=0)throw new EOFException();
            offset+=n;
            int cost=frameCost(offset);
            receipt.received(cost-accounted,offset<dst.length);
            accounted=cost;
        }
    }
    private YearMonth period;
    private long used;
    private int limitMb;
    MonthlyUsage(String saved,long bytes,int limit,long time,ZoneId zone){
        YearMonth current=month(time,zone);
        try{period=YearMonth.parse(saved);}catch(Exception invalid){period=current;}
        used=Math.max(0L,bytes);
        limitMb=limit>=0&&limit<=MAX_MB?limit:0;
        advance(time,zone);
    }
    private static YearMonth month(long time,ZoneId zone){return YearMonth.from(Instant.ofEpochMilli(time).atZone(zone));}
    boolean advance(long time,ZoneId zone){
        YearMonth current=month(time,zone);
        // Travelling to an earlier time zone must not grant a second allowance.
        if(!current.isAfter(period))return false;
        period=current;used=0;return true;
    }
    String period(){return period.toString();}
    long resetAt(ZoneId zone){return period.plusMonths(1).atDay(1).atStartOfDay(zone).toInstant().toEpochMilli();}
    boolean configure(long mb){
        if(mb<0||mb>MAX_MB)return false;
        limitMb=(int)mb;return true;
    }
    int limitMb(){return limitMb;}
    long used(){return used;}
    long left(){return limitMb==0?Long.MAX_VALUE:Math.max(0L,limitMb*MB-used);}
    boolean paused(){return limitMb>0&&left()<MIN_SESSION;}
    boolean warning(){return limitMb>0&&used>=limitMb*800_000L;}
    boolean fits(long bytes){return bytes>=0&&!paused()&&bytes<=left();}
    boolean mediaFits(long bytes){
        if(bytes<=0||bytes>200_000_000L)return false;
        // Leave room for control frames, connection and transfer overhead.
        return fits(bytes+bytes/32+MIN_SESSION);
    }
    boolean charge(long bytes,boolean received){
        if(bytes<0||(!received&&!fits(bytes)))return false;
        used=bytes>Long.MAX_VALUE-used?Long.MAX_VALUE:used+bytes;
        return limitMb==0||used<=limitMb*MB;
    }
}
