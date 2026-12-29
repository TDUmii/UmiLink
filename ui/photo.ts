// Desktop path. Android transcodes in the Activity so the WebView never gets
// permission to read content:// URIs. Both produce a fresh JPEG without EXIF.
export async function resizePhoto(file:File){
 if(!file.type.match(/^image\/(jpeg|jpg|png|webp|bmp|avif)$/i)||file.size>32*1024*1024)throw Error('Chọn ảnh JPG, PNG hoặc WebP nhỏ hơn 32 MB.')
 const image=await createImageBitmap(file,{imageOrientation:'from-image'})
 try{
   if(image.width*image.height>80000000)throw Error('Kích thước ảnh quá lớn.')
   for(const max of [1680,1320,1080,860]){
     const ratio=Math.min(1,max/Math.max(image.width,image.height))
     const canvas=document.createElement('canvas')
     canvas.width=Math.max(1,Math.round(image.width*ratio));canvas.height=Math.max(1,Math.round(image.height*ratio))
     const ctx=canvas.getContext('2d',{alpha:false})!
     ctx.fillStyle='#ffffff';ctx.fillRect(0,0,canvas.width,canvas.height)
     ctx.imageSmoothingQuality='high'
     ctx.drawImage(image,0,0,canvas.width,canvas.height)
     const url=canvas.toDataURL('image/jpeg',max>1320?.87:.8)
     if(url.length<=1000023&&url.startsWith('data:image/jpeg;base64,'))return url
   }
   throw Error('Ảnh quá lớn. Hãy chọn ảnh khác.')
 }finally{image.close()}
}
