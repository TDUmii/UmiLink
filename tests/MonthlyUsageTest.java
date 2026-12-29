package vn.umi.codexlink;

import java.io.ByteArrayInputStream;
import java.io.EOFException;
import java.io.IOException;
import java.time.Instant;
import java.time.ZoneId;

public final class MonthlyUsageTest {
    static int checks;
    static void check(boolean result){if(!result)throw new AssertionError("Check "+(checks+1));checks++;}
    static long at(String iso){return Instant.parse(iso).toEpochMilli();}
    public static void main(String[] args)throws IOException{
        ZoneId vn=ZoneId.of("Asia/Ho_Chi_Minh");
        long now=at("2026-12-15T04:00:00Z");
        MonthlyUsage u=new MonthlyUsage("",0,0,now,vn);
        check("2026-12".equals(u.period()));
        check(u.resetAt(vn)==at("2026-12-31T17:00:00Z"));
        check(u.fits(9800000000L)&&!u.warning()&&!u.paused());
        check(!u.configure(-1)&&!u.configure(100001));
        check(!u.mediaFits(-1)&&!u.mediaFits(Long.MAX_VALUE));
        check(!u.charge(-1,true)&&u.used()==0);
        check(u.configure(1000)&&u.limitMb()==1000);
        check(u.charge(799999999,false)&&!u.warning());
        check(u.charge(1,true)&&u.warning());
        check(u.mediaFits(100000000)&&!u.mediaFits(199999999));
        check(!u.charge(210000000,false)&&u.used()==800000000);
        check(u.charge(199990000,true)&&u.paused());
        check(!u.charge(20,false)&&u.used()==999990000);
        check(!u.charge(20000,true)&&u.used()==1000010000&&u.left()==0);
        check(u.configure(2000)&&!u.paused()&&u.used()==1000010000);
        check(u.configure(0)&&u.used()==1000010000&&!u.warning());
        check(u.configure(100)&&u.paused());
        MonthlyUsage restored=new MonthlyUsage(u.period(),u.used(),u.limitMb(),now,vn);
        check(restored.paused()&&restored.warning());
        check(!restored.advance(at("2026-11-10T04:00:00Z"),vn)&&restored.paused());
        check(!restored.advance(at("2026-12-31T16:59:59.999Z"),vn));
        check(restored.advance(at("2026-12-31T17:00:00Z"),vn));
        check(!restored.paused()&&restored.limitMb()==100&&restored.used()==0);
        check(restored.charge(1234567,true));
        check(!restored.advance(at("2026-12-31T17:00:00Z"),ZoneId.of("UTC"))&&restored.used()==1234567);
        check(restored.advance(at("2028-02-02T00:00:00Z"),vn)&&restored.resetAt(vn)==at("2028-02-29T17:00:00Z"));
        MonthlyUsage invalid=new MonthlyUsage("unknown",-1,900000,now,vn);
        check(invalid.used()==0&&invalid.limitMb()==0);
        check(invalid.charge(Long.MAX_VALUE-4,true)&&invalid.charge(10,true)&&invalid.used()==Long.MAX_VALUE);
        MonthlyUsage migrated=new MonthlyUsage("2026-10",8912000,100,now,vn);
        check(migrated.used()==0&&migrated.limitMb()==100);
        check(migrated.configure(100000)&&migrated.left()==100000000000L);
        check(migrated.charge(95000000000L,false)&&migrated.warning());
        byte[] snapshot=new byte[3*1024*1024];
        ByteArrayInputStream wire=new ByteArrayInputStream(snapshot);
        MonthlyUsage low=new MonthlyUsage("",980000,1,now,vn);
        try{
            MonthlyUsage.readFrame(wire,snapshot,(n,more)->{
                if(!low.charge(n,true)||more&&low.paused())throw new IOException("paused");
            });
            throw new AssertionError("Read through the limit");
        }catch(IOException stopped){check("paused".equals(stopped.getMessage()));}
        check(snapshot.length-wire.available()==MonthlyUsage.READ_BLOCK);
        check(low.paused()&&low.used()==980000+MonthlyUsage.frameCost(MonthlyUsage.READ_BLOCK));
        check(low.used()<MonthlyUsage.MB);
        byte[] payload=new byte[32771];
        new java.util.Random(7).nextBytes(payload);
        ByteArrayInputStream fragmented=new ByteArrayInputStream(payload){
            @Override public int read(byte[] dst,int start,int len){return super.read(dst,start,Math.min(113,len));}
        };
        MonthlyUsage fragmentedUsage=new MonthlyUsage("",0,0,now,vn);
        byte[] received=new byte[payload.length];
        MonthlyUsage.readFrame(fragmented,received,(n,more)->fragmentedUsage.charge(n,true));
        check(java.util.Arrays.equals(received,payload));
        check(fragmentedUsage.used()==MonthlyUsage.frameCost(payload.length));
        MonthlyUsage partial=new MonthlyUsage("",0,0,now,vn);
        try{
            MonthlyUsage.readFrame(new ByteArrayInputStream(payload,0,9001),received,(n,more)->partial.charge(n,true));
            throw new AssertionError("Accepted truncated payload");
        }catch(EOFException expected){check(partial.used()==MonthlyUsage.frameCost(9001));}
        System.out.println("Monthly usage checks passed: "+checks);
    }
}
