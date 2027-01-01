package vn.umi.codexlink;

import java.io.InterruptedIOException;

// Monotonic times only. This policy neither authenticates a peer nor replays a command.
final class Reconnect {
    private Reconnect(){}
    static long backoff(int failures,boolean visible){
        return Math.min(visible?12000:30000,800L<<Math.max(0,Math.min(6,failures-1)));
    }

    // A frame in the authenticated stream (normally a ping every 1.8 s)
    // proves the route is still alive, even when Android reports a network change.
    static final class Pulse {
        private volatile long last;
        private volatile long changed=-1;
        Pulse(long now){last=now;}
        void frame(long now){last=now;changed=-1;}
        void changed(long now){if(changed<0)changed=now;}
        boolean stale(long now){
            long at=changed;
            return now-last>=9500||(at>=0&&now-at>=3600&&last<=at);
        }
    }

    // The object itself identifies one dial. Late work can never acquire a
    // socket for a newer dial, even when the same PC and route are selected.
    static final class Attempt {
        final long until;
        private Runnable abort;
        private volatile boolean stopped;
        Attempt(long now,boolean remote){until=now+(remote?18000:11000);}
        boolean expired(long now){return now>=until;}
        boolean stopped(){return stopped;}
        synchronized void watch(Runnable stop)throws InterruptedIOException{
            if(stopped)throw new InterruptedIOException();
            abort=stop;
        }
        synchronized Runnable cancel(){
            stopped=true;
            Runnable task=abort;abort=null;
            return task;
        }
    }
}
