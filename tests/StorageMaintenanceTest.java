package vn.umi.codexlink;

import java.io.*;
import java.nio.file.*;

/** Runs the same policy as Android against a disposable private directory. */
public final class StorageMaintenanceTest {
    private static void require(boolean condition,String message){
        if(!condition)throw new AssertionError(message);
    }
    private static boolean eligible(String name,String owner,String path,String mime,int pending,long id,long keep){
        return StorageMaintenance.obsolete("example.app",owner,path,mime,name,pending,id,keep,10402);
    }
    private static File sample(File folder,String name,long bytes)throws IOException{
        File file=new File(folder,name);
        try(RandomAccessFile output=new RandomAccessFile(file,"rw")){output.setLength(bytes);}
        return file;
    }
    public static void main(String[] args)throws Exception{
        File sandbox=new File(args[0]);
        File cache=new File(sandbox,"cache"),web=new File(cache,"WebView"),images=new File(cache,"images");
        require(web.mkdirs()&&images.mkdir(),"sandbox");
        File data=sample(sandbox,"prefs",70),vm=sample(sandbox,"system-code-cache",81);
        File saved=sample(web,"live-web-cache",100);
        File old=sample(cache,"verified-release.apk",51);
        File stale=sample(cache,"umi-release-aborted.apk",62);
        File small=sample(images,"temporary",14);
        File live=StorageMaintenance.reserve(cache);
        try(RandomAccessFile file=new RandomAccessFile(live,"rw")){file.setLength(5000);}
        StorageMaintenance.sweep(cache,false);
        require(!old.exists()&&!stale.exists(),"abandoned partial updates cleaned");
        require(live.length()==5000&&small.length()==14,"active download and small cache retained");
        File large=sample(images,"extra",StorageMaintenance.SOFT_LIMIT-114);
        require(StorageMaintenance.inspect(cache).bytes==StorageMaintenance.SOFT_LIMIT,"cache size excludes active update");
        StorageMaintenance.sweep(cache,false);
        require(large.exists(),"at threshold");
        sample(images,"extra",large.length()+1);
        boolean linked=false;
        try{Files.createSymbolicLink(new File(images,"link").toPath(),sandbox.toPath());linked=true;}
        catch(UnsupportedOperationException|IOException|SecurityException ignored){}
        StorageMaintenance.sweep(cache,false);
        require(!large.exists()&&!small.exists(),"above threshold");
        require(live.length()==5000&&saved.length()==100,"live updater and WebView handled separately");
        require(StorageMaintenance.inspect(cache).bytes==100,"post-sweep count");
        File manual=sample(cache,"temporary",77);
        StorageMaintenance.sweep(cache,true);
        require(!manual.exists()&&StorageMaintenance.inspect(cache).bytes==100,"manual cleanup");
        require(data.length()==70&&vm.length()==81,"unrelated and managed files preserved");
        StorageMaintenance.discard(live);
        require(!live.exists(),"download released");
        String owner="example.app",path="Download/",mime="application/vnd.android.package-archive",oldApk="UmiLink-1.4.0.apk";
        require(eligible(oldApk,owner,path,mime,0,10,-1),"previously installed");
        require(eligible("UmiLink-1.4.2 (1).apk",owner,path,mime,0,10,11),"old duplicate");
        require(!eligible("UmiLink-1.4.2.apk",owner,path,mime,0,10,-1),"installed version");
        require(!eligible(oldApk,owner,path,mime,0,10,10),"just published");
        for(String who:new String[]{"other.app",null,""})
            require(!eligible(oldApk,who,path,mime,0,10,-1),"owner");
        require(!eligible(oldApk,owner,"Download/other/",mime,0,10,-1),"folder");
        require(!eligible(oldApk,owner,path,"application/zip",0,10,-1),"type");
        require(!eligible(oldApk,owner,path,mime,1,10,-1),"pending");
        for(String other:new String[]{"UmiLink-1.4.3.apk","UmiLink-1.40.0.apk","UmiLink-0.4.0.apk","UmiLink-personal.apk",
             "UmiLink-1.4.0.apk.bak","UmiLink-1.4.0-old.apk","UmiLink.apk","UmiLink-1.04.1.apk",null})
            require(!eligible(other,owner,path,mime,0,10,11),"unrelated, malformed or newer");
        System.out.println("Storage checks passed, symbolic link exercised: "+linked);
    }
}
