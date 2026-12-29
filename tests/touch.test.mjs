import {after,before,test} from 'node:test'
import assert from 'node:assert/strict'
import {fixture,openBrowser} from './surfaces.mjs'

let browser
before(async()=>{browser=await openBrowser()})
after(async()=>await browser?.close())
const button=(p,name)=>p.getByRole('button',{name,exact:true})
async function swipe(p,x,y,dx,dy){
 const c=await p.context().newCDPSession(p)
 try{
  for(let n=0;n<=12;n++){
   await c.send('Input.dispatchTouchEvent',{type:n?'touchMove':'touchStart',touchPoints:[{x:Math.round(x+dx*n/12),y:Math.round(y+dy*n/12)}]})
   await p.waitForTimeout(19)
  }
  await c.send('Input.dispatchTouchEvent',{type:'touchEnd',touchPoints:[]})
  await p.waitForTimeout(370)
 }finally{await c.detach()}
}
test('A finger over a wide Markdown table or long code block still scrolls the conversation vertically',async t=>{
 const {page:p,faults}=await fixture(browser,393,760);t.after(()=>p.close())
 await button(p,'Mở thanh bên').click();await button(p,'Gần đây').click()
 await p.locator('.lib-entry').filter({hasText:'Tổng hợp ý tưởng'}).click()
 await p.waitForSelector('article')
 await p.evaluate(()=>{
  const req=window.qa.tasks.filter(x=>x.op==='read').at(-1)
  const row='| Bài học | Lịch dự kiến | Trạng thái | Số lượng học viên | Ghi chú công việc | Người phụ trách |'
  const table=[row,'| --- | --- | --- | --- | --- | --- |',...Array(34).fill(row)].join('\n')
  const block=['```ts', ...Array(38).fill('const example = "Mỗi ngày thử một ý tưởng mới. Dòng mã dài để kiểm tra thao tác ngang và dọc"'),'```'].join('\n')
  window.qa.message({kind:'history',project:req.project,thread:req.thread,rid:req.rid,rows:[{id:'code',role:'assistant',text:block+'\n\n'+table,time:Date.now()}],own:true,cut:false,cursor:'',mark:'long'})
 })
 await p.locator('.table-scroll').waitFor()
 await p.waitForFunction(()=>document.elementFromPoint(204,220)?.closest('.table-scroll')!=null)
 const y=()=>p.locator('.messages').evaluate(e=>e.scrollTop)
 const start=await y();assert.ok(start>400)
 await swipe(p,204,220,0,205)
 const first=await y()
 assert.ok(start-first>85,'table must not trap a vertical drag: '+[start,first])
 await swipe(p,303,298,-193,0)
 assert.ok(await p.locator('.table-scroll').evaluate(e=>e.scrollLeft>55),'horizontal cells stay reachable')
 assert.equal(await p.locator('.phone-chat.drawer-open').count(),0)
 await p.locator('.messages').evaluate(e=>e.scrollTop=0)
 await swipe(p,244,393,-2,-181)
 assert.ok(await y()>85,'code block must let a vertical swipe through')
 await swipe(p,295,311,-168,1)
 assert.ok(await p.locator('.code-block pre').evaluate(e=>e.scrollLeft>38),'wide code must pan horizontally')
 assert.deepEqual(faults,[])
})
test('Full-height phone sheets keep the heading reachable and expose the last option with real touch input',async t=>{
 const {page:p,faults}=await fixture(browser,360,580);t.after(()=>p.close())
 await p.evaluate(()=>{const s=window.qa.state;window.qa.message({...s,models:[...s.models,...Array.from({length:38},(_,i)=>({...s.models[0],id:'custom-model-'+i,default:false}))]})})
 await button(p,'Chọn mô hình Codex').click()
 const dialog=p.getByRole('dialog',{name:'Mô hình Codex'})
 await dialog.waitFor()
 const last=dialog.locator('.pick-row').last()
 const top=(await last.boundingBox()).y
 await swipe(p,175,452,0,-250)
 assert.ok(top-(await last.boundingBox()).y>96)
 for(let i=0;i<10&&(await last.boundingBox()).y>520;i++)await swipe(p,167,454,2,-294)
 assert.ok((await last.boundingBox()).y<548,'last option is reachable')
 const h=await dialog.locator('.sheet-head').boundingBox()
 assert.ok(h.y>=0&&h.y+h.height<580,'header remains visible')
 await button(p,'Đóng').click()
 assert.deepEqual(faults,[])
})
