import {build} from 'esbuild'
import {readFileSync, writeFileSync, mkdirSync, copyFileSync, readdirSync, unlinkSync} from 'node:fs'
import './icon.mjs'
mkdirSync('www',{recursive:true})
for(const entry of readdirSync('www',{withFileTypes:true})){
 const name=entry.name
 if(!entry.isFile()||!/^(?:app\.(?:css|js)|index\.html|mark\.svg|notices\.txt|update-key\.txt|(?:be-vietnam-pro|jetbrains-mono)-(?:latin|vietnamese)-(?:400|500|600|700|wght)-normal\.woff2)$/.test(name))
  throw Error('Unexpected embedded asset in www: '+name)
 unlinkSync('www/'+name)
}
copyFileSync('art/update-public.txt','www/update-key.txt')
const bundle=await build({metafile:true,entryPoints:['ui/main.tsx'],outfile:'www/app.js',bundle:true,minify:true,charset:'utf8',
 target:['chrome104'],jsx:'automatic',define:{'process.env.NODE_ENV':'"production"'},legalComments:'none'})
const packages=new Set(['@fontsource/be-vietnam-pro','@fontsource-variable/jetbrains-mono'])
for(const path of Object.keys(bundle.metafile.inputs)){
 const item=path.split('node_modules/').at(-1)
 if(!item||item===path)continue
 const pkg=item.split('/').slice(0,item.startsWith('@')?2:1).join('/')
 if(pkg)packages.add(pkg)
}
let notices='Umi Link for Codex · Third-party interface components\n'
for(const pkg of [...packages].sort()){
 const root='node_modules/'+pkg+'/'
 const meta=JSON.parse(readFileSync(root+'package.json','utf8'))
 const license=readdirSync(root).find(f=>/^(LICENSE|LICENCE|COPYING|OFL)(\.(md|txt))?$/i.test(f))
 notices+='\n\n———— '+pkg+' '+meta.version+' · '+(meta.license||'See package')+' ————\n'
 if(license)notices+=readFileSync(root+license,'utf8').trim()+'\n'
 else if(pkg==='qrcode-generator')notices+=readFileSync('art/qr-license.txt','utf8').trim()+'\n'
 else {notices+='https://www.npmjs.com/package/'+pkg+'/v/'+meta.version+'\n';console.warn('No text file for '+pkg)}
}
notices+='\n\n———— Android network libraries ————\n'+readFileSync('android/NOTICES.txt','utf8')
writeFileSync('www/notices.txt',notices)
let css=''
for(const [dir,weights] of [['@fontsource/be-vietnam-pro',['400','500','600','700']],['@fontsource-variable/jetbrains-mono',['wght']]]){
 for(const weight of weights){
  let src=readFileSync('node_modules/'+dir+'/'+weight+'.css','utf8')
  for(const m of src.matchAll(/@font-face\s*{[^}]+}/g)){
   if(!/-vietnamese-|-latin-/.test(m[0])||m[0].includes('-latin-ext-'))continue
   const file=/files\/([^)'"]+\.woff2)/.exec(m[0])?.[1]
   if(!file)throw Error(dir)
   copyFileSync('node_modules/'+dir+'/files/'+file,'www/'+file)
   css+=m[0].replace(/src: [^;]+;/,'src:url("./'+file+'") format("woff2");')+'\n'
  }
 }
}
writeFileSync('www/app.css',css+readFileSync('www/app.css','utf8'))
copyFileSync('ui/index.html','www/index.html')
copyFileSync('art/mark.svg','www/mark.svg')
console.log('Built Umi Link · '+readdirSync('www').length+' assets')
