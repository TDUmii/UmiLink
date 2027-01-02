import {after,before,test} from 'node:test'
import assert from 'node:assert/strict'
import {fixture,openBrowser} from './surfaces.mjs'

let browser
before(async()=>{browser=await openBrowser()})
after(async()=>await browser?.close())
const button=(p,name)=>p.getByRole('button',{name,exact:true})
const field=p=>p.getByRole('textbox',{name:'Tin nhắn cho Codex'})
const target={host:'fixture',project:'tools',thread:'thread-2'}
const packet=(p,value)=>p.evaluate(value=>window.qa.message(value),value)
const sent=p=>p.evaluate(()=>window.qa.tasks.filter(x=>['send','steer'].includes(x.op)))
const rows={
 files:[{kind:'file',key:'1'.repeat(32),token:'@"docs/Ghi chú.md"',label:'Ghi chú.md',detail:'docs/Ghi chú.md'},
  {kind:'folder',key:'2'.repeat(32),token:'@src/',label:'src',detail:'src/'}],
 skills:[{kind:'skill',key:'3'.repeat(32),token:'$doc-helper',label:'Soạn tài liệu',detail:'doc-helper'}],
 apps:[{kind:'app',key:'4'.repeat(32),token:'$mail',label:'Mail',detail:'Ứng dụng Codex'},
  {kind:'plugin',key:'5'.repeat(32),token:'@notes',label:'Notes',detail:'Tiện ích Codex'}]
}
async function phone(t,width=390,height=780,auto=true,allowed=true){
 const {page:p,faults}=await fixture(browser,width,height)
 t.after(async()=>{await p.close();assert.deepEqual(faults,[])})
 await p.evaluate(({catalog,auto,allowed})=>{
   const q=window.qa, original=window.UmiAndroid.send
   const state={...q.state,composerHints:true,desktopModes:true}
   q.message(state);q.message({kind:'controls',host:q.phone.selected,desktopChat:allowed})
   q.message({kind:'alertSettings',finished:true,finishGranted:true,enabled:true,granted:true,running:true,background:true})
   window.UmiAndroid.send=s=>{
    original(s)
    const cmd=JSON.parse(s)
    if(auto&&cmd.op==='composerHints'){
     const items=catalog[cmd.source].filter(x=>[x.label,x.detail,x.token].some(v=>v.toLowerCase().includes(cmd.query.toLowerCase())))
     queueMicrotask(()=>q.message({kind:'composerHints',rid:cmd.rid,source:cmd.source,project:cmd.project,items}))
    }
   }
 },{catalog:rows,auto,allowed})
 await field(p).waitFor()
 return p
}
test('Slash commands choose a real control or an editable prompt without submitting',async t=>{
 const p=await phone(t),box=field(p)
 await box.fill('/mod')
 await p.getByRole('option',{name:/\/model/}).click()
 await p.getByRole('dialog',{name:'Mô hình Codex'}).waitFor()
 await button(p,'Đóng').click()
 assert.equal(await box.inputValue(),'')
 await box.fill('Đọc giúp mình /rev')
 await box.press('Enter')
 assert.match(await box.inputValue(),/^Đọc giúp mình Rà soát các thay đổi/)
 await box.fill('/plan');await box.press('Tab')
 assert.match(await box.inputValue(),/Lập kế hoạch/)
 assert.deepEqual(await sent(p),[])
 await box.fill('/');await box.press('Escape')
 await p.locator('.composer-menu').waitFor({state:'hidden'})
 assert.ok(await box.isVisible());assert.equal(await box.inputValue(),'/')
 await button(p,'Gửi tin nhắn').click()
 assert.equal((await sent(p))[0].text,'/')
})
test('A mention inserts only at the caret and carries only the chosen native references',async t=>{
 const p=await phone(t),box=field(p)
 await box.fill('Đọc @ghi và giải thích')
 await box.press('Home')
 for(let n=0;n<8;n++)await box.press('ArrowRight')
 await p.getByRole('option',{name:/Ghi chú/}).click()
 assert.equal(await box.inputValue(),'Đọc @"docs/Ghi chú.md" và giải thích')
 for(const [word,match] of [['@sr',/src/],['@doc',/Soạn tài liệu/],['@ma',/Mail/],['@no',/Notes/]]){
  await box.press('End');await box.pressSequentially(' '+word)
  await p.getByRole('option',{name:match}).click()
 }
 assert.deepEqual(await sent(p),[])
 await button(p,'Gửi tin nhắn').click()
 const [item]=await sent(p)
 assert.match(item.text,/@"docs\/Ghi chú\.md" và giải thích.*@src\/.*\$doc-helper.*\$mail.*@notes/)
 assert.deepEqual(item.references,[
  {key:'3'.repeat(32),kind:'skill'},{key:'4'.repeat(32),kind:'app'},{key:'5'.repeat(32),kind:'plugin'}])
 await packet(p,{kind:'error',rid:item.rid,project:item.project,thread:item.thread,op:'send',message:'Kiểm tra lại'})
 await p.waitForFunction(()=>document.querySelector('.composer textarea').value.includes('$mail'))
 await box.fill((await box.inputValue()).replace('$mail',''))
 await button(p,'Gửi tin nhắn').click()
 assert.deepEqual((await sent(p))[1].references.map(x=>x.kind),['skill','plugin'])
})
test('Suggestions ignore email, URLs, expired requests and unrelated projects',async t=>{
 const p=await phone(t,375,730,false),box=field(p)
 for(const v of ['x@example.org','https://example.org/review','a/b','C:/work/','abc@']){
  await box.fill(v);assert.equal(await p.locator('.composer-menu').count(),0)
 }
 await box.fill('@old')
 const requests=q=>p.evaluate(q=>window.qa.tasks.filter(x=>x.op==='composerHints'&&x.source==='files'&&x.query===q),q)
 const wait=q=>p.waitForFunction(q=>window.qa.tasks.some(x=>x.op==='composerHints'&&x.source==='files'&&x.query===q),q)
 await wait('old');const old=(await requests('old')).at(-1)
 await box.fill('@new');await wait('new');const last=(await requests('new')).at(-1)
 for(const r of [old,{...last,project:'not-shared'}])await packet(p,{...r,kind:'composerHints',items:rows.files})
 assert.equal(await p.getByRole('option').count(),0)
 await packet(p,{...last,kind:'composerHints',items:rows.files})
 await p.getByRole('option').first().waitFor()
 await packet(p,{kind:'controls',host:'fixture',desktopChat:false})
 await p.getByText(/Cần bật Toàn quyền Codex/).waitFor()
 assert.equal(await p.getByRole('option').count(),0)
 assert.deepEqual(await sent(p),[])
})
test('Android suggestions stay open during word prediction and Enter only confirms composition',async t=>{
 const p=await phone(t),box=field(p)
 const composing=async text=>{
  await box.focus()
  await box.evaluate((el,text)=>{
   el.dispatchEvent(new CompositionEvent('compositionstart',{bubbles:true}))
   Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype,'value').set.call(el,text)
   el.setSelectionRange(text.length,text.length)
   el.dispatchEvent(new InputEvent('input',{bubbles:true,inputType:'insertCompositionText',data:text,isComposing:true}))
  },text)
 }
 await composing('/skills')
 const skill=p.getByRole('option',{name:/Chọn kỹ năng Codex/})
 await skill.waitFor()
 await box.dispatchEvent('keydown',{key:'Enter',code:'Enter',isComposing:true,keyCode:229})
 assert.equal(await box.inputValue(),'/skills')
 await skill.tap()
 await p.getByRole('option',{name:/Soạn tài liệu/}).tap()
 assert.equal(await box.inputValue(),'$doc-helper ')
 await composing('$doc-helper @ghi')
 await p.getByRole('option',{name:/Ghi chú/}).tap()
 assert.equal(await box.inputValue(),'$doc-helper @"docs/Ghi chú.md" ')
 assert.deepEqual(await sent(p),[])
 await button(p,'Gửi tin nhắn').tap()
 assert.equal((await sent(p))[0].references[0].kind,'skill')
})
test('Small Android viewports keep both menus scrollable and the input visible',async t=>{
 const p=await phone(t,320,520)
 for(const [width,height] of [[320,520],[360,360],[412,830],[800,380]]){
  await p.setViewportSize({width,height})
  for(const symbol of ['@','/']){
   await field(p).fill(symbol)
   await p.getByRole('option').first().waitFor()
   const dims=await p.evaluate(()=>{
    const menu=document.querySelector('.composer-menu'),input=document.querySelector('.composer textarea')
    const r=menu.getBoundingClientRect(),b=input.getBoundingClientRect()
    return {left:r.left,right:r.right,top:r.top,bottom:r.bottom,fieldTop:b.top,fieldBottom:b.bottom,overflow:menu.scrollWidth-menu.clientWidth}
   })
   assert.ok(dims.top>=-1&&dims.left>=-1&&dims.right<=width+1&&dims.bottom<=dims.fieldTop+1&&dims.fieldBottom<=height&&dims.overflow<=1,JSON.stringify({width,height,symbol,dims}))
   await button(p,'Đóng gợi ý').click()
  }
 }
})
test('Plus sheet and slash group shortcuts choose skills or apps without a send',async t=>{
 const p=await phone(t)
 await field(p).fill('Dùng')
 await button(p,'Thêm vào tin nhắn').click()
 await p.getByRole('button',{name:/Nhắc đến bằng @/}).click()
 await p.getByRole('option',{name:/Notes/}).click()
 assert.equal(await field(p).inputValue(),'Dùng @notes ')
 await field(p).fill('/skills');await field(p).press('Enter')
 await p.getByRole('option',{name:/Soạn tài liệu/}).waitFor()
 assert.equal(await p.getByRole('option').count(),1)
 await p.getByRole('button',{name:'Ứng dụng',exact:true}).click()
 await p.getByRole('option',{name:/Mail/}).waitFor()
 assert.deepEqual(await sent(p),[])
})
test('Completion opens the correct project, ignores a different PC, and keeps the draft',async t=>{
 const p=await phone(t)
 await field(p).fill('Giữ tin nhắn chưa gửi')
 await packet(p,{...target,kind:'turnAlert',host:'other'})
 assert.equal(await p.locator('.finish-notice').count(),0)
 await packet(p,{...target,kind:'turnAlert'})
 await button(p,'Xem kết quả Codex').click()
 await p.waitForFunction(()=>window.qa.tasks.some(x=>x.op==='read'&&x.thread==='thread-2'&&x.project==='tools'))
 await packet(p,{...target,kind:'focusFinished',host:'other',thread:'thread-6'})
 await packet(p,{kind:'focusFinished',host:'fixture',thread:'thread-1',project:'paper'})
 await p.waitForFunction(()=>window.qa.tasks.some(x=>x.op==='read'&&x.thread==='thread-1'&&x.project==='paper'))
 assert.equal(await p.evaluate(()=>qa.tasks.some(x=>x.op==='read'&&x.thread==='thread-6')),false)
 await button(p,'Cuộc trò chuyện mới').click()
 await p.waitForFunction(()=>document.querySelector('.composer textarea')?.value==='Giữ tin nhắn chưa gửi')
 assert.deepEqual(await sent(p),[])
})
test('Android update banner, version-specific skip and tap open only the verified updater',async t=>{
 const p=await phone(t)
 const u={kind:'appUpdate',phase:'available',current:'1.17.0',latest:'1.17.1',auto:true,notice:true,canNotify:false,size:340000}
 await packet(p,u)
 await button(p,'Để sau').click()
 assert.deepEqual(await p.evaluate(()=>qa.tasks.at(-1)),{op:'update',action:'later',version:'1.17.1'})
 await packet(p,{...u,notice:false})
 await p.locator('.phone-update').waitFor({state:'hidden'})
 await packet(p,{...u,open:true})
 await p.getByText('Khi mở lại ứng dụng và mỗi 2 giờ. Chỉ tải khi bạn chọn.').waitFor()
 await p.getByText('Cho phép thông báo bản mới').waitFor()
 await button(p,'Bỏ qua bản 1.17.1').click()
 assert.equal(await p.evaluate(()=>qa.tasks.some(x=>x.action==='skip'&&x.version==='1.17.1')),true)
 assert.equal(await p.evaluate(()=>qa.tasks.some(x=>x.action==='download'||x.action==='apply')),false)
})
