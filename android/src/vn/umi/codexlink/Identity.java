package vn.umi.codexlink;

import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;
import java.net.Socket;
import java.nio.charset.StandardCharsets;
import java.security.*;
import java.security.cert.X509Certificate;
import java.security.spec.ECGenParameterSpec;
import java.util.Date;
import javax.net.ssl.*;
import javax.security.auth.x500.X500Principal;

final class Identity {
    private static final String ALIAS="UmiLink.TLS.v1";
    private final SSLContext context;
    private final X509ExtendedKeyManager keys;
    final String kid;
    Identity() throws Exception {
        KeyStore store=KeyStore.getInstance("AndroidKeyStore");store.load(null);
        if(!store.containsAlias(ALIAS)) {
            KeyPairGenerator generator=KeyPairGenerator.getInstance(KeyProperties.KEY_ALGORITHM_EC,"AndroidKeyStore");
            generator.initialize(new KeyGenParameterSpec.Builder(ALIAS,KeyProperties.PURPOSE_SIGN|KeyProperties.PURPOSE_VERIFY)
                .setAlgorithmParameterSpec(new ECGenParameterSpec("secp256r1"))
                .setCertificateSubject(new X500Principal("CN=Umi Link Android"))
                .setCertificateNotBefore(new Date(System.currentTimeMillis()-86400000L))
                .setCertificateNotAfter(new Date(System.currentTimeMillis()+315360000000L))
                // Conscrypt signs a digest that TLS has already computed.
                .setDigests(KeyProperties.DIGEST_NONE,KeyProperties.DIGEST_SHA256,KeyProperties.DIGEST_SHA384,KeyProperties.DIGEST_SHA512).build());
            generator.generateKeyPair();
        }
        final PrivateKey key=(PrivateKey)store.getKey(ALIAS,null);
        final X509Certificate cert=(X509Certificate)store.getCertificate(ALIAS);
        kid=hash(cert.getEncoded());
        keys=new X509ExtendedKeyManager(){
            public String chooseClientAlias(String[] t,Principal[] i,Socket s){return ALIAS;}
            public String chooseEngineClientAlias(String[] t,Principal[] i,SSLEngine e){return ALIAS;}
            public String chooseServerAlias(String t,Principal[] i,Socket s){return null;}
            public String[] getClientAliases(String t,Principal[] i){return new String[]{ALIAS};}
            public String[] getServerAliases(String t,Principal[] i){return null;}
            public X509Certificate[] getCertificateChain(String a){return ALIAS.equals(a)?new X509Certificate[]{cert}:null;}
            public PrivateKey getPrivateKey(String a){return ALIAS.equals(a)?key:null;}
        };
        context=makeContext("");
    }
    private SSLContext makeContext(String expected)throws Exception {
        // A remote server is pinned before it can request use of the client key.
        X509TrustManager local=new X509TrustManager(){
            public void checkClientTrusted(X509Certificate[] c,String a)throws java.security.cert.CertificateException{throw new java.security.cert.CertificateException();}
            public void checkServerTrusted(X509Certificate[] c,String a)throws java.security.cert.CertificateException {
                if(c==null||c.length==0)throw new java.security.cert.CertificateException();
                c[0].checkValidity();
                if(!expected.isEmpty()){
                    try{if(!expected.equals(hash(c[0].getEncoded())))throw new java.security.cert.CertificateException("Wrong PC");}
                    catch(Exception e){throw new java.security.cert.CertificateException(e);}
                }
                try {c[0].verify(c[0].getPublicKey());}catch(Exception e){throw new java.security.cert.CertificateException(e);}
            }
            public X509Certificate[] getAcceptedIssuers(){return new X509Certificate[0];}
        };
        SSLContext ctx=SSLContext.getInstance("TLS");ctx.init(new KeyManager[]{keys},new TrustManager[]{local},new SecureRandom());
        return ctx;
    }
    SSLSocket wrap(Socket socket,String expected) throws Exception {
        socket.setTcpNoDelay(true);socket.setKeepAlive(true);socket.setSoTimeout(6500);
        SSLSocket tls=(SSLSocket)(expected.isEmpty()?context:makeContext(expected)).getSocketFactory().createSocket(socket,socket.getInetAddress().getHostAddress(),socket.getPort(),true);
        tls.setUseClientMode(true);
        tls.setEnabledProtocols(android.os.Build.VERSION.SDK_INT>=29?new String[]{"TLSv1.3","TLSv1.2"}:new String[]{"TLSv1.2"});
        tls.startHandshake();return tls;
    }
    String code(String fingerprint)throws Exception{
        return hash(("UmiLink/1|"+fingerprint+"|"+kid).getBytes(StandardCharsets.US_ASCII)).substring(0,8);
    }
    static String hash(byte[] value)throws Exception{
        byte[] bytes=MessageDigest.getInstance("SHA-256").digest(value);
        StringBuilder sb=new StringBuilder();final String hex="0123456789ABCDEF";
        for(byte b:bytes)sb.append(hex.charAt((b&255)>>>4)).append(hex.charAt(b&15));
        return sb.toString();
    }
}
