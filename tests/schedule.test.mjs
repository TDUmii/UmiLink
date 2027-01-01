import {test,before,after} from 'node:test'
import assert from 'node:assert/strict'
import {openBrowser,fixture} from './surfaces.mjs'

let browser
before(async()=>{browser=await openBrowser()})
after(async()=>await browser?.close())
const button=(p,name)=>p.getByRole('button',{name,exact:true})
const body=p=>p.getByRole('textbox',{name:'Tin nhắn cho Codex'})
async function linked(t,width=393,height=780){
 const {page:p,faults}=await fixture(browser,width,height)
 t.after(async()=>{await p.close();assert.deepEqual(faults,[])})
 await p.evaluate(()=>{
  const qa=window.qa
  qa.message({kind:'controls',desktopChat:true,power:false,registered:false})
  qa.jobs=[]
  const send=window.UmiAndroid.send
  window.UmiAndroid.send=raw=>{
    const x=JSON.parse(raw)
    if(x.op!=='schedule')return send(raw)
    qa.tasks.push(x)
    let saved=''
    if(x.action==='save'){
      saved=x.job||x.rid
      qa.jobs=qa.jobs.filter(j=>j.id!==saved)
      qa.jobs.push({id:saved,project:x.project,thread:x.thread,revision:crypto.randomUUID(),title:'Kiểm tra bản cập nhật',preview:x.text.slice(0,120),text:x.text,state:'waiting',due:x.due})
    }
    if(x.action==='cancel'){qa.jobs=qa.jobs.filter(j=>j.id!==x.job);saved=x.job}
    if(x.action==='detail'){
      const j=qa.jobs.find(j=>j.id===x.job)
      return queueMicrotask(()=>qa.message({kind:'scheduledDetail',...j,rid:x.rid}))
    }
    queueMicrotask(()=>qa.message({kind:'scheduled',rows:qa.jobs,saved,rid:x.rid,now:Date.now()}))
  }
 })
 await button(p,'Mở thanh bên').click();await button(p,'Gần đây').click()
 await p.locator('.lib-entry').filter({hasText:'Kiểm tra bản cập nhật'}).click()
 await p.locator('.message.bot').waitFor()
 await button(p,'Hẹn gửi').waitFor()
 return p
}
test('Shared composer sends once into the original PC thread without a fork or takeover',async t=>{
 const p=await linked(t)
 await body(p).fill('Tiếp tục ngay ở đây')
 await button(p,'Gửi tin nhắn').dblclick({delay:45,timeout:3500}).catch(()=>{})
 await p.waitForFunction(()=>window.qa.tasks.some(t=>t.op==='send'))
 const tx=await p.evaluate(()=>window.qa.tasks.filter(t=>['send','steer'].includes(t.op)))
 assert.equal(tx.length,1)
 const item=tx[0]
 assert.equal(item.desktop,true);assert.equal(item.thread,'thread-2');assert.equal(item.project,'tools')
 assert.ok(!('fork' in item)&&!('resumeConfirmed' in item));assert.equal(await p.getByRole('dialog').count(),0)
 await p.evaluate(x=>{
  window.qa.message({kind:'opening',rid:x.rid,desktop:true,project:x.project,thread:x.thread,fresh:false})
  window.qa.message({kind:'accepted',rid:x.rid,desktop:true,queued:true,project:x.project,thread:x.thread})
 },item)
 await p.locator('.desktop-queue').waitFor()
 await p.evaluate(x=>{
   const r=window.qa.tasks.filter(t=>t.op==='read').at(-1)
   window.qa.message({kind:'history',rid:r.rid,thread:x.thread,project:x.project,rows:[{role:'user',text:x.text,id:'original',client:x.rid,time:Date.now()},{role:'assistant',text:'Tin từ PC',id:'response',time:Date.now()}],cursor:'',queue:[],mark:'received',own:false})
 },item)
 await p.getByText('Tin từ PC',{exact:true}).waitFor()
 assert.equal(await p.locator('.desktop-queue').count(),0)
 assert.equal(await p.locator('article.mine').count(),1)
 assert.equal(await p.getByText('Tiếp tục ngay ở đây',{exact:true}).count(),1)
})
for(const width of [320,393,430])test('Schedule a message, edit it and cancel it at '+width+'px',async t=>{
 const p=await linked(t,width,width===320?545:785)
 await body(p).fill('Xem giúp mình tiến độ công việc')
 await button(p,'Hẹn gửi').click()
 const box=p.getByRole('textbox',{name:'Nội dung hẹn gửi'})
 assert.equal(await box.inputValue(),'Xem giúp mình tiến độ công việc')
 await button(p,'5 phút').click()
 const now=Date.now()
 await p.locator('.schedule-save').click()
 await p.locator('.schedule-receipt').waitFor()
 const item=await p.evaluate(()=>window.qa.jobs[0])
 assert.equal(item.thread,'thread-2');assert.equal(item.project,'tools')
 assert.ok(item.due>=now+280000&&item.due<=now+361000)
 assert.equal(await body(p).inputValue(),'')
 await button(p,'Mở thanh bên').click()
 await button(p,'Tin nhắn đã hẹn').click()
 await p.locator('.schedule-row').waitFor()
 await button(p,'Sửa lịch gửi').click()
 await box.fill('Kiểm tra lại lúc tám giờ sáng')
 await button(p,'Mai 8h').click()
 await p.locator('.schedule-save').click()
 await p.getByText('Kiểm tra lại lúc tám giờ sáng',{exact:true}).waitFor()
 assert.equal(await p.evaluate(()=>window.qa.jobs.length),1)
 assert.equal(await p.evaluate(()=>new Date(window.qa.jobs[0].due).getHours()),8)
 await button(p,'Xóa lịch gửi').click();await button(p,'Giữ lại').click()
 assert.equal(await p.locator('.schedule-row').count(),1)
 await button(p,'Xóa lịch gửi').click();await button(p,'Hủy hẹn gửi').click()
 await p.getByText('Chưa có tin hẹn gửi').waitFor()
 assert.equal(await p.evaluate(()=>window.qa.tasks.some(t=>['send','steer'].includes(t.op))),false)
 assert.equal(await p.locator('.schedule').evaluate(e=>e.scrollWidth<=e.clientWidth+1),true)
})
test('Draft survives dismiss, a past time and access revocation without a duplicate',async t=>{
 const p=await linked(t)
 await body(p).fill('Chưa gửi')
 await button(p,'Hẹn gửi').click()
 await p.getByLabel('Ngày gửi').fill('2023-01-10')
 await p.locator('.schedule-save').click()
 await p.getByText('Chọn giờ gửi sau thời điểm hiện tại.').waitFor()
 await p.getByRole('dialog').getByRole('button',{name:'Đóng',exact:true}).click()
 assert.equal(await body(p).inputValue(),'Chưa gửi')
 await button(p,'Hẹn gửi').click()
 await p.evaluate(()=>window.qa.message({kind:'controls',desktopChat:false}))
 await p.locator('.schedule').waitFor({state:'hidden'})
 assert.equal(await button(p,'Hẹn gửi').count(),0)
 assert.equal(await body(p).inputValue(),'Chưa gửi')
 assert.equal(await p.evaluate(()=>window.qa.tasks.some(t=>t.op==='send'||t.action==='save')),false)
})
test('Desktop permission is per device and toggles from PC only',async t=>{
 const {page:p,faults}=await fixture(browser,1100,780,false)
 t.after(()=>p.close())
 await p.evaluate(()=>{const q=window.qa;q.message({...q.pc,paired:[{name:'Android thử',kid:'test',added:Date.now()}]})})
 await p.locator('.nav-item').filter({hasText:'Thiết bị'}).click()
 await p.getByRole('switch',{name:'Toàn quyền Codex · Android thử'}).click()
 assert.equal(await p.evaluate(()=>window.qa.tasks.filter(t=>t.op==='devicePolicy').length),0)
 await button(p,'Cho phép thiết bị này').click()
 assert.deepEqual(await p.evaluate(()=>window.qa.tasks.filter(t=>t.op==='devicePolicy').at(-1)),{op:'devicePolicy',kid:'test',key:'desktopChat',value:true})
 assert.deepEqual(faults,[])
})
for(const state of ['accepted','steered'])test('Confirmed job disappears immediately including its badge and is acknowledged once · '+state,async t=>{
 const p=await linked(t,320,620)
 await body(p).fill('Chỉ để kiểm tra')
 await button(p,'Hẹn gửi').tap()
 await p.locator('.schedule-save').tap()
 await p.getByRole('dialog').waitFor({state:'hidden'})
 const job=await p.evaluate(()=>window.qa.jobs[0])
 await p.locator('.schedule-trigger.has-time').waitFor()
 await button(p,'Mở thanh bên').tap()
 await button(p,'Tin nhắn đã hẹn').tap()
 const list=p.getByRole('dialog',{name:'Tin nhắn đã hẹn'})
 await list.locator('.schedule-row').waitFor()
 await p.evaluate(()=>{
  const q=window.qa;q.jobs[0].state='queued';q.jobs[0].preview=''
  q.message({kind:'scheduleChanged'})
 })
 await list.getByText('PC đã nhận · Chờ Codex',{exact:true}).waitFor()
 await p.evaluate(({job,state})=>{
   const q=window.qa,send=window.UmiAndroid.send
   q.jobs=[]
   window.UmiAndroid.send=raw=>{
     const cmd=JSON.parse(raw)
     if(cmd.op==='schedule'&&cmd.action==='list'){
       q.tasks.push(cmd)
       return queueMicrotask(()=>q.message({kind:'scheduled',rows:[],rid:cmd.rid,confirmed:[{state,id:job.id,due:job.due,changed:Date.now()}]}))
     }
     send(raw)
   }
   q.message({kind:'scheduleChanged'})
 },{job,state})
 await list.getByText('Chưa có tin hẹn gửi').waitFor()
 await list.locator('.schedule-receipt').filter({hasText:state==='accepted'?'Codex đã nhận':'Đã bổ sung vào lượt đang chạy'}).waitFor()
 assert.equal(await list.locator('.schedule-row').count(),0)
 assert.equal(await p.locator('.schedule-trigger.has-time').count(),0)
 assert.equal(await p.evaluate(()=>localStorage.getItem('umi:last-scheduled:1:fixture')),job.id)
 assert.equal(await p.evaluate(()=>JSON.stringify(localStorage).includes('Chỉ để kiểm tra')),false)
 assert.equal(await p.evaluate(()=>window.qa.tasks.filter(t=>t.op==='schedule'&&t.action==='cancel').length),0)
 await p.evaluate(()=>{const q=window.qa;q.message({kind:'controls',desktopChat:false})})
 await list.waitFor({state:'hidden'})
 await p.evaluate(()=>window.qa.message({kind:'controls',desktopChat:true}))
 await button(p,'Hẹn gửi').waitFor()
 await button(p,'Mở thanh bên').tap()
 await button(p,'Tin nhắn đã hẹn').tap()
 await list.getByText('Chưa có tin hẹn gửi').waitFor()
 assert.equal(await list.locator('.schedule-receipt').count(),0)
})

