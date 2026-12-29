package vn.umi.codexlink;

import java.net.*;
import java.nio.charset.StandardCharsets;
import java.security.SecureRandom;
import java.util.Locale;
import org.json.JSONObject;

// Only the memory-resident token crosses the authenticated socket. LAN discovery
// and the QR carry its binding to the phone certificate, never the token.
final class PairInvite {
    private static final SecureRandom random=new SecureRandom();
    final String token,code,qr,address;
    private final String binding;
    final long deadline;
    private long lastReply;
    private static String digest(String data)throws Exception{
        return Identity.hash(data.getBytes(StandardCharsets.US_ASCII));
    }
    PairInvite(String ip,String kid)throws Exception{
        InetAddress a=InetAddress.getByName(ip);
        if(!(a instanceof Inet4Address)||!a.isSiteLocalAddress()||!a.getHostAddress().equals(ip))throw new IllegalArgumentException();
        address=ip;
        byte[] bytes=new byte[32];random.nextBytes(bytes);
        token=Identity.hash(bytes).substring(0,32);
        binding=digest("UmiLink/invite/2|"+kid+"|"+token);
        code=String.format(Locale.US,"%06d",random.nextInt(1000000));
        deadline=Link.now()+120000;
        qr="UMILINK2|"+ip+"|"+binding+"|"+(System.currentTimeMillis()+120000);
    }
    JSONObject view(){return Link.obj("code",code,"qr",qr,"remaining",Math.max(0,deadline-Link.now()));}
    boolean valid(String ip){return deadline>Link.now()&&address.equals(ip);}
    void reply(DatagramSocket socket,DatagramPacket request,String[] parts)throws Exception{
        if(!valid(address)||parts.length!=3||!parts[2].matches("[a-f0-9]{24}")||Link.now()-lastReply<180)return;
        lastReply=Link.now();
        String proof=digest("UmiLink/find/2|"+parts[2]+"|"+code);
        byte[] out=("UML2|OFFER|"+parts[2]+"|"+proof+"|"+binding).getBytes(StandardCharsets.US_ASCII);
        socket.send(new DatagramPacket(out,out.length,request.getAddress(),request.getPort()));
    }
}
