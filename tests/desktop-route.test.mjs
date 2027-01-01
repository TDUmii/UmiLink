import {after,before,test} from 'node:test'
import assert from 'node:assert/strict'
import {fixture,openBrowser} from './surfaces.mjs'

let browser
before(async()=>{browser=await openBrowser()})
after(async()=>await browser?.close())
const button=(p,name)=>p.getByRole('button',{name,exact:true})
const commands=p=>p.evaluate(()=>window.qa.tasks.filter(q=>['openCodex','stop','send','steer'].includes(q.op)))
async function setup(t,width,height,mobile){
  const {page:p,faults}=await fixture(browser,width,height,mobile)
  t.after(async()=>{await p.close();assert.deepEqual(faults,[])})
  await p.evaluate(()=>{
    const q=window.qa
    Object.assign(q.state,{desktopFirst:true,desktopRuntime:true,desktopHandoff:true,parallelChats:true})
    q.message({...q.state})
    if(window.UmiAndroid)q.message({kind:'controls',desktopChat:true})
  })
  if(mobile)await button(p,'Mở thanh bên').click()
  else await p.locator('.nav-item').filter({hasText:'Hội thoại'}).click()
  await button(p,'Gần đây').click()
  await p.locator('.lib-entry').filter({hasText:'Kiểm tra bản cập nhật'}).click()
  await p.locator('.message.bot').waitFor()
  return p
}
const running=(p,turn='run1')=>p.evaluate(turn=>{
  const q=window.qa
  q.state.active=[{project:'tools',thread:'thread-2',turn,started:Date.now()}]
  q.message({...q.state})
},turn)
for(const width of [320,393,430])test('Phone can opt out of desktop activation without changing or replaying a draft at '+width,async t=>{
  const p=await setup(t,width,width===320?568:780,true)
  const field=p.getByRole('textbox',{name:'Tin nhắn cho Codex'})
  await field.fill('Bản nháp gửi một lần')
  await button(p,'Chọn nơi chạy tin nhắn').click()
  await p.getByRole('dialog').getByRole('button',{name:/^Chạy nền/}).click()
  assert.equal(await field.inputValue(),'Bản nháp gửi một lần')
  assert.deepEqual(await commands(p),[])
  assert.equal(await p.evaluate(()=>localStorage.getItem('desktop-route:fixture')),'background')
  await button(p,'Gửi tin nhắn').click()
  const [sent]=await commands(p)
  assert.equal(sent.thread,'thread-2');assert.equal(sent.background,true)
  assert.equal(sent.desktop,true);assert.equal((await commands(p)).length,1)
  await p.evaluate(x=>window.qa.message({kind:'accepted',desktop:true,thread:x.thread,project:x.project,rid:x.rid}),sent)
  await running(p)
  const trigger=button(p,'Dùng chat trên Codex PC')
  await trigger.waitFor()
  assert.ok(await p.locator('.chat-context button').evaluateAll(nodes=>nodes.every(e=>e.getBoundingClientRect().right<=innerWidth+1)))
  await trigger.click()
  const sheet=p.getByRole('dialog')
  await sheet.getByText(/Đang mở trong ứng dụng khác/).waitFor()
  await button(p,'Tiếp tục chạy').click()
  assert.equal((await commands(p)).length,1)
  await trigger.click()
  await running(p,'run2')
  await sheet.waitFor({state:'hidden'})
  assert.equal((await commands(p)).length,1)
  await trigger.click()
  await button(p,'Dừng để chuyển').click()
  const tx=await commands(p)
  assert.equal(tx.length,2);assert.equal(tx[1].op,'stop');assert.equal(tx[1].expectedTurnId,'run2')
  assert.equal(tx[1].thread,'thread-2')
})

test('Windows offers completion, cancel and explicit interruption for the selected turn only',async t=>{
  const p=await setup(t,1024,740,false)
  const open=button(p,'Mở trong Codex Desktop')
  await running(p)
  await button(p,'Dùng chat trên Codex PC').waitFor()
  await open.click()
  assert.deepEqual(await commands(p),[])
  await p.getByRole('dialog').getByRole('button',{name:/^Mở khi xong/}).click()
  const [request]=await commands(p)
  assert.equal(request.op,'openCodex');assert.equal(request.expectedTurnId,'run1')
  assert.equal(request.action,'after');assert.equal(request.confirmed,false)
  await p.evaluate(()=>window.qa.message({...window.qa.state,openingAfter:['thread-2']}))
  await open.click()
  await p.getByRole('dialog').getByRole('button',{name:/^Hủy mở khi xong/}).click()
  assert.equal((await commands(p))[1].action,'cancel')
  await open.click();await button(p,'Dừng và mở ngay').click()
  const tx=await commands(p)
  assert.equal(tx.length,3)
  assert.equal(tx[2].action,'interrupt');assert.equal(tx[2].confirmed,true)
  assert.equal(tx[2].expectedTurnId,'run1');assert.equal(tx[2].project,'tools')
  assert.equal(tx[2].thread,'thread-2')
  await p.evaluate(()=>window.qa.message({...window.qa.state,active:[]}))
  await button(p,'Dùng chat trên Codex PC').waitFor({state:'hidden'})
  await open.click()
  const idle=(await commands(p))[3]
  assert.equal(idle.op,'openCodex');assert.ok(!idle.action&&!idle.confirmed)
})

test('Windows owns the desktop preference. Legacy hosts hide the setting.',async t=>{
  const {page:p,faults}=await fixture(browser,850,590,false)
  t.after(async()=>{await p.close();assert.deepEqual(faults,[])})
  const control=p.getByRole('switch',{name:'Ưu tiên Codex Desktop'})
  assert.equal(await control.count(),0)
  await p.evaluate(()=>window.qa.message({...window.qa.state,desktopRuntime:true}))
  await control.click()
  assert.deepEqual(await p.evaluate(()=>window.qa.tasks.filter(p=>p.op==='setting'&&p.key==='desktopFirst')),
    [{op:'setting',key:'desktopFirst',value:true}])
  assert.deepEqual(await commands(p),[])
})
