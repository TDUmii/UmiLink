import {Resvg} from '@resvg/resvg-js'
import {readFileSync,writeFileSync,mkdirSync} from 'node:fs'
const svg=readFileSync('art/mark.svg','utf8')
const sizes=[16,24,32,48,64,128,256]
let pos=6+sizes.length*16
const head=Buffer.alloc(pos)
head.writeUInt16LE(1,2);head.writeUInt16LE(sizes.length,4)
const all=[head]
for(const [i,width] of sizes.entries()){
 const png=new Resvg(svg,{fitTo:{mode:'width',value:width}}).render().asPng()
 const p=6+i*16
 head[p]=head[p+1]=width%256
 head.writeUInt16LE(1,p+4);head.writeUInt16LE(32,p+6);head.writeUInt32LE(png.length,p+8);head.writeUInt32LE(pos,p+12)
 pos+=png.length;all.push(png)
}
writeFileSync('art/umi.ico',Buffer.concat(all))
mkdirSync('android/res/drawable-nodpi',{recursive:true})
writeFileSync('android/res/drawable-nodpi/umi.png',new Resvg(svg,{fitTo:{mode:'width',value:384}}).render().asPng())
const foreground=svg.replace(/<rect id="tile"[^>]+\/>/,'').replace('viewBox="0 0 128 128"','viewBox="-16 -16 160 160"')
const mono=foreground.replace(/fill="url\(#[^)]+\)"/g,'fill="white"')
for(const [file,image] of [['umi_foreground',foreground],['umi_monochrome',mono]]){
 writeFileSync('android/res/drawable-nodpi/'+file+'.png',new Resvg(image,{fitTo:{mode:'width',value:432}}).render().asPng())
}