for(const width of [320,393,430])test('Busy phone offers parallel by default, keeps original question and allows same-turn input at '+width,async t=>{
 const p=await linked(t,width,width===320?570:785)
 await p.evaluate(()=>{
   const q=window.qa
   q.state.deliveryReceipts=true;q.state.parallelChats=true;q.state.desktopActive=['thread-2']
   q.state.pending=[{ticket:'fixture-card',project:'tools',thread:'thread-2',questions:[{id:'question',text:'Giữ lựa chọn này?',options:[]}],type:'question'}]
   q.message(q.state)
 })
 await button(p,'Gửi song song').waitFor()
 assert.equal(await button(p,'Chat song song').getAttribute('aria-pressed'),'true')
 assert.equal(await p.locator('.send-route button').evaluateAll(els=>els.every(e=>e.scrollWidth<=e.clientWidth+1)),true)
 await body(p).fill('Việc thứ hai')
 await button(p,'Gửi song song').click()
 const tx=await p.evaluate(()=>window.qa.tasks.filter(t=>['send','steer'].includes(t.op)))
 assert.equal(tx.length,1)
 const item=tx[0]
 assert.equal(item.op,'send');assert.equal(item.parallel,true);assert.equal(item.queueIfBusy,false);assert.equal(item.followUp,false)
 assert.equal(item.desktop,true);assert.equal(item.thread,'thread-2');assert.equal(item.project,'tools')
 await p.evaluate(x=>window.qa.message({kind:'accepted',rid:x.rid,desktop:true,parallel:true,inherited:true,queued:false,project:x.project,thread:'child-1'}),item)
 await button(p,'Về chat gốc').waitFor()
 assert.equal(await p.locator('.desktop-queue').count(),0)
 assert.equal(await p.locator('.reply-strip').count(),1)
 assert.equal(await p.evaluate(()=>window.qa.tasks.filter(x=>x.op==='read').at(-1).thread),'child-1')
 await button(p,'Về chat gốc').click()
 await button(p,'Bổ sung').click()
 await body(p).fill('Bổ sung ngay vào việc cũ')
 await button(p,'Bổ sung yêu cầu').click()
 const extra=await p.evaluate(()=>window.qa.tasks.filter(t=>['send','steer','decision'].includes(t.op)))
 assert.equal(extra.length,2);assert.equal(extra[1].op,'steer');assert.ok(!extra[1].parallel)
 assert.equal(extra[1].thread,'thread-2');assert.equal(extra[1].queueIfBusy,true)
})
test('Reconnect with a lost acknowledgement finds the exact input and leaves no false error',async t=>{
 const p=await linked(t)
 await p.evaluate(()=>{const q=window.qa;q.state.deliveryReceipts=true;q.message(q.state)})
 await body(p).fill('Không gửi lại tin này')
 await button(p,'Gửi tin nhắn').click()
 const item=await p.evaluate(()=>window.qa.tasks.filter(x=>x.op==='send').at(-1))
 await p.evaluate(()=>{const q=window.qa;q.message({...q.phone,status:'reconnecting'})})
 await p.getByText('Đang kết nối lại',{exact:true}).waitFor()
 await p.evaluate(()=>{const q=window.qa;q.message({...q.phone,via:'remote'});q.message({kind:'controls',desktopChat:true});q.message(q.state)})
 await p.waitForFunction(()=>window.qa.tasks.some(x=>x.op==='deliveryStatus'))
 const query=await p.evaluate(()=>window.qa.tasks.find(x=>x.op==='deliveryStatus'))
 assert.equal(query.client,item.rid);assert.equal(query.operation,'send');assert.ok(!query.text&&!query.image)
 await p.evaluate(x=>{
   const q=window.qa
   q.message({kind:'accepted',rid:x.rid,project:x.project,thread:'other'})
 },item)
 assert.equal(await body(p).isDisabled(),true)
 await p.evaluate(x=>window.qa.message({kind:'accepted',rid:x.rid,project:x.project,thread:x.thread,queued:false}),item)
 await p.getByText('Không gửi lại tin này',{exact:true}).waitFor()
 assert.equal(await body(p).isEnabled(),true)
 assert.equal(await p.locator('.error-box,.toast.error').count(),0)
 assert.equal(await p.evaluate(()=>window.qa.tasks.filter(t=>['send','steer'].includes(t.op)).length),1)
})

