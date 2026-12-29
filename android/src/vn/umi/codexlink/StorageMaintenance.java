package vn.umi.codexlink;

import java.io.File;
import java.io.IOException;
import java.nio.file.*;
import java.nio.file.attribute.BasicFileAttributes;
import java.util.*;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

/** Only visit the private, rebuildable cache. No user files, code cache or WebView profile. */
final class StorageMaintenance {
    static final long SOFT_LIMIT=24L*1024*1024;
    static final long SWEEP_INTERVAL=6L*60*60*1000;
    private static final Set<Path> live=new HashSet<>();
    private static final Pattern APK=Pattern.compile(
        "UmiLink-([1-9][0-9]{0,2})\\.(0|[1-9][0-9]?)\\.(0|[1-9][0-9]?)(?: ?\\([1-9][0-9]{0,4}\\))?\\.apk");
    private StorageMaintenance(){}

    // Reserve the path before opening it. A recreated Activity must not erase a live download.
    static synchronized File reserve(File root)throws IOException{
        File file=File.createTempFile("umi-release-", ".apk",root);
        live.add(file.toPath());
        return file;
    }
    static synchronized void discard(File file){
        if(file!=null&&live.remove(file.toPath()))file.delete();
    }
    static boolean obsolete(String app,String owner,String directory,String mime,String name,
                            int pending,long id,long keep,long current){
        if(app==null||!app.equals(owner)||!"Download/".equals(directory)||pending!=0||id<=0||id==keep||
           !"application/vnd.android.package-archive".equals(mime)||name==null)return false;
        Matcher m=APK.matcher(name);
        if(!m.matches())return false;
        long code=Long.parseLong(m.group(1))*10000+Long.parseLong(m.group(2))*100+Long.parseLong(m.group(3));
        // An installed update makes older packages redundant. Deduplicate the same
        // version only when we have just committed its verified replacement.
        return code<current||(keep>0&&code==current);
    }

    static final class Snapshot {
        long bytes;
        boolean incomplete;
    }
    static synchronized Snapshot inspect(File root)throws IOException{
        return walk(root,false,false);
    }
    static synchronized Snapshot sweep(File root,boolean manual)throws IOException{
        Snapshot before=inspect(root);
        boolean trim=manual||before.bytes>SOFT_LIMIT;
        before.incomplete|=walk(root,trim,true).incomplete;
        return before;
    }
    private static Snapshot walk(File directory,boolean trim,boolean clean)throws IOException{
        Path root=directory.toPath();
        if(!Files.isDirectory(root,LinkOption.NOFOLLOW_LINKS))throw new IOException("Private cache unavailable");
        Snapshot total=new Snapshot();
        // walkFileTree does not follow links by default. Never recurse through a link
        // or mutate a live WebView backing directory. Use WebView.clearCache instead.
        Files.walkFileTree(root,EnumSet.noneOf(FileVisitOption.class),32,new SimpleFileVisitor<Path>(){
            @Override public FileVisitResult visitFileFailed(Path path,IOException e){
                if(!(e instanceof NoSuchFileException))total.incomplete=true;
                return FileVisitResult.CONTINUE;
            }
            @Override public FileVisitResult visitFile(Path path,BasicFileAttributes a){
                if(a.isDirectory())total.incomplete=true;
                if(!a.isRegularFile()||live.contains(path))return FileVisitResult.CONTINUE;
                Path rel=root.relativize(path);
                String first=rel.getName(0).toString();
                boolean web=first.toLowerCase(Locale.ROOT).startsWith("webview");
                boolean stale=rel.getNameCount()==1&&(first.equals("verified-release.apk")||
                    (first.startsWith("umi-release-")&&first.endsWith(".apk")));
                total.bytes+=a.size();
                if(web)return FileVisitResult.CONTINUE;
                if(clean&&(stale||trim)){
                    try{Files.deleteIfExists(path);}catch(IOException|SecurityException e){total.incomplete=true;}
                }
                return FileVisitResult.CONTINUE;
            }
        });
        return total;
    }
}
