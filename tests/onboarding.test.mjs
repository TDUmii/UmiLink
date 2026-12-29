import {after,before,test} from 'node:test'
import assert from 'node:assert/strict'
import jsQR from 'jsqr'
import {fixture,openBrowser} from './surfaces.mjs'

let browser
before(async()=>{browser=await openBrowser()})
after(async()=>await browser?.close())
const button=(p,name)=>p.getByRole('button',{name,exact:true})
const send=(p,value)=>p.evaluate(v=>window.qa.message(v),value)
const tasks=(p,op)=>p.evaluate(op=>window.qa.tasks.filter(t=>t.op===op),op)
const qr='UMILINK2|192.0.2.10|'+'A'.repeat(64)+'|1800000000000'
async function fixtureFor(t,w=393,h=800,mobile=true){
 const {page,faults}=await fixture(browser,w,h,mobile)
 t.after(async()=>{await page.close();assert.deepEqual(faults,[])})
 return page
}
async function offline(p){
 await p.evaluate(()=>{const q=window.qa;q.message({...q.phone,status:'scanning',selected:'',host:'',via:'',remoteAvailable:false,remoteEnabled:false})})
 await button(p,'Mã ghép và QR').waitFor()
}
async function offer(p){
 await offline(p)
 await button(p,'Mã ghép và QR').click()
 assert.equal((await tasks(p,'invitation')).length,1)
 await p.evaluate(qr=>{const q=window.qa;q.message({...q.phone,status:'scanning',selected:'',host:'',manual:true,invite:{code:'012345',qr,remaining:119500}})},qr)
 await p.locator('svg.invite-qr').waitFor()
 await p.waitForTimeout(310)
}
async function opened(p){
 await button(p,'Ghép thiết bị').click()
 await p.evaluate(()=>{const q=window.qa;q.message({...q.pc,network:{...q.pc.network,until:Date.now()+180000}})})
 await p.locator('.pair-input').waitFor()
 await p.waitForTimeout(280)
}
async function fits(p){
 const clipped=await p.evaluate(()=>[...document.querySelectorAll('.sheet,.sheet .row,.pair-form,.invite-qr,.release-status,.access-panel,.invite-expiry,.sheet .privacy-note,.phone-invite,.desktop-actions')].filter(e=>{
  const r=e.getBoundingClientRect()
  return r.width>0&&(r.left<-.5||r.right>innerWidth+1||e.scrollWidth>e.clientWidth+2)
 }).map(e=>e.getAttribute('class')))
 assert.deepEqual(clipped,[])
}
async function readRenderedCode(p,locator){
 const png=await locator.screenshot({animations:'disabled'})
 const pixels=await p.evaluate(async src=>{
  const image=new Image();image.src=src;await image.decode()
  const canvas=document.createElement('canvas')
  canvas.width=image.width;canvas.height=image.height
  const ctx=canvas.getContext('2d');ctx.drawImage(image,0,0)
  return {width:image.width,height:image.height,data:Array.from(ctx.getImageData(0,0,image.width,image.height).data)}
 },'data:image/png;base64,'+png.toString('base64'))
 return jsQR(new Uint8ClampedArray(pixels.data),pixels.width,pixels.height)?.data
}
for(const [w,h,paused] of [[850,590,true],[1216,810,false]]){
 test('PC offers a public APK QR without starting a pairing session at '+w,async t=>{
  const p=await fixtureFor(t,w,h,false)
  const apk='https://github.com/TDUmii/UmiLink/releases/latest/download/UmiLink.apk'
  if(paused){
   await button(p,'Cài đặt').click()
   await p.getByRole('switch',{name:'Giao diện sáng'}).click()
   await button(p,'Tổng quan').click()
  }
  await p.evaluate(paused=>{
   const q=window.qa
   q.message({...q.pc,paused,lan:!paused,paired:paused?[]:[{kid:'one',name:'Android',added:Date.now()}],
    network:{...q.pc.network,addresses:[],links:paused?[]:[{kid:'one',name:'Android',via:'usb',rtt:3,series:[]}]}})
  },paused)
  await button(p,'Tải app Android').click()
  const dialog=p.getByRole('dialog',{name:'Tải Umi Link cho Android'})
  const image=dialog.getByRole('img',{name:'Mã QR tải Umi Link cho Android'})
  assert.equal(await readRenderedCode(p,image),apk)
  await fits(p)
  assert.ok(await dialog.evaluate(e=>e.scrollHeight<=e.clientHeight+1))
  assert.ok(await p.locator('.page-header').evaluate(e=>e.scrollWidth<=e.clientWidth+1))
  await button(p,'Sao chép link').click()
  assert.deepEqual(await tasks(p,'copy'),[{op:'copy',text:apk}])
  await p.keyboard.press('Escape')
  await dialog.waitFor({state:'hidden'})
  assert.ok(await button(p,'Tải app Android').evaluate(e=>document.activeElement===e))
  await p.locator('.nav-item').filter({hasText:'Thiết bị'}).click()
  await button(p,'Tải app Android').click()
  assert.equal(await readRenderedCode(p,image),apk)
  for(const op of ['permit','setting','invitation','pairFind','pairCancel','usbAction'])assert.deepEqual(await tasks(p,op),[])
  if(paused){
   assert.equal(await button(p,'Bắt đầu ghép').count(),0)
   await button(p,'Đóng').click()
  }else{
   await button(p,'Bắt đầu ghép').click()
   await p.getByRole('dialog',{name:'Ghép thiết bị'}).waitFor()
   assert.deepEqual(await tasks(p,'permit'),[{op:'permit',value:true}])
   assert.equal(await image.count(),0)
  }
 })
}
for(const [w,h] of [[320,480],[360,780],[393,867],[430,840]]){
 test('Android pairing and optional capabilities at '+w,async t=>{
  const p=await fixtureFor(t,w,h)
  await offer(p)
  assert.equal(await p.locator('.six-digits').innerText(),'012 345')
  await fits(p)
  await button(p,'Tạo mã mới').click()
  assert.equal((await tasks(p,'invitation')).length,2)
  await p.evaluate(()=>{const q=window.qa;q.message({...q.phone,status:'pairing',confirmed:false,pcConfirmed:true,code:'0123A09D'})})
  await button(p,'Hai mã trùng nhau').waitFor()
  assert.equal((await tasks(p,'match')).length,0)
  await button(p,'Hai mã trùng nhau').click()
  assert.equal((await tasks(p,'match'))[0].code,'0123A09D')
  await offline(p)
  await p.locator('.mobile-nav').getByText('Cài đặt').click()
  await p.getByText('Quyền và kết nối nền',{exact:true}).click()
  await send(p,{kind:'deviceStatus',android:'15',xiaomi:false,battery:false,secure:true,touch:false,casting:false,root:'unknown',appLock:false})
  await p.getByText('Chat cơ bản').waitFor()
  await fits(p)
  assert.equal(await p.getByText('Tự khởi chạy Xiaomi').count(),0)
  assert.deepEqual((await tasks(p,'deviceTools')).map(x=>x.action),['status'])
  for(const op of ['background','replyAlerts','alertPermission','touchSettings','castAccept'])assert.equal((await tasks(p,op)).length,0)
  await send(p,{kind:'deviceStatus',android:'15',xiaomi:true,battery:true,secure:true,touch:true,casting:false,root:'unknown',appLock:false})
  await p.getByText('Tự khởi chạy Xiaomi').waitFor()
  await p.getByRole('switch',{name:'Giữ kết nối nền'}).click()
  assert.equal((await tasks(p,'background')).length,1)
  await p.locator('.advanced-info summary').click()
  await button(p,'Kiểm tra bằng root').click()
  assert.equal((await tasks(p,'deviceTools')).at(-1).action,'checkRoot')
  await fits(p)
  await button(p,'Đóng').click()
  await button(p,'Bộ nhớ tạm').click()
  assert.deepEqual(await tasks(p,'storage'),[{op:'storage',action:'status'}])
  const info={kind:'storage',limit:24*1024*1024,bytes:2621440,total:17*1024*1024}
  await send(p,info)
  await p.getByText('2,5 MB',{exact:true}).waitFor()
  await p.getByText('17 MB',{exact:true}).waitFor()
  await p.getByText('24 MB',{exact:true}).waitFor()
  await fits(p)
  await button(p,'Dọn bộ nhớ tạm').click()
  assert.ok(await button(p,'Dọn bộ nhớ tạm').isDisabled())
  assert.deepEqual((await tasks(p,'storage')).map(x=>x.action),['status','clean'])
  await send(p,{...info,manual:true,cleaned:info.bytes,bytes:0})
  await p.getByText('Đã giải phóng 2,5 MB',{exact:true}).waitFor()
  await p.getByText('0 B',{exact:true}).waitFor()
  await fits(p)
  await button(p,'Đo lại dung lượng').click()
  await send(p,{kind:'storage',error:'Chưa đo được bộ nhớ. Hãy thử lại.'})
  await button(p,'Đo lại').click()
  await send(p,{...info,bytes:32768,total:-1})
  await p.getByText('32 KB',{exact:true}).waitFor()
  assert.equal(await p.getByText('Tổng dung lượng ứng dụng').count(),0)
  await button(p,'Đóng').click()
  await p.getByText('Cập nhật ứng dụng',{exact:true}).click()
  await button(p,'Kiểm tra bản mới').click()
  assert.equal((await tasks(p,'update')).at(-1).action,'check')
  await send(p,{kind:'appUpdate',phase:'available',current:'1.4.1',latest:'1.4.2',size:2890000,auto:false})
  await button(p,'Tải APK đã ký').click()
  assert.equal((await tasks(p,'update')).at(-1).action,'download')
  await send(p,{kind:'appUpdate',phase:'saved',file:'UmiLink-1.4.2.apk',current:'1.4.1',latest:'1.4.2'})
  await button(p,'Mở Tải xuống').click()
  assert.equal((await tasks(p,'update')).at(-1).action,'downloads')
  assert.equal((await tasks(p,'update')).some(x=>x.action==='apply'),false)
  await fits(p)
 })
}
test('PC accepts six digits, closes the window, shows only a verified upgrade and requires a restart click',async t=>{
 const p=await fixtureFor(t,850,590,false)
 await opened(p)
 await fits(p)
 assert.deepEqual(await tasks(p,'permit'),[{op:'permit',value:true}])
 await p.locator('.pair-input').fill('01a2 34')
 assert.ok(await button(p,'Tìm điện thoại').isDisabled())
 await p.locator('.pair-input').fill('012 345')
 await button(p,'Tìm điện thoại').click()
 assert.equal((await tasks(p,'pairFind'))[0].code,'012345')
 await button(p,'Hủy').click()
 assert.equal((await tasks(p,'pairCancel')).length,1)
 await button(p,'Đóng').click()
 assert.equal((await tasks(p,'permit')).at(-1).value,false)
 await button(p,'Cập nhật').click()
 await button(p,'Kiểm tra bản mới').click()
 const details={kind:'appUpdate',current:'1.4.1',latest:'1.4.2',size:90000000}
 await send(p,{...details,phase:'error',message:'Đã chặn cập nhật.'})
 assert.equal(await button(p,'Cài và mở lại').count(),0)
 await send(p,{...details,phase:'available'})
 await button(p,'Tải bản cập nhật').click()
 await send(p,{...details,phase:'downloading',progress:46})
 await p.locator('progress').waitFor()
 assert.equal(await button(p,'Cài và mở lại').count(),0)
 await send(p,{...details,phase:'ready'})
 await fits(p)
 await button(p,'Cài và mở lại').click()
 assert.deepEqual((await tasks(p,'update')).map(x=>x.action),['watch','check','download','apply'])
})
test('PC photo reader decodes the phone QR locally and stops after dismissal',async t=>{
 const phone=await fixtureFor(t)
 await offer(phone)
 const png=await phone.locator('.invite-qr').screenshot()
 const p=await fixtureFor(t,1024,720,false)
 await opened(p);await button(p,'Quét QR').click()
 const file=p.locator('.scanner input[type=file]')
 await file.setInputFiles({name:'note.txt',mimeType:'text/plain',buffer:Buffer.from('ignore')})
 await p.getByText(/Chọn ảnh PNG/).waitFor()
 assert.deepEqual(await tasks(p,'pairFind'),[])
 await file.setInputFiles({name:'invite.png',mimeType:'image/png',buffer:png})
 await p.locator('.looking').waitFor()
 const sent=await tasks(p,'pairFind')
 assert.equal(sent.length,1);assert.equal(sent[0].qr,qr)
 assert.deepEqual(Object.keys(sent[0]).sort(),['op','qr','rid'])
 await button(p,'Đóng').click()
 assert.equal((await tasks(p,'pairCancel')).length,1)
})
test('A camera supplied by the test only opens on click, stops on hide, and handles denial',async t=>{
 const p=await fixtureFor(t,1024,740,false)
 await p.evaluate(()=>{
  const c=document.createElement('canvas');c.width=640;c.height=480
  const ctx=c.getContext('2d');ctx.fillStyle='#fff';ctx.fillRect(0,0,640,480)
  const inputs=window.visualInputs=[]
  const getUserMedia=async options=>{
   if(window.denyCamera)throw new DOMException('Not allowed','NotAllowedError')
   const stream=c.captureStream(20)
   inputs.push({options,stream})
   requestAnimationFrame(()=>ctx.fillRect(0,0,640,480))
   return stream
  }
  Object.defineProperty(navigator,'mediaDevices',{value:{getUserMedia,enumerateDevices:async()=>[]}})
 })
 await opened(p);await button(p,'Quét QR').click()
 assert.equal(await p.evaluate(()=>window.visualInputs.length),0)
 await button(p,'Bật camera').click()
 await button(p,'Tắt camera').waitFor()
 assert.equal(await p.evaluate(()=>window.visualInputs[0].options.audio),false)
 await send(p,{kind:'stopCamera'})
 await button(p,'Bật camera').waitFor()
 assert.equal(await p.evaluate(()=>window.visualInputs[0].stream.active),false)
 await p.evaluate(()=>{window.denyCamera=true})
 await button(p,'Bật camera').click()
 await p.getByText(/Không mở được camera/).waitFor()
 assert.equal((await tasks(p,'pairFind')).length,0)
 await fits(p)
})