async function timeoutParallel(p){
 await p.evaluate(()=>{
   const q=window.qa
   q.state.deliveryReceipts=true;q.state.parallelChats=true;q.state.desktopActive=['thread-2']
   q.message(q.state)
   const start=window.setTimeout
   window.setTimeout=(f,ms,...args)=>{
     if(ms!==54000)return start(f,ms,...args)
     q.expireSend=()=>f(...args)
     return 0
   }
 })
 await body(p).fill('Công việc đã chạy trên PC')
 await button(p,'Gửi song song').click()
 const tx=await p.evaluate(()=>window.qa.tasks.find(x=>x.op==='send'))
 assert.equal(tx.parallel,true)
 await p.evaluate(()=>window.qa.expireSend())
 await button(p,'Khôi phục tin').waitFor()
 return {kind:'accepted',rid:tx.rid,project:tx.project,thread:'late-branch',parallel:true,desktop:true,inherited:true}
}

test('A late acknowledgement after the composer deadline opens the correct branch once',async t=>{
 const p=await linked(t)
 const ack=await timeoutParallel(p)
 await p.evaluate(x=>{
   const q=window.qa
   q.message({...x,project:'paper'})
   q.message({...x,rid:'unrelated'})
   q.message({...x,parallel:false})
 },ack)
 assert.equal(await button(p,'Khôi phục tin').count(),1)
 await p.evaluate(x=>window.qa.message(x),ack)
 await button(p,'Về chat gốc').waitFor()
 assert.equal(await button(p,'Khôi phục tin').count(),0)
 assert.equal(await p.evaluate(()=>window.qa.tasks.filter(x=>x.op==='read').at(-1).thread),ack.thread)
 await button(p,'Về chat gốc').click()
 await p.evaluate(x=>window.qa.message(x),ack)
 assert.equal(await p.evaluate(()=>window.qa.tasks.filter(x=>x.op==='read').at(-1).thread),'thread-2')
 assert.equal(await p.evaluate(()=>window.qa.tasks.filter(x=>['send','steer'].includes(x.op)).length),1)
})

