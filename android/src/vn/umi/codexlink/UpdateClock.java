package vn.umi.codexlink;

// Use elapsed time so changing the phone clock cannot suppress checks.
// A new application instance deliberately has no previous attempt.
final class UpdateClock {
    static final long INTERVAL=2L*60*60*1000;
    private long last=-1;
    synchronized long remaining(long now){
        return last<0||last>now?0:Math.max(0,INTERVAL-(now-last));
    }
    synchronized boolean begin(long now,boolean automatic){
        if(automatic&&remaining(now)>0)return false;
        last=now;return true;
    }
}
