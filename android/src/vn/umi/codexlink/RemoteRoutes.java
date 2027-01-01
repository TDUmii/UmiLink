package vn.umi.codexlink;

import android.content.SharedPreferences;
import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;
import android.util.Base64;
import org.json.JSONObject;
import java.net.URL;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.security.KeyStore;
import java.util.Arrays;
import java.util.Locale;
import javax.crypto.*;
import javax.crypto.spec.*;
import javax.net.ssl.HttpsURLConnection;

// WebView receives only a readiness boolean. Discovery secrets and addresses
// are exchanged on the pre-paired direct link and kept in native storage.
final class RemoteRoutes {
    private static final String ALIAS="UmiLink.route.v1";
    private final SharedPreferences prefs;
    private final java.util.HashMap<String,Long> lookups=new java.util.HashMap<>();
    private final DataBudget budget;
    RemoteRoutes(SharedPreferences preferences,DataBudget data){prefs=preferences;budget=data;}
    static boolean validName(String s) {
        return s!=null&&s.length()<=253&&!s.endsWith(".local")&&!s.endsWith(".localhost")&&!s.endsWith(".internal")
            &&!s.endsWith(".invalid")&&s.matches("(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\\.)+[a-z]{2,63}");
    }
    static boolean quick(String s){return s!=null&&s.matches("[a-z0-9-]{7,63}\\.trycloudflare\\.com");}
    static boolean validKey(String s){return s!=null&&s.matches("[a-f0-9]{48}:[a-zA-Z0-9+/]{43}=");}
    private static synchronized SecretKey keystore()throws Exception {
        KeyStore ks=KeyStore.getInstance("AndroidKeyStore");ks.load(null);
        if(ks.containsAlias(ALIAS))return (SecretKey)ks.getKey(ALIAS,null);
        KeyGenerator gen=KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES,"AndroidKeyStore");
        gen.init(new KeyGenParameterSpec.Builder(ALIAS,KeyProperties.PURPOSE_ENCRYPT|KeyProperties.PURPOSE_DECRYPT)
           .setKeySize(256).setBlockModes(KeyProperties.BLOCK_MODE_GCM).setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).build());
        return gen.generateKey();
    }
    private static String protect(String id,String value)throws Exception {
        if(value.isEmpty())return "";
        Cipher c=Cipher.getInstance("AES/GCM/NoPadding");c.init(Cipher.ENCRYPT_MODE,keystore());
        c.updateAAD(id.getBytes(StandardCharsets.US_ASCII));
        byte[] encrypted=c.doFinal(value.getBytes(StandardCharsets.US_ASCII));
        ByteArrayOutputStream out=new ByteArrayOutputStream();
        out.write(c.getIV());out.write(encrypted);
        return Base64.encodeToString(out.toByteArray(),Base64.NO_WRAP);
    }
    private static String open(String id,String wrapped)throws Exception {
        if(wrapped.isEmpty())return "";
        byte[] all=Base64.decode(wrapped,Base64.NO_WRAP);
        Cipher c=Cipher.getInstance("AES/GCM/NoPadding");
        c.init(Cipher.DECRYPT_MODE,keystore(),new GCMParameterSpec(128,all,0,12));
        c.updateAAD(id.getBytes(StandardCharsets.US_ASCII));
        return new String(c.doFinal(all,12,all.length-12),StandardCharsets.US_ASCII);
    }
    // Route names are private metadata as well. A 1.3 address was plain text.
    // Migrate it on the first authenticated direct session, never on network input.
    private String storedAddress(String slot){
        String raw=prefs.getString(slot,"");
        if(raw.isEmpty())return "";
        try{
            String name=raw.startsWith("!")?open(slot,raw.substring(1)):raw;
            return validName(name)?name:"";
        }catch(Exception e){return "";}
    }
    private static String wrapAddress(String slot,String domain)throws IOException{
        if(domain.isEmpty())return "";
        try{return "!"+protect(slot,domain);}catch(Exception e){throw new IOException();}
    }
    boolean enabled(String id){return !id.isEmpty()&&prefs.getBoolean("remote."+id,false);}
    boolean available(String id){return enabled(id)&&!prefs.getString("access."+id,"").isEmpty()&&(!prefs.getString("remoteHost."+id,"").isEmpty()||!prefs.getString("route."+id,"").isEmpty());}
    synchronized void forget(String id){
        prefs.edit().remove("access."+id).remove("remote."+id).remove("remoteHost."+id).remove("route."+id).remove("issued."+id).remove("fixed."+id).apply();
        lookups.remove(id);
    }
    static String validateManual(String value)throws IOException {
        String s=value.trim().toLowerCase(Locale.ROOT);
        if(s.startsWith("https://"))s=s.substring(8);
        if(s.endsWith("/"))s=s.substring(0,s.length()-1);
        if(!validName(s))throw new IOException();
        return s;
    }
    synchronized void manual(String id,String value)throws IOException{
        if(!enabled(id))throw new IOException();
        prefs.edit().putString("remoteHost."+id,wrapAddress("remoteHost."+id,validateManual(value))).apply();
    }
    synchronized void configure(String id,JSONObject msg)throws Exception {
        if(!msg.optBoolean("enabled")){if(enabled(id))forget(id);return;}
        String required=msg.optString("internetKey");
        if(!validSecret(required))throw new IOException();
        String protectedKey=prefs.getString("access."+id,""),currentKey="";
        try{currentKey=open("access."+id,protectedKey);}catch(Exception ignored){}
        String domain=msg.optString("domain"),fixed=msg.optString("fixedHost"),locator=msg.optString("locator");
        if(!fixed.isEmpty()&&!validName(fixed)||!locator.isEmpty()&&!validKey(locator))throw new IOException();
        if(!fixed.isEmpty())domain=fixed;
        else if(!domain.isEmpty()&&!quick(domain))throw new IOException();
        String old=prefs.getString("route."+id,""),previous="";
        try{previous=open(id,old);}catch(Exception ignored){}
        String previousFixed=storedAddress("fixed."+id),previousHost=storedAddress("remoteHost."+id);
        boolean same=previous.equals(locator)&&fixed.equals(previousFixed);
        boolean migrate=(!previousHost.isEmpty()&&!prefs.getString("remoteHost."+id,"").startsWith("!"))||
            (!previousFixed.isEmpty()&&!prefs.getString("fixed."+id,"").startsWith("!"));
        if(enabled(id)&&!migrate&&currentKey.equals(required)&&same&&(domain.isEmpty()||domain.equals(previousHost)))return;
        SharedPreferences.Editor update=prefs.edit().putBoolean("remote."+id,true).putString("fixed."+id,wrapAddress("fixed."+id,fixed))
            .putString("route."+id,old.isEmpty()||!previous.equals(locator)?protect(id,locator):old);
        if(!same)update.remove("issued."+id);
        if(!domain.isEmpty()||!same||migrate)update.putString("remoteHost."+id,wrapAddress("remoteHost."+id,domain.isEmpty()&&same?previousHost:domain));
        if(!currentKey.equals(required))update.putString("access."+id,protect("access."+id,required));
        if(!update.commit())throw new IOException();
        lookups.remove(id);
    }
    private static boolean validSecret(String value){return value!=null&&value.matches("[a-zA-Z0-9+/]{43}=");}
    private JSONObject sign(String op,String id,String server,String phone,String nonce)throws Exception{
        if(!enabled(id)||!server.startsWith(id)||server.length()!=64||!validSecret(nonce))throw new IOException();
        String value=open("access."+id,prefs.getString("access."+id,""));
        if(!validSecret(value))throw new IOException();
        byte[] key=Base64.decode(value,Base64.NO_WRAP);
        try{
            Mac mac=Mac.getInstance("HmacSHA256");
            mac.init(new SecretKeySpec(key,"HmacSHA256"));
            byte[] input=("UmiLink/remote/2|"+server+"|"+phone+"|"+nonce).getBytes(StandardCharsets.US_ASCII);
            return Link.obj("op",op,"nonce",nonce,"proof",Base64.encodeToString(mac.doFinal(input),Base64.NO_WRAP));
        }finally{Arrays.fill(key,(byte)0);}
    }
    JSONObject prove(Link.Session s,String phone,String nonce)throws Exception{
        if(!"remote".equals(s.via))throw new IOException();
        return sign("remoteProof",s.id,s.pin,phone,nonce);
    }
    JSONObject receipt(Link.Session s,String phone)throws Exception{
        if("remote".equals(s.via))throw new IOException();
        byte[] nonce=new byte[32];new java.security.SecureRandom().nextBytes(nonce);
        return sign("routeSaved",s.id,s.pin,phone,Base64.encodeToString(nonce,Base64.NO_WRAP));
    }
    private String fetch(String topic,boolean automatic,Reconnect.Attempt attempt)throws Exception {
        budget.connection(automatic);
        HttpsURLConnection u=(HttpsURLConnection)new URL("https://ntfy.sh/umi-"+topic+"/json?poll=1&since=latest").openConnection();
        u.setConnectTimeout(6500);u.setReadTimeout(6500);u.setUseCaches(false);u.setInstanceFollowRedirects(false);
        u.setRequestProperty("User-Agent","UmiLink/1.4");
        try{
            if(attempt!=null)attempt.watch(u::disconnect);
            if(u.getResponseCode()!=200)throw new IOException();
            try(InputStream in=u.getInputStream();ByteArrayOutputStream o=new ByteArrayOutputStream()){
                byte[] buf=new byte[1024];int n;
                while((n=in.read(buf))!=-1){budget.transfer(n,true);if(o.size()+n>8192)throw new IOException();o.write(buf,0,n);}
                JSONObject response=new JSONObject(o.toString("UTF-8").trim());
                if(!("umi-"+topic).equals(response.optString("topic"))||!"message".equals(response.optString("event")))throw new IOException();
                return response.getString("message");
            }
        }finally{u.disconnect();}
    }
    static JSONObject decrypt(String key,String encoded,String server,String phone)throws Exception{
        byte[] encrypted=Base64.decode(encoded,Base64.NO_WRAP);
        if(encrypted.length<30||encrypted.length>1024)throw new IOException();
        byte[] secret=Base64.decode(key.substring(49),Base64.NO_WRAP);
        try{
            Cipher c=Cipher.getInstance("AES/GCM/NoPadding");
            c.init(Cipher.DECRYPT_MODE,new SecretKeySpec(secret,"AES"),new GCMParameterSpec(128,encrypted,0,12));
            c.updateAAD(("UmiLink/route/1|"+server+"|"+phone).getBytes(StandardCharsets.US_ASCII));
            JSONObject msg=new JSONObject(new String(c.doFinal(encrypted,12,encrypted.length-12),StandardCharsets.UTF_8));
            long now=System.currentTimeMillis(),issued=msg.getLong("issued"),expires=msg.getLong("expires");
            if(msg.getInt("v")!=1||expires<now||issued>now+300000||expires-issued!=21600000L||!quick(msg.getString("domain")))throw new IOException();
            return msg;
        }finally{Arrays.fill(secret,(byte)0);}
    }
    String resolve(String id,String server,String phone,boolean refresh,boolean automatic)throws Exception {
        return resolve(id,server,phone,refresh,automatic,null);
    }
    String resolve(String id,String server,String phone,boolean refresh,boolean automatic,Reconnect.Attempt attempt)throws Exception {
        String cached=storedAddress("remoteHost."+id);
        if(!available(id)||!server.startsWith(id)||server.length()!=64)throw new IOException();
        if(!prefs.getString("fixed."+id,"").isEmpty()||(!refresh&&!cached.isEmpty()))return validateManual(cached);
        String wrapped=prefs.getString("route."+id,"");
        if(wrapped.isEmpty())return validateManual(cached);
        synchronized(this){
            Long next=lookups.get(id);
            if(next!=null&&Link.now()<next)return validateManual(cached);
            lookups.put(id,Link.now()+10000);
        }
        try{
            String secret=open(id,wrapped);
            if(!validKey(secret))throw new IOException();
            JSONObject route=decrypt(secret,fetch(secret.substring(0,48),automatic,attempt),server,phone);
            synchronized(this){
                if(attempt!=null&&attempt.stopped()||!enabled(id)||!wrapped.equals(prefs.getString("route."+id,""))||route.getLong("issued")<prefs.getLong("issued."+id,0))throw new IOException();
                lookups.put(id,Link.now()+30000);
                prefs.edit().putString("remoteHost."+id,wrapAddress("remoteHost."+id,route.getString("domain"))).putLong("issued."+id,route.getLong("issued")).apply();
                return route.getString("domain");
            }
        }catch(Exception e){if(validName(cached))return cached;throw e;}
    }
}