for(const moved of [false,true])test('Late acceptance leaves '+(moved?'another conversation':'new typing')+' intact and offers the result',async t=>{
 const p=await linked(t)
 const ack=await timeoutParallel(p)
 if(moved){
   await button(p,'Mở thanh bên').click()
   await p.locator('button.lib-entry').filter({hasText:'Chuẩn bị bản phát hành Windows'}).click()
   await p.waitForFunction(()=>window.qa.tasks.filter(x=>x.op==='read').at(-1).thread==='thread-5')
 }else await body(p).fill('Bản nháp tiếp theo')
 await p.evaluate(x=>window.qa.message(x),ack)
 const link=button(p,'PC đã nhận tin · Mở chat')
 await link.waitFor()
 assert.equal(await body(p).inputValue(),moved?'':'Bản nháp tiếp theo')
 assert.equal(await p.evaluate(()=>window.qa.tasks.filter(x=>x.op==='read').at(-1).thread),moved?'thread-5':'thread-2')
 await link.click()
 await button(p,'Về chat gốc').waitFor()
 assert.equal(await p.evaluate(()=>window.qa.tasks.filter(x=>x.op==='read').at(-1).thread),ack.thread)
 await button(p,'Về chat gốc').click()
 assert.equal(await p.evaluate(()=>window.qa.tasks.filter(x=>x.op==='read').at(-1).thread),'thread-2')
 if(!moved)assert.equal(await body(p).inputValue(),'Bản nháp tiếp theo')
 assert.equal(await p.evaluate(()=>window.qa.tasks.filter(x=>['send','steer'].includes(x.op)).length),1)
})

