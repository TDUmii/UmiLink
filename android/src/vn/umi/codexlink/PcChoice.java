package vn.umi.codexlink;

import java.util.Arrays;
import java.util.HashMap;

// No hostname or network address is ever supplied by the switcher. A choice
// binds one transport to one pinned PC (or a nearby first-time pairing).
final class PcChoice {
    // One instance per TLS session, never shared with another computer.
    // Delay only an automatic route upgrade, not the send itself. A broken
    // session is discarded normally. No message content or retries here.
    static final class Delivery {
        private final HashMap<String,Long> pending=new HashMap<>();
        synchronized void sending(String op,String action,String rid,long now){
            if(rid.isEmpty()||rid.length()>80)return;
            switch(op){
                case "send":case "steer":case "steerQueued":case "decision":break;
                case "schedule":if("save".equals(action)||"cancel".equals(action))break;return;
                default:return;
            }
            if(pending.size()>=32)waiting(now);
            if(pending.size()<32)pending.put(rid,now+54000);
        }
        synchronized void received(String kind,String rid,boolean steering){
            if(pending.isEmpty()||rid.isEmpty())return;
            switch(kind){
                case "accepted":if(steering)return;break;
                case "steerResult":case "queuedSteerResult":case "decisionAck":case "scheduled":case "error":break;
                default:return;
            }
            pending.remove(rid);
        }
        synchronized boolean waiting(long now){
            if(pending.isEmpty())return false;
            pending.values().removeIf(deadline->deadline<=now);
            return !pending.isEmpty();
        }
    }
    static boolean valid(String value){return Arrays.asList("auto","usb","wifi","remote").contains(value);}
    static String choose(String requested,String saved,boolean trusted,boolean remote){
        String route=requested.isEmpty()?saved:requested;
        if(!valid(route))return null;
        if("remote".equals(route)&&(!trusted||!remote))return requested.isEmpty()?"auto":null;
        return route;
    }
    static String nickname(String value){
        String clean=value.replaceAll("[\\p{Cc}\\p{Cf}\\p{Zl}\\p{Zp}<>]","").trim();
        return clean.codePointCount(0,clean.length())<=32?clean:null;
    }
}
