import {after,before,test} from 'node:test'
import assert from 'node:assert/strict'
import {fixture,openBrowser} from './surfaces.mjs'

let browser
before(async()=>{browser=await openBrowser()})
after(async()=>await browser?.close())
const button=(p,name)=>p.getByRole('button',{name,exact:true})
const composer=p=>p.getByRole('textbox',{name:'Tin nhắn cho Codex'})
test('Removing all shared folders clears content after a completed catalog',async t=>{
 const {page:p,faults}=await fixture(browser,360,790);t.after(()=>p.close())
 await openProject(p)
 await p.evaluate(()=>{const {message,state}=window.qa;message({...state,projects:[],library:false,revision:3})})
 await p.getByText('Chưa có dự án',{exact:true}).waitFor()
 assert.equal(await composer(p).inputValue(),'')
 assert.equal(await composer(p).isDisabled(),true)
 assert.equal(await p.locator('.message.bot').count(),0)
 assert.deepEqual(faults,[])
})
test('An unsent draft is scoped to its paired PC even if two PCs use the same project ID',async t=>{
 const {page:p,faults}=await fixture(browser,393,825);t.after(()=>p.close())
 await openProject(p);await button(p,'Cuộc trò chuyện mới').click()
 await p.locator('.chat-folder').waitFor()
 await p.evaluate(()=>window.qa.message({...window.qa.phone,selected:'',status:'scanning'}))
 await p.getByText('Kết nối với PC',{exact:true}).waitFor()
 await p.evaluate(()=>{const {message,phone,state}=window.qa;message({...phone,host:'Other',selected:'other'});message(state)})
 await button(p,'Mở thanh bên').click();await button(p,'Gần đây').click()
 await p.locator('button.lib-entry').filter({hasText:'Kiểm tra bản cập nhật'}).click()
 await p.locator('.message.bot').waitFor()
 assert.equal(await composer(p).inputValue(),'')
 assert.deepEqual(faults,[])
})
async function openProject(p){
 await button(p,'Mở thanh bên').click()
 await button(p,'Gần đây').click()
 await p.locator('button.lib-entry').filter({hasText:'Kiểm tra bản cập nhật'}).click()
 await p.locator('.message.bot').waitFor()
 await composer(p).fill('Bản nháp còn nguyên')
}
async function restart(p){
 await p.evaluate(()=>window.qa.message({...window.qa.phone,status:'reconnecting'}))
 await p.getByText('Đang kết nối lại',{exact:true}).waitFor()
 await p.evaluate(()=>{
  const {message,phone,state}=window.qa
  message(phone)
  message({...state,status:'starting',projects:[state.projects[0]],libraryReady:false})
 })
 await p.waitForTimeout(70)
 await p.evaluate(()=>{const {message,state}=window.qa;message({...state,projects:[state.projects[0]],libraryReady:false})})
 await p.waitForTimeout(220)
}
test('Keep the same thread and unsent draft while the restarted PC indexes automatic projects',async t=>{
 const {page:p,faults}=await fixture(browser,393,825);t.after(()=>p.close())
 await openProject(p)
 await restart(p)
 const waiting=await p.locator('.composer textarea').isDisabled()
 const preserved=await p.locator('.composer textarea').inputValue()
 await p.evaluate(()=>window.qa.message({...window.qa.state,libraryReady:true}))
 await p.waitForTimeout(180)
 assert.equal(await composer(p).inputValue(),'Bản nháp còn nguyên')
 assert.equal(waiting,true);assert.equal(preserved,'Bản nháp còn nguyên')
 assert.equal(await p.locator('.message.bot').count(),1)
 assert.equal(await composer(p).isEnabled(),true)
 assert.match(await p.locator('.chat-context').innerText(),/Công cụ/)
 const outgoing=await p.evaluate(()=>window.qa.tasks.filter(t=>['send','steer','desktopInput'].includes(t.op)))
 assert.equal(outgoing.length,0)
 assert.deepEqual(faults,[])
})
test('Do not move a draft to another project when access is removed during a restart',async t=>{
 const {page:p,faults}=await fixture(browser,393,825);t.after(()=>p.close())
 await openProject(p);await restart(p)
 await p.evaluate(()=>{const {state,message}=window.qa;message({...state,library:false,libraryReady:false,projects:[state.projects[0]],revision:1})})
 await p.locator('.chat-folder').waitFor()
 assert.equal(await p.locator('.message.bot').count(),0)
 assert.equal(await composer(p).inputValue(),'')
 assert.match(await p.locator('.chat-folder').innerText(),/Bản thảo/)
 assert.equal(await button(p,'Gửi tin nhắn').isEnabled(),false)
 assert.deepEqual(faults,[])
})
