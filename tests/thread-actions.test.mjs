import {after,before,test} from 'node:test'
import assert from 'node:assert/strict'
import {fixture,openBrowser} from './surfaces.mjs'

let browser
before(async()=>{browser=await openBrowser()})
after(async()=>await browser?.close())
const button=(p,name)=>p.getByRole('button',{name,exact:true})
const actions=p=>p.evaluate(()=>window.qa.tasks.filter(t=>t.op==='manageThreads'))
const theRow=(p,text)=>p.locator('.lib-entry').filter({hasText:text}).first()
async function hold(p,element){
 const c=await p.context().newCDPSession(p)
 try{
  await element.scrollIntoViewIfNeeded();await p.waitForTimeout(280)
  const box=await element.boundingBox()
  await c.send('Input.dispatchTouchEvent',{type:'touchStart',touchPoints:[{x:box.x+box.width/2,y:box.y+box.height/2}]})
  await p.waitForTimeout(570)
  await c.send('Input.dispatchTouchEvent',{type:'touchEnd',touchPoints:[]})
  await p.locator('.thread-menu').waitFor()
 }finally{await c.detach()}
}
async function open(t,width=393,height=750){
 const {page:p,faults}=await fixture(browser,width,height)
 t.after(async()=>{await p.close();assert.deepEqual(faults,[])})
 await p.evaluate(()=>{
  const qa=window.qa
  qa.message({kind:'controls',desktopChat:true})
  qa.archived=[{...qa.rows[2],id:'old-1',title:'Bản lưu mùa hạ',archived:true},{...qa.rows[3],id:'old-2',title:'Bản lưu mùa thu',archived:true}]
  qa.live=qa.rows.map(t=>({...t,archived:false}))
  qa.reply=x=>queueMicrotask(()=>qa.message(x))
  const send=window.UmiAndroid.send
  window.UmiAndroid.send=raw=>{
    const x=JSON.parse(raw)
    if(x.op==='manageThreads'){
      qa.tasks.push(x);const results=[]
      for(const selected of x.items){
        const {thread,project}=selected
        if(qa.fail===thread){results.push({thread,project,error:'Đang xử lý hoặc có tin chờ gửi.'});continue}
        const item=[...qa.live,...qa.archived].find(i=>i.id===thread)
        qa.live=qa.live.filter(i=>i.id!==thread);qa.archived=qa.archived.filter(i=>i.id!==thread)
        if(x.action==='archive')qa.archived.unshift({...item,archived:true})
        if(x.action==='unarchive')qa.live.unshift({...item,archived:false})
        results.push({thread,project,error:''})
        qa.reply({kind:'threadChanged',thread,project,action:x.action})
      }
      qa.reply({kind:'threadResult',rid:x.rid,action:x.action,results});return
    }
    if(x.op!=='library')return send(raw)
    qa.tasks.push(x)
    qa.reply({kind:'library',rid:x.rid,archived:x.archived,rows:x.archived?qa.archived:qa.live,revision:0,cursor:'',sections:[],groups:qa.state.projects.map(f=>({...f,project:f.id}))})
  }
 })
 await button(p,'Mở thanh bên').click();await button(p,'Gần đây').click()
 await theRow(p,'Kiểm tra bản cập nhật').waitFor()
 return p
}
for(const w of [320,393])test('Long press, select across projects, archive, restore and confirm permanent delete at '+w,async t=>{
 const p=await open(t,w,w===320?567:815)
 await hold(p,theRow(p,'Kiểm tra bản cập nhật'))
 assert.equal(await p.evaluate(()=>window.qa.tasks.filter(x=>x.op==='read').length),0)
 await button(p,'Chọn nhiều').click()
 await theRow(p,'Tổng hợp ý tưởng').tap()
 await p.getByText('Đã chọn 2',{exact:true}).waitFor()
 assert.ok(await p.locator('.thread-selection').evaluate(e=>e.scrollWidth<=e.clientWidth+1))
 await p.locator('.selection-actions').getByText('Lưu trữ',{exact:true}).click()
 await p.waitForFunction(()=>window.qa.archived.length===4)
 const tx=await actions(p)
 assert.equal(tx.length,1);assert.equal(tx[0].action,'archive')
 assert.deepEqual(tx[0].items.map(t=>t.project).sort(),['paper','tools'])
 assert.ok(tx[0].items.every(t=>!t.archived&&!('title' in t)&&t.updated>0))
 await button(p,'Lưu trữ').click()
 await hold(p,theRow(p,'Bản lưu mùa thu'))
 await button(p,'Khôi phục').click()
 await p.waitForFunction(()=>window.qa.archived.length===3)
 await hold(p,theRow(p,'Bản lưu mùa hạ'))
 await button(p,'Chọn nhiều').click()
 await theRow(p,'Kiểm tra bản cập nhật').tap()
 await p.locator('.selection-actions').getByText('Xóa',{exact:true}).click()
 await button(p,'Hủy').click()
 assert.equal((await actions(p)).length,2)
 await button(p,'Xóa').click()
 assert.equal(await p.locator('.thread-targets li').count(),2)
 await button(p,'Xóa 2 hội thoại').click()
 await p.waitForFunction(()=>window.qa.archived.length===1)
 const del=(await actions(p)).at(-1)
 assert.ok(del.confirmed&&del.count===2&&del.items.every(x=>x.archived))
 assert.equal(del.action,'delete')
})
test('An archived read-only thread can be restored and a live chat can be deleted without a branch',async t=>{
 const p=await open(t)
 await button(p,'Lưu trữ').click()
 await theRow(p,'Bản lưu mùa hạ').click()
 await p.locator('.archived-note').waitFor()
 await button(p,'Mở thanh bên').click();await hold(p,theRow(p,'Bản lưu mùa hạ'))
 await button(p,'Khôi phục').click()
 await p.waitForFunction(()=>window.qa.live.length===7)
 await button(p,'Gần đây').click()
 await hold(p,theRow(p,'Bản lưu mùa hạ'));await button(p,'Xóa hội thoại').click()
 await button(p,'Xóa 1 hội thoại').click()
 await p.waitForFunction(()=>window.qa.live.length===6)
 await button(p,'Đóng danh sách').click()
 await p.locator('.welcome').waitFor()
 assert.equal(await p.evaluate(()=>window.qa.tasks.some(t=>t.op==='send'||t.op==='steer')),false)
 assert.ok(!(await actions(p)).at(-1).items[0].archived)
})
test('Busy spinners, failed subset, selection back and revoked desktop rights',async t=>{
 const p=await open(t)
 await p.evaluate(()=>{window.qa.fail='thread-1';window.qa.message({kind:'desktopActivity',threads:['thread-1']})})
 await theRow(p,'Tổng hợp ý tưởng').locator('.spin').waitFor()
 await hold(p,theRow(p,'Tổng hợp ý tưởng'));await p.locator('.thread-busy').waitFor()
 assert.equal(await button(p,'Xóa hội thoại').count(),0)
 await button(p,'Chọn nhiều').click()
 await p.evaluate(()=>window.qa.message({kind:'back'}))
 await p.locator('.thread-selection').waitFor({state:'hidden'})
 await hold(p,theRow(p,'Kiểm tra bản cập nhật'));await button(p,'Chọn nhiều').click()
 await theRow(p,'Tổng hợp ý tưởng').click()
 await p.locator('.selection-actions').getByText('Lưu trữ',{exact:true}).click()
 await p.getByText('Đã xử lý 1 / 2',{exact:true}).waitFor()
 await button(p,'Đóng kết quả').click()
 await p.evaluate(()=>window.qa.message({kind:'controls',desktopChat:false}))
 await hold(p,theRow(p,'Tổng hợp ý tưởng'))
 await p.locator('.thread-menu').getByText('Toàn quyền Codex').waitFor()
 assert.equal(await button(p,'Chọn nhiều').count(),0)
 assert.equal((await actions(p)).length,1)
})
test('Steering a running Desktop thread sends immediately on the same ID and reports the exact outcome',async t=>{
 const p=await open(t)
 await p.evaluate(()=>window.qa.message({kind:'desktopActivity',threads:['thread-2']}))
 await theRow(p,'Kiểm tra bản cập nhật').click()
 await p.locator('.message.bot').waitFor()
 const editor=p.getByRole('textbox',{name:'Tin nhắn cho Codex'})
 await editor.fill('Thêm chế độ sáng')
 await button(p,'Bổ sung yêu cầu').click()
 const sent=await p.evaluate(()=>window.qa.tasks.filter(t=>t.op==='steer'))
 assert.equal(sent.length,1);assert.equal(sent[0].thread,'thread-2');assert.ok(sent[0].followUp&&sent[0].desktop)
 await p.evaluate(x=>window.qa.message({...x,kind:'accepted',steering:true,queued:false}),sent[0])
 await p.getByText('Đang bổ sung vào lượt này…').waitFor()
 assert.ok(await editor.isEnabled())
 await p.evaluate(x=>window.qa.message({...x,kind:'steerResult',result:'steered'}),sent[0])
 await p.getByText('Đã bổ sung vào lượt đang chạy').waitFor()
 assert.equal(await p.locator('.desktop-queue').count(),0)
 await p.evaluate(()=>window.qa.message({kind:'desktopActivity',threads:[]}))
 await button(p,'Gửi tin nhắn').waitFor()
})
