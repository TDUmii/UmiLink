import {after,before,test} from 'node:test'
import assert from 'node:assert/strict'
import {fixture,openBrowser} from './surfaces.mjs'
let browser
before(async()=>{browser=await openBrowser()})
after(async()=>await browser?.close())
const button=(p,name)=>p.getByRole('button',{name,exact:true})
const token='media/01234567-0123-4567-8000-0123456789ab'
const packet=(p,body)=>p.evaluate(body=>{
  const last=window.qa.tasks.filter(t=>t.op==='mediaOpen').at(-1)
  window.qa.message({rid:last?.rid,...body})
},body)
const commands=p=>p.evaluate(()=>window.qa.tasks.filter(t=>t.op.startsWith('media')))
async function chat(t,width=393,height=788,mobile=true){
 const {page:p,faults}=await fixture(browser,width,height,mobile)
 t.after(async()=>{await p.close();assert.deepEqual(faults,[])})
 if(mobile){await button(p,'Mở thanh bên').click();await button(p,'Gần đây').click()}
 else await p.locator('.nav-item').filter({hasText:'Hội thoại'}).first().click()
 await p.locator('.lib-entry').filter({hasText:'Tổng hợp ý tưởng'}).first().click()
 await p.locator('.message.bot').waitFor()
 await p.evaluate(()=>{
  const qa=window.qa
  const first={name:'Mẫu ảnh sản phẩm (mùa thu).png',kind:'image',mime:'image/png',key:'a'.repeat(32),size:1270050}
  const film={name:'Bản dựng quảng cáo.mp4',kind:'video',mime:'video/mp4',key:'b'.repeat(32),size:199999999}
  const large={...film,name:'Video quá lớn.mp4',key:'c'.repeat(32),size:200000000,issue:'large'}
  const last=qa.tasks.filter(t=>t.op==='read').at(-1)
  const blocked={...first,key:'d'.repeat(32),name:'Umi Link private.png',issue:'scope',size:0}
  const rows=[{role:'assistant',id:'private',time:Date.now(),text:'Ảnh riêng',media:[blocked]},
   {role:'assistant',id:'output',time:Date.now(),source:'page3',text:'Đã xuất ảnh và video. ![Không nhúng](https://example.org/image.png)',media:[blocked,first,film,large]}]
  qa.message({kind:'history',rid:last.rid,project:last.project,thread:last.thread,rows,mark:'view',cursor:'',own:true,live:true})
 })
 await p.locator('.media-files').waitFor()
 return p
}
test('Chat metadata transfers no media before tap, even on scroll. Stale responses and a 200 MB clip are blocked',async t=>{
 const p=await chat(t,320,565)
 assert.equal(await p.locator('.messages img,.messages video').count(),0)
 assert.deepEqual(await commands(p),[])
 assert.equal(await p.locator('.media-file').count(),3)
 assert.equal(await p.locator('.media-files').count(),1)
 assert.equal(await p.getByText(/Umi Link private|Ngoài thư mục được chia sẻ/).count(),0)
 assert.ok(await p.locator('.media-file').last().isDisabled())
 await p.getByText(/Chỉ xem video dưới 200 MB/).waitFor()
 assert.ok(await p.locator('.media-files').evaluate(el=>el.scrollWidth<=el.clientWidth+1))
 await p.locator('.media-file').first().tap()
 const op=(await commands(p))[0]
 assert.equal(op.op,'mediaOpen');assert.equal(op.cursor,'page3');assert.equal(op.item,'output')
 assert.equal(op.key,'a'.repeat(32))
 assert.ok(!('path' in op)&&!('url' in op))
 await packet(p,{kind:'mediaProgress',received:635025,size:1270050})
 await p.getByText('Đang tải · 50%').waitFor()
 await button(p,'Dừng tải').click()
 await p.waitForFunction(()=>window.qa.tasks.some(t=>t.op==='mediaClose'))
 assert.deepEqual((await commands(p)).map(x=>x.op),['mediaOpen','mediaClose'])
 await packet(p,{kind:'mediaReady',url:token})
 assert.equal(await p.locator('img,video').filter({hasText:'Bản dựng'}).count(),0)
 assert.equal(await p.locator('.media-view').count(),0)
})
test('Blocked mobile data opens settings with separate toggles, never auto-retries, and asks to confirm the clip size',async t=>{
 const p=await chat(t,360,640)
 await p.locator('.media-file.movie').first().tap()
 await packet(p,{kind:'mediaError',code:'blocked',message:'Mạng di động đang tắt.'})
 await button(p,'Mở cài đặt').click()
 await packet(p,{kind:'mediaPolicy',videos:false,images:false})
 const photos=p.getByRole('switch',{name:'Ảnh qua dữ liệu di động'}),videos=p.getByRole('switch',{name:'Video qua dữ liệu di động'})
 assert.equal(await photos.getAttribute('aria-checked'),'false');assert.equal(await videos.getAttribute('aria-checked'),'false')
 await photos.click();await packet(p,{kind:'mediaPolicy',videos:false,images:true})
 assert.equal(await videos.getAttribute('aria-checked'),'false')
 await videos.click();await packet(p,{kind:'mediaPolicy',videos:true,images:true})
 await button(p,'Xong').click()
 assert.equal((await commands(p)).filter(v=>v.op==='mediaOpen').length,1)
 assert.deepEqual((await commands(p)).filter(v=>v.op==='mediaSetting').map(v=>v.target),['images','videos'])
 await p.getByText('Đã cho phép trong Cài đặt').waitFor()
 await button(p,'Xem dung lượng').click()
 await packet(p,{kind:'mediaError',code:'confirm',message:'Xác nhận cước dữ liệu.'})
 await button(p,'Tải 199,99 MB').click()
 assert.ok((await commands(p)).at(-1).confirmed)
 await packet(p,{kind:'mediaError',code:'changed',message:'Mạng đã thay đổi.'})
 await p.getByText('Mạng đã thay đổi.').waitFor()
 const n=(await commands(p)).length;await p.waitForTimeout(350);assert.equal((await commands(p)).length,n)
 await packet(p,{kind:'mediaCleared'});await p.locator('.media-view').waitFor({state:'hidden'})
})
for(const mobile of [true,false])test('One local image request supports zoom, pan, back and clearing on '+(mobile?'Android':'PC'),async t=>{
 const p=await chat(t,mobile?393:1130,792,mobile)
 const png=await p.evaluate(()=>{const c=document.createElement('canvas');c.width=520;c.height=820;const ctx=c.getContext('2d');ctx.fillStyle='#553abc';ctx.fillRect(0,0,520,820);return c.toDataURL().split(',')[1]})
 let reads=0
 await p.route('https://umi.invalid/media/**',r=>{reads++;return r.fulfill({body:Buffer.from(png,'base64'),contentType:'image/png',headers:{'Cache-Control':'no-store'}})})
 await p.locator('.media-file').first().click()
 await packet(p,{kind:'mediaReady',url:'https://example.org/not-allowed.png'})
 assert.equal(await p.locator('.media-stage').count(),0)
 await packet(p,{kind:'mediaReady',url:token})
 await p.waitForFunction(()=>document.querySelector('.media-stage img')?.naturalWidth===520)
 await button(p,'Phóng to ảnh').click()
 await p.getByText('150%',{exact:true}).waitFor()
 const box=await p.locator('.photo-stage').boundingBox()
 await p.mouse.move(box.x+box.width/2,box.y+box.height/2)
 await p.mouse.down();await p.mouse.move(box.x+box.width/2-38,box.y+box.height/2+40,{steps:4});await p.mouse.up()
 assert.ok(await p.locator('.photo-stage img').evaluate(i=>!i.style.transform.includes('translate(0px, 0px)')))
 await button(p,'Vừa khung').click()
 await p.getByText('100%',{exact:true}).waitFor()
 if(mobile)await packet(p,{kind:'back'});else await p.keyboard.press('Escape')
 await p.locator('.media-view').waitFor({state:'hidden'})
 assert.equal(reads,1);assert.equal((await commands(p)).at(-1).op,'mediaClose')
})
test('Video plays and seeks through only the ephemeral same-origin resource, then releases it',async t=>{
 const p=await chat(t,360,720)
 const encoded=await p.evaluate(async()=>{
   const c=document.createElement('canvas');c.width=260;c.height=160;const ctx=c.getContext('2d')
   const stream=c.captureStream(20),recorder=new MediaRecorder(stream,{mimeType:'video/webm;codecs=vp8'})
   const chunks=[]
   recorder.ondataavailable=e=>chunks.push(e.data)
   const done=new Promise(resolve=>recorder.onstop=resolve)
   recorder.start()
   for(let i=0;i<24;i++){ctx.fillStyle='rgb('+i*10+', 70, 126)';ctx.fillRect(0,0,260,160);await new Promise(r=>setTimeout(r,54))}
   recorder.stop();await done;stream.getTracks().forEach(tr=>tr.stop())
   return Array.from(new Uint8Array(await new Blob(chunks).arrayBuffer()))
 })
 const movie=Buffer.from(encoded);let hits=0
 await p.route('https://umi.invalid/media/**',r=>{
    hits++
    const range=r.request().headers().range
    const [a,b]=(range||'bytes=0-').slice(6).split('-')
    const start=Number(a),end=b?Math.min(movie.length-1,Number(b)):movie.length-1
    return r.fulfill({status:range?206:200,body:movie.subarray(start,end+1),contentType:'video/webm',
      headers:{'Cache-Control':'no-store','Accept-Ranges':'bytes',...(range?{'Content-Range':'bytes '+start+'-'+end+'/'+movie.length}:{})}})
 })
 await p.locator('.media-file.movie').first().tap()
 await packet(p,{kind:'mediaReady',url:token})
 await p.waitForFunction(()=>document.querySelector('.movie-stage video')?.videoWidth===260)
 await p.locator('video').evaluate(async v=>{v.muted=true;await v.play()})
 await p.waitForFunction(()=>document.querySelector('video').currentTime>0.45)
 await p.locator('video').evaluate(v=>{v.pause();v.currentTime=.16})
 await p.waitForFunction(()=>{const v=document.querySelector('video');return !v.seeking&&Math.abs(v.currentTime-.16)<.08})
 await button(p,'Xoay ngang').click()
 const rect=await p.locator('video').boundingBox()
 assert.ok(rect.width>260&&rect.height>360)
 assert.equal((await commands(p)).filter(v=>v.op==='mediaOpen').length,1)
 assert.ok(hits>0)
 await packet(p,{kind:'mediaCleared'});await p.locator('video').waitFor({state:'hidden'})
 assert.equal((await commands(p)).at(-1).op,'mediaClose')
})
