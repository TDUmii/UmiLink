package vn.umi.codexlink;

import android.content.*;
import android.graphics.*;
import android.media.ExifInterface;
import android.net.Uri;
import android.util.Base64;
import java.io.*;
import java.util.Locale;

final class Photo {
    static Intent chooser(){
        return new Intent(Intent.ACTION_OPEN_DOCUMENT).setType("image/*").addCategory(Intent.CATEGORY_OPENABLE)
            .putExtra(Intent.EXTRA_ALLOW_MULTIPLE,false).addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
    }
    static String load(ContentResolver resolver,Uri uri)throws IOException{
        if(uri==null||!"content".equals(uri.getScheme()))throw new IOException();
        String type=resolver.getType(uri);
        if(type==null||!type.toLowerCase(Locale.ROOT).matches("image/(jpeg|jpg|png|webp|heic|heif|avif|bmp)"))throw new IOException();
        BitmapFactory.Options opt=new BitmapFactory.Options();
        opt.inJustDecodeBounds=true;
        try(InputStream input=resolver.openInputStream(uri)){BitmapFactory.decodeStream(input,null,opt);}
        if(opt.outWidth<=0||opt.outHeight<=0||(long)opt.outWidth*opt.outHeight>220000000L)throw new IOException();
        int orientation=1;
        try(InputStream input=resolver.openInputStream(uri)){
            if(input!=null)orientation=new ExifInterface(input).getAttributeInt(ExifInterface.TAG_ORIENTATION,1);
        }catch(Exception ignored){}
        opt.inJustDecodeBounds=false;opt.inSampleSize=1;
        while(Math.max(opt.outWidth,opt.outHeight)/opt.inSampleSize>2950)opt.inSampleSize*=2;
        Bitmap image;
        try(InputStream input=resolver.openInputStream(uri)){image=BitmapFactory.decodeStream(input,null,opt);}
        if(image==null)throw new IOException();
        Matrix rotate=new Matrix();
        switch(orientation){
            case 2:rotate.setScale(-1,1);break;
            case 3:rotate.setRotate(180);break;
            case 4:rotate.setScale(1,-1);break;
            case 5:rotate.setRotate(90);rotate.postScale(-1,1);break;
            case 6:rotate.setRotate(90);break;
            case 7:rotate.setRotate(270);rotate.postScale(-1,1);break;
            case 8:rotate.setRotate(270);break;
        }
        try{
            for(int edge:new int[]{1680,1320,1080,860}){
                float scale=Math.min(1,edge/(float)Math.max(image.getWidth(),image.getHeight()));
                Matrix matrix=new Matrix(rotate);matrix.postScale(scale,scale);
                RectF rect=new RectF(0,0,image.getWidth(),image.getHeight());matrix.mapRect(rect);matrix.postTranslate(-rect.left,-rect.top);
                Bitmap frame=Bitmap.createBitmap(Math.max(1,Math.round(rect.width())),Math.max(1,Math.round(rect.height())),Bitmap.Config.ARGB_8888);
                Canvas canvas=new Canvas(frame);canvas.drawColor(Color.WHITE);canvas.drawBitmap(image,matrix,new Paint(Paint.FILTER_BITMAP_FLAG));
                ByteArrayOutputStream out=new ByteArrayOutputStream();
                try{
                    if(frame.compress(Bitmap.CompressFormat.JPEG,edge>1320?87:80,out)&&out.size()<=750000)
                        return "data:image/jpeg;base64,"+Base64.encodeToString(out.toByteArray(),Base64.NO_WRAP);
                }finally{frame.recycle();}
            }
            throw new IOException();
        }finally{image.recycle();}
    }
}
