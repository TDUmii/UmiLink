package vn.umi.codexlink;

import android.app.Activity;
import android.app.KeyguardManager;
import android.content.Intent;
import android.hardware.biometrics.BiometricPrompt;
import android.os.Build;
import android.os.CancellationSignal;
import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;
import android.security.keystore.KeyPermanentlyInvalidatedException;
import android.util.Base64;
import java.nio.charset.StandardCharsets;
import java.security.*;
import java.security.spec.ECGenParameterSpec;
import org.json.JSONObject;

// The confirmation key is distinct from the TLS key. Each signature binds
// the exact device, PC, action and one-use challenge approved by Windows.
final class PowerAuth {
    static final int REQUEST=157;
    private static final String ALIAS="UmiLink.power.v1";
    private final MainActivity activity;
    private CancellationSignal prompt;
    private JSONObject queued;
    private Link link;
    private Link.Session session;
    private Signature signer;
    private long deadline;
    PowerAuth(MainActivity a){activity=a;}
    private static synchronized KeyStore store()throws Exception{
        KeyStore ks=KeyStore.getInstance("AndroidKeyStore");ks.load(null);
        if(!ks.containsAlias(ALIAS)){
            KeyGenParameterSpec.Builder spec=new KeyGenParameterSpec.Builder(ALIAS,KeyProperties.PURPOSE_SIGN|KeyProperties.PURPOSE_VERIFY)
                .setAlgorithmParameterSpec(new ECGenParameterSpec("secp256r1")).setDigests(KeyProperties.DIGEST_SHA256)
                .setUserAuthenticationRequired(true).setInvalidatedByBiometricEnrollment(false);
            if(Build.VERSION.SDK_INT>=30)spec.setUserAuthenticationParameters(0,KeyProperties.AUTH_BIOMETRIC_STRONG|KeyProperties.AUTH_DEVICE_CREDENTIAL);
            else spec.setUserAuthenticationValidityDurationSeconds(15);
            KeyPairGenerator generator=KeyPairGenerator.getInstance(KeyProperties.KEY_ALGORITHM_EC,"AndroidKeyStore");
            generator.initialize(spec.build());generator.generateKeyPair();
        }
        return ks;
    }
    static String key()throws Exception {
        return Base64.encodeToString(store().getCertificate(ALIAS).getPublicKey().getEncoded(),Base64.NO_WRAP);
    }
    static String title(String action){
        switch(action){
            case "lock":return "Khóa máy";
            case "sleep":return "Ngủ";
            case "yogaSleep":return "Cho Yoga Book ngủ";
            case "shutdown":return "Tắt máy";
            case "restart":return "Khởi động lại";
            default:return "";
        }
    }
    private static Signature newSigner()throws Exception{
        Signature sig=Signature.getInstance("SHA256withECDSA");
        KeyStore ks=store();
        try{sig.initSign((PrivateKey)ks.getKey(ALIAS,null));}
        catch(KeyPermanentlyInvalidatedException e){
            // Only the unusable local approval key is removed. The PC still
            // requires a fresh explicit grant before accepting a replacement.
            ks.deleteEntry(ALIAS);throw e;
        }
        return sig;
    }
    void request(Link l,Link.Session s,JSONObject p){
        String action=title(p.optString("action"));
        String detail="yogaSleep".equals(p.optString("action"))?
            "Lenovo YB1-X90F qua USB. PC vẫn hoạt động.":"Xác nhận điều khiển Windows";
        KeyguardManager km=activity.getSystemService(KeyguardManager.class);
        if(queued!=null||activity.isFinishing()||!activity.hasWindowFocus()||action.isEmpty()||!l.same(s)||
            !p.optString("token").matches("[a-f0-9]{24}")||km==null||!km.isDeviceSecure()||km.isDeviceLocked()){
            l.powerError(p.optString("rid"),"Mở khóa điện thoại rồi xác nhận trong Umi Link.");return;
        }
        queued=p;session=s;link=l;deadline=Link.now()+55000;
        try{
            if(Build.VERSION.SDK_INT>=30){
                signer=newSigner();
                final CancellationSignal signal=prompt=new CancellationSignal();
                BiometricPrompt dialog=new BiometricPrompt.Builder(activity).setTitle(action+" · "+l.hostName())
                    .setSubtitle(detail)
                    .setAllowedAuthenticators(android.hardware.biometrics.BiometricManager.Authenticators.BIOMETRIC_STRONG|
                        android.hardware.biometrics.BiometricManager.Authenticators.DEVICE_CREDENTIAL)
                    .setConfirmationRequired(true).build();
                dialog.authenticate(new BiometricPrompt.CryptoObject(signer),signal,activity.getMainExecutor(),
                    new BiometricPrompt.AuthenticationCallback(){
                    @Override public void onAuthenticationSucceeded(BiometricPrompt.AuthenticationResult r){
                        if(prompt==signal)finish(r.getCryptoObject()!=null&&r.getCryptoObject().getSignature()==signer);
                    }
                    @Override public void onAuthenticationError(int code,CharSequence message){if(prompt==signal)finish(false);}
                });
            }else{
                Intent verify=km.createConfirmDeviceCredentialIntent(action+" · "+l.hostName(),detail);
                if(verify==null){finish(false);return;}
                activity.startActivityForResult(verify,REQUEST);
            }
        }catch(KeyPermanentlyInvalidatedException e){resetFailure();}
        catch(Exception e){finish(false);}
    }
    private static final String CHANGED="Khóa Android đã thay đổi. Tắt rồi bật lại Nguồn PC trên Windows và kết nối qua USB hoặc Wi-Fi.";
    private void resetFailure(){
        if(queued==null)return;
        Link current=link;String rid=queued.optString("rid");
        queued=null;session=null;link=null;signer=null;prompt=null;
        current.powerError(rid,CHANGED);
    }
    void finish(boolean ok){
        if(queued==null)return;
        JSONObject q=queued;Link.Session s=session;Link l=link;Signature signature=signer;
        queued=null;session=null;link=null;signer=null;prompt=null;
        String rid=q.optString("rid");
        if(!ok||!l.same(s)||Link.now()>deadline){l.powerError(rid,"Đã hủy xác nhận.");return;}
        try{
            String action=q.getString("action"),token=q.getString("token");
            if(Build.VERSION.SDK_INT<30)signature=newSigner();
            signature.update(("UmiLink/power/1|"+s.pin+"|"+l.deviceId()+"|"+action+"|"+token).getBytes(StandardCharsets.US_ASCII));
            String proof=Base64.encodeToString(signature.sign(),Base64.NO_WRAP);
            l.confirmPower(s,Link.obj("op","powerConfirm","rid",rid,"action",action,"token",token,"signature",proof));
        }catch(KeyPermanentlyInvalidatedException e){l.powerError(rid,CHANGED);}
        catch(Exception e){l.powerError(rid,"Không ký được yêu cầu. Hãy kiểm tra khóa màn hình.");}
    }
    void cancel(){
        CancellationSignal signal=prompt;
        if(signal!=null)signal.cancel();
        finish(false);
    }
}