test('A delayed branch cannot clear a newer in-flight send or replace its destination',async t=>{
 const p=await linked(t)
 const older=await timeoutParallel(p)
 await body(p).fill('Chạy độc lập thêm một việc')
 await button(p,'Gửi song song').click()
 const newer=await p.evaluate(()=>window.qa.tasks.filter(t=>t.op==='send').at(-1))
 assert.notEqual(older.rid,newer.rid)
 await p.evaluate(x=>window.qa.message(x),older)
 const link=button(p,'PC đã nhận tin · Mở chat')
 await link.waitFor()
 assert.equal(await link.isDisabled(),true)
 assert.equal(await body(p).isDisabled(),true)
 assert.equal(await p.evaluate(()=>window.qa.tasks.filter(x=>x.op==='read').at(-1).thread),'thread-2')
 await p.evaluate(x=>window.qa.message(x),{...older,rid:newer.rid,thread:'second-branch'})
 await button(p,'Về chat gốc').waitFor()
 assert.equal(await p.evaluate(()=>window.qa.tasks.filter(x=>x.op==='read').at(-1).thread),'second-branch')
 await link.click()
 await p.waitForFunction(()=>window.qa.tasks.filter(x=>x.op==='read').at(-1).thread==='late-branch')
 assert.equal(await p.evaluate(()=>window.qa.tasks.filter(x=>['send','steer'].includes(x.op)).length),2)
})
