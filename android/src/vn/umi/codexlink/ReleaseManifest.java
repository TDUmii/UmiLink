package vn.umi.codexlink;

import java.io.*;
import java.net.*;
import java.nio.charset.StandardCharsets;
import java.security.*;
import java.security.spec.X509EncodedKeySpec;
import java.util.Base64;
import org.json.JSONObject;

final class ReleaseManifest {
    static final String RELEASES="https://github.com/TDUmii/UmiLink/releases";
    static final String LATEST=RELEASES+"/latest/download/UmiLink.update.json";
    static final int LIMIT=8192;
    final String version,sha;
    final int code,size;
    private ReleaseManifest(JSONObject payload)throws Exception{
        version=payload.getString("version");code=number(version);
        if(payload.getInt("schema")!=1||payload.getInt("code")!=code)throw new GeneralSecurityException();
        JSONObject apk=payload.getJSONObject("android");
        long length=apk.getLong("size");sha=apk.getString("sha256");
        if(length<1||length>64*1024*1024||!sha.matches("[a-f0-9]{64}"))throw new GeneralSecurityException();
        size=(int)length;
    }
    String download(){return RELEASES+"/download/v"+version+"/UmiLink.apk";}
    static int number(String version)throws GeneralSecurityException{
        if(!version.matches("[1-9][0-9]{0,2}\\.(0|[1-9][0-9]?)\\.(0|[1-9][0-9]?)"))throw new GeneralSecurityException();
        String[] n=version.split("\\.");
        return Integer.parseInt(n[0])*10000+Integer.parseInt(n[1])*100+Integer.parseInt(n[2]);
    }
    static ReleaseManifest verify(byte[] data,String publicKey)throws Exception{
        if(data.length==0||data.length>LIMIT)throw new GeneralSecurityException();
        JSONObject envelope=new JSONObject(new String(data,StandardCharsets.US_ASCII));
        byte[] bytes=Base64.getDecoder().decode(envelope.getString("body"));
        byte[] signature=Base64.getDecoder().decode(envelope.getString("signature"));
        PublicKey key=KeyFactory.getInstance("EC").generatePublic(new X509EncodedKeySpec(Base64.getDecoder().decode(publicKey.trim())));
        Signature proof=Signature.getInstance("SHA256withECDSA");
        proof.initVerify(key);proof.update(bytes);
        if(signature.length>80||!proof.verify(signature))throw new GeneralSecurityException();
        return new ReleaseManifest(new JSONObject(new String(bytes,StandardCharsets.UTF_8)));
    }
    static boolean trusted(URL url){
        String host=url.getHost();
        return "https".equals(url.getProtocol())&&(url.getPort()==-1||url.getPort()==443)&&url.getUserInfo()==null&&url.getRef()==null&&
            ("github.com".equals(host)||"release-assets.githubusercontent.com".equals(host)||"objects.githubusercontent.com".equals(host));
    }
}
