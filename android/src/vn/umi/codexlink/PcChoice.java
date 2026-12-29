package vn.umi.codexlink;

import java.util.Arrays;

// No hostname or network address is ever supplied by the switcher. A choice
// binds one transport to one pinned PC (or a nearby first-time pairing).
final class PcChoice {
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
