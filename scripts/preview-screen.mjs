import {fixture,openBrowser} from '../tests/surfaces.mjs'
import {mkdirSync} from 'node:fs'
import {fileURLToPath} from 'node:url'
import path from 'node:path'

// Offline illustration. Render a toy desktop with a checklist instead of ever
// asking Windows, a paired device or a live Codex session for a screenshot.
export async function screenPreviews(browser,out){
 const demo=await browser.newPage({viewport:{width:960,height:540}})
 await demo.setContent('<style>'+[
   '*{box-sizing:border-box}body{margin:0;background:linear-gradient(134deg,#293d69,#717fc5 58%,#ddaca2);font:16px Segoe UI,sans-serif;color:#27284b}',
   'section{width:710px;margin:41px auto;border-radius:15px;background:white;overflow:hidden;box-shadow:0 25px 60px #17254466}',
   'header{display:flex;align-items:center;justify-content:space-between;background:#f3f4fa;padding:13px 21px;color:#505874;font-size:14px}',
   'article{display:flex;height:350px}aside{width:190px;padding:34px 16px;background:#f9f9fd;color:#777995}aside div{padding:13px 17px;margin-bottom:5px}',
   'aside div:first-child{background:#ece8ff;color:#544ab3;font-weight:600;border-radius:10px}main{flex:1;padding:32px 34px}',
   'h1{font-size:27px;margin:0 0 22px}label{display:flex;gap:15px;align-items:center;border-bottom:1px solid #edeef5;padding:15px 0}',
   'label i{border:2px solid #bfc5d8;width:21px;height:21px;border-radius:50%;display:flex;align-items:center;justify-content:center;color:white}',
   'label:first-of-type i{background:#468e80;border:0}label:first-of-type{text-decoration:line-through;color:#898e9c}',
   'footer{position:absolute;bottom:18px;left:50%;transform:translateX(-50%);background:#1d1f2c;color:white;padding:12px 11px 12px 17px;font-size:14px;border:1px solid #8b8aa8;border-radius:11px}',
   'footer i{color:#ff9e77;margin-right:8px}b{margin-left:15px;padding:6px 12px;background:#b02b43;color:white}'
 ].join('')+'</style><section><header><strong>Việc cần làm</strong><span>—　　 □　　 ×</span></header><article><aside><div>Hôm nay</div><div>Sắp tới</div><div>Đã hoàn thành</div></aside><main><h1>Buổi học sáng tạo</h1>'+
 ['Chuẩn bị tài liệu','Mở bài trình chiếu','Chạy thử trò chơi','Kiểm tra âm thanh'].map((s,i)=>'<label><i>'+(i?'':'✓')+'</i>'+s+'</label>').join('')+
 '</main></article></section><footer><i>●</i>Điện thoại mẫu · Đang điều khiển · 1<b>Dừng</b></footer>')
 const jpeg=(await demo.screenshot({type:'jpeg',quality:64})).toString('base64')
 await demo.close()
 const {page:p,faults}=await fixture(browser,393,844)
 const button=name=>p.getByRole('button',{name,exact:true})
 const snap=async name=>{await p.waitForTimeout(200);await p.screenshot({path:path.join(out,name+'.png'),animations:'disabled'})}
 const host='B'.repeat(24),scope='example-screen'
 await p.evaluate(({host,scope})=>{
  const q=window.qa
  q.phone={...q.phone,via:'wifi',selected:host,host:'Studio',stats:{via:'wifi',rtt:4.2,series:[3,4,5],testing:false}}
  q.message(q.phone)
  q.message({kind:'dataUsage',metered:false,paused:false})
  q.message({kind:'controls',host,monitor:{scope,screen:true,screenLocal:true,metrics:true,audio:true,screenshot:true}})
 },{host,scope})
 await button('Mở thanh bên').click();await button('Theo dõi PC').click()
 await button('Màn hình PC').click()
 await p.locator('.screen-choices button').last().click()
 await snap('android-screen')
 await button('Bắt đầu điều khiển').click()
 await p.evaluate(({host,scope})=>{
  const q=window.qa,rid=q.tasks.find(t=>t.op==='screenStart').rid
  q.screen={host,scope,rid,lease:'demo'}
  q.message({kind:'screenReady',...q.screen,control:true,count:1,index:0,width:1920,height:1080})
  q.message({kind:'phoneBattery',scope,level:73,charging:false})
 },{host,scope})
 await p.waitForFunction(()=>window.qa.tasks.some(t=>t.op==='screenPull'))
 await p.evaluate(jpeg=>window.qa.message({kind:'screenFrame',...window.qa.screen,width:960,height:540,number:1,
  token:'test',x:3840,y:4720,jpeg}),jpeg)
 await p.locator('.screen-pointer').waitFor()
 await snap('android-screen-portrait')
 await p.setViewportSize({width:874,height:393})
 await snap('android-screen-live')
 await p.setViewportSize({width:668,height:320})
 await snap('android-screen-compact')
 await button('Dừng').click()
 await p.close();if(faults.length)throw Error(faults.join('\n'))
}
if(fileURLToPath(import.meta.url)===path.resolve(process.argv[1])){
 const out='.local/previews'
 mkdirSync(out,{recursive:true})
 const browser=await openBrowser()
 try{await screenPreviews(browser,out)}finally{await browser.close()}
}
