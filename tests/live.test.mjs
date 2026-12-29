import {after,before,test} from 'node:test'
import assert from 'node:assert/strict'
import {fixture,openBrowser} from './surfaces.mjs'

let browser
before(async()=>{browser=await openBrowser()})
after(async()=>await browser?.close())
const button=(p,name)=>p.getByRole('button',{name,exact:true})
const reads=p=>p.evaluate(()=>window.qa.tasks.filter(t=>t.op==='read'))
async function open(t,width=393){
 const {page:p,faults}=await fixture(browser,width,725)
 t.after(async()=>{await p.close();assert.deepEqual(faults,[])})
 await p.evaluate(()=>{
   const qa=window.qa
   qa.message({kind:'controls',desktopChat:true,power:false})
   const original=window.UmiAndroid.send
   qa.long={id:'item1',role:'assistant',text:Array.from({length:64},(_,i)=>'Mục số '+(i+1)+' của bản thử.').join('\n\n'),time:Date.now()}
   qa.current=()=>qa.tasks.filter(r=>r.op==='read').at(-1)
   qa.deliver=options=>{
     const r=qa.current()
     qa.message({kind:'history',project:r.project,thread:r.thread,rid:r.rid,live:true,own:false,append:false,queue:[],mark:'stamp-1',cursor:'',rows:[qa.long],...options})
   }
   window.UmiAndroid.send=raw=>{
     const x=JSON.parse(raw)
     if(x.op!=='read')return original(raw)
     qa.tasks.push(x)
     if(qa.tasks.filter(r=>r.op==='read').length===1)queueMicrotask(()=>qa.deliver({}))
   }
 })
 await button(p,'Mở thanh bên').click();await button(p,'Gần đây').click()
 await p.locator('.lib-entry').filter({hasText:'Kiểm tra bản cập nhật'}).click()
 await p.getByText('Mục số 64 của bản thử.',{exact:true}).waitFor()
 await p.waitForFunction(()=>{const n=document.querySelector('.messages');return n&&n.scrollHeight-n.scrollTop-n.clientHeight<10})
 return p
}
test('Live history waits quietly and reuses the visible page when a row arrives',async t=>{
 const p=await open(t)
 const first=(await reads(p))[0]
 assert.equal(first.watch,true)
 await p.waitForTimeout(1750)
 assert.equal((await reads(p)).length,1)
 await p.evaluate(()=>window.qa.message({kind:'historyChanged',watch:'some-other-phone'}))
 await p.waitForTimeout(160)
 assert.equal((await reads(p)).length,1)
 await p.evaluate(()=>{const q=window.qa;q.message({kind:'historyChanged',watch:q.current().rid})})
 await p.waitForFunction(()=>window.qa.tasks.filter(t=>t.op==='read').length===2)
 const refreshed=(await reads(p)).at(-1)
 assert.equal(refreshed.known,'stamp-1')
 assert.equal(refreshed.baseline,first.rid)
 await p.evaluate(()=>{const q=window.qa;q.deliver({mark:'stamp-2',reuse:{baseline:q.current().baseline,start:0,count:1},rows:[{id:'item2',role:'assistant',text:'Phần mới trên PC',time:Date.now()}]})})
 await p.getByText('Phần mới trên PC',{exact:true}).waitFor()
 assert.equal(await p.locator('article').count(),2)
 assert.equal(await p.getByText('Mục số 64 của bản thử.',{exact:true}).count(),1)
 await p.evaluate(first=>window.qa.message({kind:'historyChanged',watch:first}),first.rid)
 await p.waitForTimeout(150)
 assert.equal((await reads(p)).length,2)
})
test('Notice appears while reading without moving the page, then opens the new response',async t=>{
 const p=await open(t,320)
 const at=await p.locator('.messages').evaluate(e=>{e.scrollTop=290;return e.scrollTop})
 await button(p,'Cuộn xuống').waitFor()
 await p.evaluate(()=>{const q=window.qa;q.message({kind:'historyChanged',watch:q.current().rid})})
 const jump=button(p,'Xem cập nhật')
 await jump.waitFor()
 assert.equal(await p.locator('.messages').evaluate(e=>e.scrollTop),at)
 assert.equal((await reads(p)).length,1)
 assert.ok(await jump.evaluate(e=>e.offsetWidth>=e.scrollWidth-1&&e.getBoundingClientRect().right<=innerWidth))
 await jump.click()
 await p.waitForFunction(()=>window.qa.tasks.filter(t=>t.op==='read').length===2)
 await p.evaluate(()=>{const q=window.qa;q.deliver({mark:'stamp-2',reuse:{baseline:q.current().baseline,start:0,count:1},rows:[{id:'item2',role:'assistant',text:'Tiếp tục ở đây',time:Date.now()}]})})
 await p.getByText('Tiếp tục ở đây',{exact:true}).waitFor()
 await p.waitForFunction(()=>{const n=document.querySelector('.messages');return n.scrollHeight-n.scrollTop-n.clientHeight<10})
 assert.equal(await jump.count(),0)
})
test('A missed or invalid baseline triggers exactly one cold reload without mixing rows',async t=>{
 const p=await open(t)
 await p.evaluate(()=>{const q=window.qa;q.message({kind:'historyChanged',watch:q.current().rid})})
 await p.waitForFunction(()=>window.qa.tasks.filter(t=>t.op==='read').length===2)
 await p.evaluate(()=>window.qa.deliver({mark:'stamp-2',reuse:{baseline:'stale',start:0,count:1},rows:[{id:'bad',role:'assistant',text:'Sai hội thoại',time:0}]}))
 await p.waitForFunction(()=>window.qa.tasks.filter(t=>t.op==='read').length===3)
 const r=(await reads(p)).at(-1)
 assert.equal(r.known,'');assert.equal(r.baseline,'')
 await p.evaluate(()=>window.qa.deliver({mark:'stamp-3',rows:[{id:'valid',role:'assistant',text:'Đã tải đầy đủ',time:0}]}))
 await p.getByText('Đã tải đầy đủ',{exact:true}).waitFor()
 assert.equal(await p.getByText('Sai hội thoại').count(),0)
 assert.equal(await p.locator('article').count(),1)
})
test('Opening the drawer suspends the active watch and stale notifications stay ignored',async t=>{
 const p=await open(t)
 const initial=(await reads(p))[0].rid
 await button(p,'Mở thanh bên').click()
 await p.waitForFunction(id=>window.qa.tasks.some(t=>t.op==='unwatch'&&t.watch===id),initial)
 await p.evaluate(id=>window.qa.message({kind:'historyChanged',watch:id}),initial)
 await p.waitForTimeout(180)
 assert.equal((await reads(p)).length,1)
 assert.equal(await button(p,'Xem cập nhật').count(),0)
})
test('PC update points to its blocking request and never approves or interrupts it',async t=>{
 const {page:p,faults}=await fixture(browser,1040,710,false)
 t.after(async()=>{await p.close();assert.deepEqual(faults,[])})
 await button(p,'Cập nhật').click()
 await p.evaluate(()=>{
   const qa=window.qa
   qa.message({...qa.state,active:[{thread:'thread-2',project:'tools',turn:'sample',started:Date.now()}],
     pending:[{source:'link',type:'question',title:'Kiểm tra thiết bị',ticket:'sample-request',thread:'thread-2',project:'tools',
       reason:'',detail:'',canAccept:true,questions:[{id:'ask',text:'Bạn chọn bản nào?',header:'',options:['A','B'],descriptions:[]}]}]})
   qa.message({kind:'appUpdate',phase:'ready',current:'1.5.0',latest:'1.5.1',size:80000000})
 })
 await button(p,'Xem yêu cầu').waitFor()
 assert.equal(await button(p,'Cài và mở lại').count(),0)
 await button(p,'Xem yêu cầu').click()
 await p.getByRole('dialog',{name:'Trả lời Codex'}).getByText('Bạn chọn bản nào?',{exact:true}).waitFor()
 assert.equal(await p.evaluate(()=>window.qa.tasks.some(i=>i.op==='stop'||i.op==='decision'||i.action==='apply')),false)
})
test('The ready update reappears as soon as mirroring stops',async t=>{
 const {page:p,faults}=await fixture(browser,970,650,false)
 t.after(async()=>{await p.close();assert.deepEqual(faults,[])})
 await button(p,'Cập nhật').click()
 await p.evaluate(()=>{
   const qa=window.qa
   qa.message({...qa.pc,mirror:{...qa.pc.mirror,state:'running'}})
   qa.message({kind:'appUpdate',phase:'ready',current:'1.5.0',latest:'1.5.1',size:80000000})
 })
 await button(p,'Xem phiên chiếu').waitFor()
 assert.equal(await button(p,'Cài và mở lại').count(),0)
 await p.evaluate(()=>window.qa.message(window.qa.pc))
 await button(p,'Cài và mở lại').waitFor()
 assert.equal(await p.evaluate(()=>window.qa.tasks.some(i=>i.action==='apply')),false)
})
