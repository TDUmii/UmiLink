import {test,before,after} from 'node:test'
import assert from 'node:assert/strict'
import {fixture,openBrowser} from './surfaces.mjs'

let browser
before(async()=>{browser=await openBrowser()})
after(async()=>await browser?.close())
const btn=(p,name)=>p.getByRole('button',{name,exact:true})
const commands=(p,op)=>p.evaluate(op=>window.qa.tasks.filter(t=>t.op===op),op)
const packet=(p,payload)=>p.evaluate(msg=>window.qa.message(msg),payload)
const rights={kind:'controls',power:true,registered:true,yogaBook:true,remote:true,busy:true}
const ready=async p=>{
 await p.evaluate(()=>{
  window.qa.phone={...window.qa.phone,via:'remote',mode:'remote'}
  window.qa.message(window.qa.phone)
  window.qa.message({...window.qa.state,active:[{project:'tools',thread:'demo',turn:'1',started:Date.now()}]})
 })
 await packet(p,rights)
 await btn(p,'Mở thanh bên').click()
}
const state=async (p,value,op='yogaStatus')=>{
 const [q]=await commands(p,op).then(all=>all.slice(-1))
 assert.ok(q?.rid)
 await packet(p,{kind:'yogaState',host:'fixture',rid:q.rid,state:value})
}
async function layout(p){
 const issues=await p.evaluate(()=>[...document.querySelectorAll('.yoga-card,.yoga-card *,.power-item,.sheet')].filter(e=>{
  const r=e.getBoundingClientRect()
  return r.width>0&&(r.left<-.1||r.right>innerWidth+1||e.scrollWidth>e.clientWidth+2)
 }).map(e=>e.className))
 assert.deepEqual(issues,[])
}
for(const width of [320,360,412,844]){
 test('Yoga Book sleep is a separate signed request on a remote phone '+width,async t=>{
  const {page:p,faults}=await fixture(browser,width,width===844?390:740);t.after(()=>p.close())
  await ready(p)
  await p.locator('.drawer-foot').getByRole('button',{name:'Nguồn PC'}).click()
  await p.locator('.yoga-card').waitFor()
  await state(p,'awake')
  await btn(p,'Cho Yoga Book ngủ').waitFor()
  await p.waitForTimeout(240)
  assert.equal((await commands(p,'yogaStatus')).length,1)
  assert.ok(await p.locator('.power-item.sleep').isDisabled())
  assert.ok(await btn(p,'Cho Yoga Book ngủ').isEnabled())
  await layout(p)
  await btn(p,'Cho Yoga Book ngủ').click()
  assert.ok(await btn(p,'Cho Yoga Book ngủ').isDisabled())
  const requests=await commands(p,'powerRequest')
  assert.deepEqual(requests.map(q=>q.action),['yogaSleep'])
  assert.deepEqual(await commands(p,'powerConfirm'),[])
  await packet(p,{kind:'yogaState',rid:'outdated',state:'asleep'})
  await packet(p,{kind:'yogaState',host:'other',rid:requests[0].rid,state:'asleep'})
  assert.ok(await btn(p,'Cho Yoga Book ngủ').isDisabled())
  await state(p,'asleep','powerRequest')
  await p.locator('.yoga-card.sleeping').waitFor()
  assert.equal(await btn(p,'Cho Yoga Book ngủ').count(),0)
  assert.equal(await p.locator('.power-banner').count(),0)
  await layout(p)
  await btn(p,'Kiểm tra Yoga Book').click()
  await state(p,'unknown')
  await p.getByText(/Chưa xác định được trạng thái/).waitFor()
  assert.equal(await btn(p,'Cho Yoga Book ngủ').count(),0)
  await packet(p,{...rights,power:false})
  await p.locator('.yoga-card').waitFor({state:'detached'})
  assert.deepEqual(faults,[])
 })
}
test('Connection page shows reconnect and cancelled states without dispatching a new request',async t=>{
 const {page:p,faults}=await fixture(browser,375,780);t.after(()=>p.close())
 await ready(p);await p.locator('.drawer-host').click()
 await p.locator('.connected-page .yoga-card').waitFor()
 const id=(await commands(p,'yogaStatus')).at(-1).rid
 await packet(p,{kind:'powerError',rid:id,message:'Hãy kiểm tra cáp Yoga Book.'})
 await p.getByText('Hãy kiểm tra cáp Yoga Book.').waitFor()
 assert.equal(await btn(p,'Cho Yoga Book ngủ').count(),0)
 await btn(p,'Kiểm tra Yoga Book').click()
 await state(p,'awake')
 await btn(p,'Cho Yoga Book ngủ').click()
 const rid=(await commands(p,'powerRequest')).at(-1).rid
 await packet(p,{kind:'powerError',rid,message:'Đã hủy xác nhận.'})
 await p.getByText('Đã hủy xác nhận.').waitFor()
 await packet(p,{...rights,yogaBook:false})
 await p.getByText('USB đang tắt').waitFor()
 assert.equal(await btn(p,'Cho Yoga Book ngủ').count(),0)
 await packet(p,{...rights,yogaBook:null})
 await p.locator('.yoga-card').waitFor({state:'detached'})
 assert.equal((await commands(p,'powerRequest')).length,1)
 assert.deepEqual(faults,[])
})
test('The PC can bind one Yoga Book and revoke it after unplugging',async t=>{
 const {page:p,faults}=await fixture(browser,920,670,false);t.after(()=>p.close())
 await p.evaluate(()=>window.qa.message({...window.qa.pc,device:{status:'ready',name:'Lenovo YB1-X90F',installed:false}}))
 await btn(p,'Tùy chọn USB').first().click()
 const toggle=p.getByRole('switch',{name:'Cho Yoga Book ngủ từ xa'})
 assert.equal(await btn(p,'Cài ứng dụng').count(),0)
 await btn(p,'Quyền điện thoại').waitFor()
 await toggle.click()
 assert.deepEqual((await commands(p,'usbAction')).at(-1),{op:'usbAction',action:'bindYoga'})
 await p.evaluate(()=>window.qa.message({...window.qa.pc,device:{status:'absent',name:'',installed:false},yogaBound:true}))
 await toggle.click()
 assert.deepEqual((await commands(p,'usbAction')).at(-1),{op:'usbAction',action:'forgetYoga'})
 await p.evaluate(()=>window.qa.message({...window.qa.pc,device:{status:'ready',name:'Another phone'},yogaBound:false}))
 await toggle.waitFor({state:'detached'})
 assert.deepEqual(faults,[])
})
test('A phone and a Yoga Book can share the PC without sharing the APK target',async t=>{
 const {page:p,faults}=await fixture(browser,960,720,false);t.after(()=>p.close())
 await p.evaluate(()=>window.qa.message({...window.qa.pc,yogaBound:true,device:{status:'ready',name:'Android mẫu',installed:true,yogaConnected:true}}))
 await btn(p,'Tùy chọn USB').first().click()
 const sheet=p.getByRole('dialog',{name:'Kết nối USB'})
 await sheet.getByText(/Codex dùng cáp của/).waitFor()
 assert.equal(await sheet.getByRole('switch',{name:'Cho Yoga Book ngủ từ xa'}).getAttribute('aria-checked'),'true')
 await btn(p,'Cài lại').waitFor()
 await btn(p,'Mở trên điện thoại').click()
 assert.deepEqual((await commands(p,'usbAction')).at(-1),{op:'usbAction',action:'open'})
 assert.deepEqual(faults,[])
})
